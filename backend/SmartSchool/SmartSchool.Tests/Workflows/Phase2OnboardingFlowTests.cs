using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.AcademicCalendar;
using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Courses;
using SmartSchool.API.Contracts.Facilities;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Options;
using SmartSchool.API.Services.AcademicCalendar;
using SmartSchool.API.Services.Admin;
using SmartSchool.API.Services.Auth;
using SmartSchool.API.Services.Courses;
using SmartSchool.API.Services.Facilities;
using SmartSchool.API.Services.Institutions;
using SmartSchool.API.Services.Users;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Workflows;

/// <summary>
/// End-to-end Phase 2 (M2) acceptance flow exercising public school registration, platform-admin
/// approval, magic-link activation, login, school setup (academic year, term, building + rooms,
/// course), and immediate authorization denial when the institution is suspended.
/// </summary>
[TestFixture]
public class Phase2OnboardingFlowTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private ServiceProvider _serviceProvider = null!;
    private RecordingAuthEmailSender _emailSender = null!;

    [SetUp]
    public void SetUp()
    {
        var dbName = $"phase2-e2e-flow-{Guid.NewGuid()}";
        _emailSender = new RecordingAuthEmailSender();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));
        services.AddSingleton<IAuthEmailSender>(_emailSender);
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(dbName));

        services.AddSingleton(Options.Create(new JwtSettings
        {
            Issuer = "SmartSchool.Tests",
            Audience = "SmartSchool.Tests.Client",
            SigningKey = "unit-test-signing-key-that-is-at-least-32-bytes-long",
            AccessTokenExpiryMinutes = 15,
            RefreshTokenExpiryDays = 30
        }));
        services.AddSingleton(Options.Create(new SeedSettings
        {
            PlatformAdmin = new SeedSettings.PlatformAdminSeed
            {
                Email = "platform@smartschool.local",
                Password = "PlatformAdminPassword123!"
            }
        }));

        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IVerificationTokenService, VerificationTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IRoleResolutionService, RoleResolutionService>();
        services.AddScoped<IUserIdentityService, UserIdentityService>();
        services.AddScoped<IInstitutionRegistrationService, InstitutionRegistrationService>();
        services.AddScoped<IInstitutionProvisioningService, InstitutionProvisioningService>();
        services.AddScoped<IInstitutionProfileService, InstitutionProfileService>();
        services.AddScoped<IAdminInstitutionService, AdminInstitutionService>();
        services.AddScoped<IAcademicCalendarService, AcademicCalendarService>();
        services.AddScoped<IFacilitiesService, FacilitiesService>();
        services.AddScoped<ICourseCatalogService, CourseCatalogService>();
        services.AddScoped<IAuthorizationHandler, InstitutionRoleHandler>();
        services.AddScoped<IAuthorizationHandler, PlatformAdminHandler>();
        services.AddScoped<DbSeeder>();
        services.AddAuthorizationBuilder().AddSmartSchoolAuthorizationPolicies();

        _serviceProvider = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown() => _serviceProvider.Dispose();

    [Test]
    public async Task OnboardingToSchoolSetupAndSuspension_WorksEndToEnd()
    {
        // 1. Seed roles and platform admin.
        Guid platformAdminId;
        using (var scope = _serviceProvider.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            platformAdminId = (await db.Users.SingleAsync(u => u.Email == "platform@smartschool.local")).Id;
        }

        // 2. Public registration request submission.
        Guid registrationRequestId;
        using (var scope = _serviceProvider.CreateScope())
        {
            var registrationService = scope.ServiceProvider.GetRequiredService<IInstitutionRegistrationService>();
            var submitted = await registrationService.SubmitRequestAsync(new SubmitInstitutionRegistrationRequest(
                "Haifa Science School",
                "HIGH_SCHOOL",
                "10 Technion Way, Haifa",
                "Asia/Jerusalem",
                "principal@haifascience.edu",
                "David",
                "Levi",
                "123456789",
                new DateOnly(1980, 5, 14),
                Gender.Male,
                "+972501234567"));

            Assert.That(submitted.Succeeded, Is.True, submitted.Error);
            registrationRequestId = submitted.Value!.Id;
        }

        // 3. Platform admin approves the request -> provisions institution + unactivated admin + magic link.
        using (var scope = _serviceProvider.CreateScope())
        {
            var adminService = scope.ServiceProvider.GetRequiredService<IAdminInstitutionService>();
            var approved = await adminService.ReviewRegistrationRequestAsync(
                registrationRequestId,
                platformAdminId,
                new ReviewInstitutionRegistrationRequest(RegistrationRequestDecision.Approved));

            Assert.That(approved.Succeeded, Is.True, approved.Error);
        }

        Assert.That(_emailSender.SentMagicLinks, Has.Count.EqualTo(1));
        var rawMagicToken = _emailSender.SentMagicLinks[0].Token;

        // 4. Unactivated principal cannot log in yet (403 PENDING_ACTIVATION).
        using (var scope = _serviceProvider.CreateScope())
        {
            var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();
            var preActivationLogin = await authService.LoginAsync(
                new LoginRequest("principal@haifascience.edu", "AnyPassword123!"));

            Assert.That(preActivationLogin.Succeeded, Is.False);
            Assert.That(preActivationLogin.ErrorKind, Is.EqualTo(ResultErrorKind.Forbidden));
        }

        // 5. Principal consumes magic link and logs in.
        Guid principalUserId;
        string principalStampAfterLogin;
        using (var scope = _serviceProvider.CreateScope())
        {
            var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();
            var consumed = await authService.ConsumeMagicLinkAsync(
                new ConsumeMagicLinkRequest(rawMagicToken, "StrongSchoolPass123!"));
            Assert.That(consumed.Succeeded, Is.True, consumed.Error);

            var login = await authService.LoginAsync(
                new LoginRequest("principal@haifascience.edu", "StrongSchoolPass123!"));
            Assert.That(login.Succeeded, Is.True, login.Error);

            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(login.Value!.AccessToken);
            principalUserId = Guid.Parse(jwt.Subject);
            principalStampAfterLogin = jwt.Claims.Single(c => c.Type == TokenClaimTypes.SecurityStamp).Value;
        }

        // 6. Principal discovers institution and is authorized under InstitutionManager (but not PlatformAdmin).
        Guid institutionId;
        using (var scope = _serviceProvider.CreateScope())
        {
            var identityService = scope.ServiceProvider.GetRequiredService<IUserIdentityService>();
            var memberships = await identityService.GetMyInstitutionsAsync(principalUserId);
            Assert.That(memberships.Institutions, Has.Count.EqualTo(1));
            institutionId = memberships.Institutions[0].InstitutionId;

            var canManage = await AuthorizeAsync(scope.ServiceProvider, principalUserId, institutionId, PolicyNames.InstitutionManager);
            var isPlatformAdmin = await AuthorizeAsync(scope.ServiceProvider, principalUserId, institutionId, PolicyNames.PlatformAdmin);

            Assert.Multiple(() =>
            {
                Assert.That(canManage, Is.True);
                Assert.That(isPlatformAdmin, Is.False);
            });
        }

        // 7. Principal reads profile and creates academic year, term, building + rooms, and course.
        using (var scope = _serviceProvider.CreateScope())
        {
            var profile = await scope.ServiceProvider
                .GetRequiredService<IInstitutionProfileService>()
                .GetProfileAsync(institutionId);
            Assert.That(profile.Succeeded, Is.True, profile.Error);
            Assert.That(profile.Value!.TimeZoneId, Is.EqualTo("Asia/Jerusalem"));

            var calendar = scope.ServiceProvider.GetRequiredService<IAcademicCalendarService>();
            var year = await calendar.CreateAcademicYearAsync(
                institutionId,
                new CreateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 6, 30), IsCurrent: true));
            Assert.That(year.Succeeded, Is.True, year.Error);

            var term = await calendar.CreateTermAsync(
                institutionId,
                year.Value!.Id,
                new CreateTermRequest("Fall Semester 2026", new(2026, 9, 1), new(2027, 1, 15), IsActive: true));
            Assert.That(term.Succeeded, Is.True, term.Error);

            var facilities = scope.ServiceProvider.GetRequiredService<IFacilitiesService>();
            var building = await facilities.CreateBuildingAsync(
                institutionId,
                new CreateBuildingRequest(
                    "Science Building",
                    [
                        new CreateRoomItemRequest("101", 30),
                        new CreateRoomItemRequest("102", 25)
                    ]));
            Assert.That(building.Succeeded, Is.True, building.Error);
            Assert.That(building.Value!.Rooms, Has.Count.EqualTo(2));

            var catalog = scope.ServiceProvider.GetRequiredService<ICourseCatalogService>();
            var course = await catalog.CreateCourseAsync(
                institutionId,
                new CreateCourseRequest("Physics 101", Course.NonGradeSpecificLevel, 4));
            Assert.That(course.Succeeded, Is.True, course.Error);
        }

        // 8. Platform admin suspends the institution -> immediate 403 without rotating principal's SecurityStamp.
        using (var scope = _serviceProvider.CreateScope())
        {
            var adminService = scope.ServiceProvider.GetRequiredService<IAdminInstitutionService>();
            var suspended = await adminService.UpdateInstitutionStatusAsync(
                institutionId,
                new UpdateInstitutionStatusRequest(InstitutionStatus.Suspended));
            Assert.That(suspended.Succeeded, Is.True, suspended.Error);

            var canManageAfterSuspend = await AuthorizeAsync(
                scope.ServiceProvider,
                principalUserId,
                institutionId,
                PolicyNames.InstitutionManager);

            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var principalStampNow = (await db.Users.AsNoTracking().SingleAsync(u => u.Id == principalUserId)).SecurityStamp;

            Assert.Multiple(() =>
            {
                Assert.That(canManageAfterSuspend, Is.False);
                Assert.That(principalStampNow, Is.EqualTo(principalStampAfterLogin));
            });
        }
    }

    private static async Task<bool> AuthorizeAsync(
        IServiceProvider serviceProvider,
        Guid userId,
        Guid institutionId,
        string policyName)
    {
        var authorizationService = serviceProvider.GetRequiredService<IAuthorizationService>();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())],
            authenticationType: "TestJwt"));
        var httpContext = new DefaultHttpContext();
        httpContext.Request.RouteValues["institutionId"] = institutionId.ToString();

        var result = await authorizationService.AuthorizeAsync(principal, httpContext, policyName);
        return result.Succeeded;
    }
}
