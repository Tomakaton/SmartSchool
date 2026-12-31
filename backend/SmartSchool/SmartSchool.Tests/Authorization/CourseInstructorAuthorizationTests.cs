using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartSchool.API.Authorization;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Users;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Authorization;

[TestFixture]
public class CourseInstructorAuthorizationTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ServiceProvider _serviceProvider = null!;

    [SetUp]
    public void SetUp()
    {
        var dbName = $"course-instructor-authz-{Guid.NewGuid()}";
        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddMemoryCache();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));
        services.AddScoped<IRoleResolutionService, RoleResolutionService>();
        services.AddScoped<IAuthorizationHandler, CourseInstructorHandler>();
        services.AddAuthorizationBuilder().AddSmartSchoolAuthorizationPolicies();
        _serviceProvider = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown() => _serviceProvider.Dispose();

    [Test]
    public async Task AuthorizeAsync_DistinguishesLeadVsAssistantAndEnforcesSelfTenantAndWindow()
    {
        var (schoolA, schoolB, offeringA, primaryTeacher, taTeacher) = await SeedScenarioAsync();

        var primaryOnInstructor = await AuthorizeAsync(primaryTeacher.Id, schoolA.Id, primaryTeacher.Id, offeringA.Id, PolicyNames.CourseInstructor);
        var primaryOnLead = await AuthorizeAsync(primaryTeacher.Id, schoolA.Id, primaryTeacher.Id, offeringA.Id, PolicyNames.CourseLeadInstructor);
        var taOnInstructor = await AuthorizeAsync(taTeacher.Id, schoolA.Id, taTeacher.Id, offeringA.Id, PolicyNames.CourseInstructor);
        var taOnLead = await AuthorizeAsync(taTeacher.Id, schoolA.Id, taTeacher.Id, offeringA.Id, PolicyNames.CourseLeadInstructor);
        var wrongTeacherRoute = await AuthorizeAsync(primaryTeacher.Id, schoolA.Id, taTeacher.Id, offeringA.Id, PolicyNames.CourseInstructor);
        var wrongInstitution = await AuthorizeAsync(primaryTeacher.Id, schoolB.Id, primaryTeacher.Id, offeringA.Id, PolicyNames.CourseInstructor);

        Assert.Multiple(() =>
        {
            Assert.That(primaryOnInstructor.Succeeded, Is.True);
            Assert.That(primaryOnLead.Succeeded, Is.True);
            Assert.That(taOnInstructor.Succeeded, Is.True);
            Assert.That(taOnLead.Succeeded, Is.False);
            Assert.That(wrongTeacherRoute.Succeeded, Is.False);
            Assert.That(wrongInstitution.Succeeded, Is.False);
        });
    }

    [Test]
    public async Task AuthorizeAsync_DeniesExpiredAssignmentAndRevokedTeacherRole()
    {
        var (schoolA, _, offeringA, primaryTeacher, _) = await SeedScenarioAsync();
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);

        using (var scope = _serviceProvider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var assignment = await db.CourseInstructors.SingleAsync(a => a.InstructorUserId == primaryTeacher.Id);
            assignment.ValidTo = today.AddDays(-1);
            await db.SaveChangesAsync();
        }

        var expiredResult = await AuthorizeAsync(primaryTeacher.Id, schoolA.Id, primaryTeacher.Id, offeringA.Id, PolicyNames.CourseInstructor);

        using (var scope = _serviceProvider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var roleRes = scope.ServiceProvider.GetRequiredService<IRoleResolutionService>();
            var assignment = await db.CourseInstructors.SingleAsync(a => a.InstructorUserId == primaryTeacher.Id);
            assignment.ValidTo = null;
            var roleAssignment = await db.RoleAssignments.SingleAsync(r => r.UserId == primaryTeacher.Id);
            roleAssignment.ValidTo = today.AddDays(-1);
            await db.SaveChangesAsync();
            roleRes.EvictUserRoles(primaryTeacher.Id, schoolA.Id);
        }

        var revokedTeacherResult = await AuthorizeAsync(primaryTeacher.Id, schoolA.Id, primaryTeacher.Id, offeringA.Id, PolicyNames.CourseInstructor);

        Assert.Multiple(() =>
        {
            Assert.That(expiredResult.Succeeded, Is.False);
            Assert.That(revokedTeacherResult.Succeeded, Is.False);
        });
    }

    private async Task<(Institution SchoolA, Institution SchoolB, CourseOffering OfferingA, User Primary, User Ta)> SeedScenarioAsync()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);

        var teacherRole = new Role { Name = RoleNames.Teacher, IsActive = true };
        var schoolA = new Institution { Name = "School A", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        var schoolB = new Institution { Name = "School B", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        var primary = new User { Email = "primary@example.com", PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        var ta = new User { Email = "ta@example.com", PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        db.Roles.Add(teacherRole);
        db.Institutions.AddRange(schoolA, schoolB);
        db.Users.AddRange(primary, ta);
        await db.SaveChangesAsync();

        var year = new AcademicYear { InstitutionId = schoolA.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var course = new Course { InstitutionId = schoolA.Id, Name = "Math", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        db.AcademicYears.Add(year);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var term = new Term { AcademicYearId = year.Id, Name = "Fall", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        db.Terms.Add(term);
        await db.SaveChangesAsync();

        var offering = new CourseOffering { InstitutionId = schoolA.Id, CourseId = course.Id, TermId = term.Id, Name = "Math A", GradeLevel = 12, Units = 5 };
        db.CourseOfferings.Add(offering);
        db.RoleAssignments.AddRange(
            new RoleAssignment { UserId = primary.Id, RoleId = teacherRole.Id, InstitutionId = schoolA.Id, ValidFrom = today.AddDays(-5) },
            new RoleAssignment { UserId = ta.Id, RoleId = teacherRole.Id, InstitutionId = schoolA.Id, ValidFrom = today.AddDays(-5) });
        await db.SaveChangesAsync();

        db.CourseInstructors.AddRange(
            new CourseInstructor { CourseOfferingId = offering.Id, InstructorUserId = primary.Id, InstructorRole = InstructorRole.Primary },
            new CourseInstructor { CourseOfferingId = offering.Id, InstructorUserId = ta.Id, InstructorRole = InstructorRole.TeacherAssistant });
        await db.SaveChangesAsync();

        return (schoolA, schoolB, offering, primary, ta);
    }

    private async Task<AuthorizationResult> AuthorizeAsync(
        Guid callerUserId,
        Guid institutionId,
        Guid routeTeacherId,
        Guid offeringId,
        string policyName)
    {
        using var scope = _serviceProvider.CreateScope();
        var authz = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.RouteValues["institutionId"] = institutionId.ToString();
        httpContext.Request.RouteValues["teacherId"] = routeTeacherId.ToString();
        httpContext.Request.RouteValues["offeringId"] = offeringId.ToString();

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtRegisteredClaimNames.Sub, callerUserId.ToString())],
            "Bearer"));

        return await authz.AuthorizeAsync(principal, httpContext, policyName);
    }
}
