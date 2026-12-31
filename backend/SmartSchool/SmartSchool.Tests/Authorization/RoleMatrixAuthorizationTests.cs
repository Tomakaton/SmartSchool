using System.IdentityModel.Tokens.Jwt;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartSchool.API.Authorization;
using SmartSchool.API.Controllers;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Users;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Authorization;

/// <summary>
/// Data-driven authorization matrix exercising the production <see cref="AuthorizationPolicies"/>
/// registration through <see cref="IAuthorizationService"/> across every role, policy, tenant
/// boundary, institution status, and validity window.
/// </summary>
[TestFixture]
public class RoleMatrixAuthorizationTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private static readonly IReadOnlyList<string> AllPolicies =
    [
        PolicyNames.PlatformAdmin,
        PolicyNames.InstitutionAdmin,
        PolicyNames.InstitutionManager,
        PolicyNames.Teacher,
        PolicyNames.Student,
        PolicyNames.Parent,
        PolicyNames.StudentOrParent
    ];

    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> AllowedPoliciesByRole =
        new Dictionary<string, IReadOnlySet<string>>
        {
            [RoleNames.PlatformAdmin] = new HashSet<string> { PolicyNames.PlatformAdmin },
            [RoleNames.InstitutionAdmin] = new HashSet<string>
            {
                PolicyNames.InstitutionAdmin,
                PolicyNames.InstitutionManager
            },
            [RoleNames.InstitutionManager] = new HashSet<string> { PolicyNames.InstitutionManager },
            [RoleNames.Teacher] = new HashSet<string> { PolicyNames.Teacher },
            [RoleNames.Student] = new HashSet<string> { PolicyNames.Student, PolicyNames.StudentOrParent },
            [RoleNames.Parent] = new HashSet<string> { PolicyNames.Parent, PolicyNames.StudentOrParent }
        };

    private ServiceProvider _serviceProvider = null!;

    [SetUp]
    public void SetUp()
    {
        var dbName = $"role-matrix-tests-{Guid.NewGuid()}";
        var services = new ServiceCollection();

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseInMemoryDatabase(dbName));
        services.AddMemoryCache();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));
        services.AddScoped<IRoleResolutionService, RoleResolutionService>();
        services.AddScoped<IAuthorizationHandler, InstitutionRoleHandler>();
        services.AddScoped<IAuthorizationHandler, PlatformAdminHandler>();
        services.AddAuthorizationBuilder().AddSmartSchoolAuthorizationPolicies();

        _serviceProvider = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown() => _serviceProvider.Dispose();

    [TestCaseSource(nameof(RolePolicyMatrix))]
    public async Task AuthorizeAsync_RolePolicyMatrix_MatchesExpectedAccess(
        string roleName,
        string policyName,
        bool expectedAllowed)
    {
        var school = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        Guid? assignmentInstitutionId = roleName == RoleNames.PlatformAdmin ? null : school.Id;
        await AssignRoleAsync(user.Id, roleName, assignmentInstitutionId);

        var result = await AuthorizeAsync(user.Id, school.Id, policyName);

        Assert.That(result.Succeeded, Is.EqualTo(expectedAllowed));
    }

    [TestCaseSource(nameof(TenantRoleDefaultPolicies))]
    public async Task AuthorizeAsync_WhenRoleIsInDifferentInstitution_IsDenied(
        string roleName,
        string policyName)
    {
        var schoolA = await AddInstitutionAsync(InstitutionStatus.Active);
        var schoolB = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        await AssignRoleAsync(user.Id, roleName, schoolA.Id);

        var inSchoolA = await AuthorizeAsync(user.Id, schoolA.Id, policyName);
        var inSchoolB = await AuthorizeAsync(user.Id, schoolB.Id, policyName);

        Assert.Multiple(() =>
        {
            Assert.That(inSchoolA.Succeeded, Is.True);
            Assert.That(inSchoolB.Succeeded, Is.False);
        });
    }

    [TestCaseSource(nameof(TenantRoleNonActiveStatusMatrix))]
    public async Task AuthorizeAsync_WhenInstitutionIsSuspendedOrArchivedAndEvicted_DeniesImmediately(
        string roleName,
        string policyName,
        InstitutionStatus newStatus)
    {
        var school = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        await AssignRoleAsync(user.Id, roleName, school.Id);

        var beforeSuspension = await AuthorizeAsync(user.Id, school.Id, policyName);

        await UpdateInstitutionStatusAndEvictAsync(school.Id, newStatus);

        var afterSuspension = await AuthorizeAsync(user.Id, school.Id, policyName);

        Assert.Multiple(() =>
        {
            Assert.That(beforeSuspension.Succeeded, Is.True);
            Assert.That(afterSuspension.Succeeded, Is.False);
        });
    }

    [TestCaseSource(nameof(AllRoleDefaultPolicies))]
    public async Task AuthorizeAsync_WhenAssignmentIsEndedAndEvicted_DeniesImmediately(
        string roleName,
        string policyName)
    {
        var school = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        Guid? assignmentInstitutionId = roleName == RoleNames.PlatformAdmin ? null : school.Id;
        var assignmentId = await AssignRoleAsync(user.Id, roleName, assignmentInstitutionId);

        var beforeRemoval = await AuthorizeAsync(user.Id, school.Id, policyName);

        await EndAssignmentAndEvictAsync(assignmentId, user.Id, assignmentInstitutionId);

        var afterRemoval = await AuthorizeAsync(user.Id, school.Id, policyName);

        Assert.Multiple(() =>
        {
            Assert.That(beforeRemoval.Succeeded, Is.True);
            Assert.That(afterRemoval.Succeeded, Is.False);
        });
    }

    [TestCaseSource(nameof(OutOfWindowCases))]
    public async Task AuthorizeAsync_WhenAssignmentIsExpiredOrFutureDated_IsDenied(
        string roleName,
        string policyName,
        int validFromOffsetDays,
        int? validToOffsetDays)
    {
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        var school = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        Guid? assignmentInstitutionId = roleName == RoleNames.PlatformAdmin ? null : school.Id;
        await AssignRoleAsync(
            user.Id,
            roleName,
            assignmentInstitutionId,
            today.AddDays(validFromOffsetDays),
            validToOffsetDays is { } offset ? today.AddDays(offset) : null);

        var result = await AuthorizeAsync(user.Id, school.Id, policyName);

        Assert.That(result.Succeeded, Is.False);
    }

    private static IEnumerable<TestCaseData> RolePolicyMatrix()
    {
        foreach (var roleName in RoleNames.All)
        {
            var allowedPolicies = AllowedPoliciesByRole[roleName];
            foreach (var policyName in AllPolicies)
            {
                yield return new TestCaseData(roleName, policyName, allowedPolicies.Contains(policyName))
                    .SetName($"Matrix_{roleName}_on_{policyName}");
            }
        }
    }

    private static IEnumerable<TestCaseData> TenantRoleDefaultPolicies()
    {
        yield return new TestCaseData(RoleNames.InstitutionAdmin, PolicyNames.InstitutionAdmin);
        yield return new TestCaseData(RoleNames.InstitutionManager, PolicyNames.InstitutionManager);
        yield return new TestCaseData(RoleNames.Teacher, PolicyNames.Teacher);
        yield return new TestCaseData(RoleNames.Student, PolicyNames.Student);
        yield return new TestCaseData(RoleNames.Parent, PolicyNames.Parent);
    }

    private static IEnumerable<TestCaseData> AllRoleDefaultPolicies()
    {
        yield return new TestCaseData(RoleNames.PlatformAdmin, PolicyNames.PlatformAdmin);
        foreach (var testCase in TenantRoleDefaultPolicies())
        {
            yield return testCase;
        }
    }

    private static IEnumerable<TestCaseData> TenantRoleNonActiveStatusMatrix()
    {
        foreach (var testCase in TenantRoleDefaultPolicies())
        {
            var role = (string)testCase.Arguments[0]!;
            var policy = (string)testCase.Arguments[1]!;
            yield return new TestCaseData(role, policy, InstitutionStatus.Suspended);
            yield return new TestCaseData(role, policy, InstitutionStatus.Archived);
        }
    }

    private static IEnumerable<TestCaseData> OutOfWindowCases()
    {
        foreach (var testCase in AllRoleDefaultPolicies())
        {
            var role = (string)testCase.Arguments[0]!;
            var policy = (string)testCase.Arguments[1]!;
            yield return new TestCaseData(role, policy, -10, -1)
                .SetName($"Expired_{role}_on_{policy}");
            yield return new TestCaseData(role, policy, 1, null)
                .SetName($"Future_{role}_on_{policy}");
        }
    }

    private async Task<AuthorizationResult> AuthorizeAsync(
        Guid userId,
        Guid institutionId,
        string policyName)
    {
        using var scope = _serviceProvider.CreateScope();
        var authorizationService = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        var httpContext = new DefaultHttpContext();
        httpContext.Request.RouteValues["institutionId"] = institutionId.ToString();

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())],
            "Bearer"));

        return await authorizationService.AuthorizeAsync(principal, httpContext, policyName);
    }

    private async Task<Institution> AddInstitutionAsync(InstitutionStatus status)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var institution = new Institution
        {
            Name = "Matrix High School",
            Type = "HIGH_SCHOOL",
            TimeZoneId = "UTC",
            Status = status,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        dbContext.Institutions.Add(institution);
        await dbContext.SaveChangesAsync();
        return institution;
    }

    private async Task<User> AddUserAsync()
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var user = new User
        {
            Email = $"user-{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user;
    }

    private async Task<long> AssignRoleAsync(
        Guid userId,
        string roleName,
        Guid? institutionId,
        DateOnly? validFrom = null,
        DateOnly? validTo = null)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var role = await dbContext.Roles.FirstOrDefaultAsync(r => r.Name == roleName);
        if (role is null)
        {
            role = new Role { Name = roleName, IsActive = true };
            dbContext.Roles.Add(role);
            await dbContext.SaveChangesAsync();
        }

        var assignment = new RoleAssignment
        {
            UserId = userId,
            RoleId = role.Id,
            InstitutionId = institutionId,
            ValidFrom = validFrom ?? DateOnly.FromDateTime(FixedUtcNow.UtcDateTime),
            ValidTo = validTo
        };
        dbContext.RoleAssignments.Add(assignment);
        await dbContext.SaveChangesAsync();
        return assignment.Id;
    }

    private async Task UpdateInstitutionStatusAndEvictAsync(Guid institutionId, InstitutionStatus newStatus)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleResolution = scope.ServiceProvider.GetRequiredService<IRoleResolutionService>();

        var institution = await dbContext.Institutions.SingleAsync(i => i.Id == institutionId);
        institution.Status = newStatus;
        await dbContext.SaveChangesAsync();
        roleResolution.EvictInstitution(institutionId);
    }

    private async Task EndAssignmentAndEvictAsync(
        long assignmentId,
        Guid userId,
        Guid? institutionId)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleResolution = scope.ServiceProvider.GetRequiredService<IRoleResolutionService>();

        var assignment = await dbContext.RoleAssignments.SingleAsync(a => a.Id == assignmentId);
        assignment.ValidTo = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime).AddDays(-1);
        await dbContext.SaveChangesAsync();
        roleResolution.EvictUserRoles(userId, institutionId);
    }

    [TestCase(typeof(AdminController), PolicyNames.PlatformAdmin)]
    [TestCase(typeof(AcademicYearsController), PolicyNames.InstitutionManager)]
    [TestCase(typeof(BuildingsController), PolicyNames.InstitutionManager)]
    [TestCase(typeof(CoursesController), PolicyNames.InstitutionManager)]
    [TestCase(typeof(InstitutionUsersController), PolicyNames.InstitutionManager)]
    [TestCase(typeof(HomeroomsController), PolicyNames.InstitutionManager)]
    [TestCase(typeof(CourseOfferingsController), PolicyNames.InstitutionManager)]
    [TestCase(typeof(LessonTemplatesController), PolicyNames.InstitutionManager)]
    [TestCase(typeof(TeachersController), PolicyNames.Teacher)]
    public async Task Phase2AndPhase3Controllers_EnforceExpectedPolicyAcrossAllRoles(
        Type controllerType,
        string expectedPolicy)
    {
        var controllerPolicy = controllerType.GetCustomAttribute<AuthorizeAttribute>()?.Policy;
        Assert.That(controllerPolicy, Is.EqualTo(expectedPolicy));

        var institution = await AddInstitutionAsync(InstitutionStatus.Active);

        foreach (var roleName in RoleNames.All)
        {
            var user = await AddUserAsync();
            var isPlatformRole = roleName == RoleNames.PlatformAdmin;
            await AssignRoleAsync(user.Id, roleName, isPlatformRole ? null : institution.Id);

            var expectedAllowed = AllowedPoliciesByRole[roleName].Contains(controllerPolicy!);
            var result = await AuthorizeAsync(user.Id, institution.Id, controllerPolicy!);

            Assert.That(
                result.Succeeded,
                Is.EqualTo(expectedAllowed),
                $"Expected {controllerType.Name} ({controllerPolicy}) to {(expectedAllowed ? "allow" : "deny")} {roleName}.");
        }
    }

    [Test]
    public async Task InstitutionsController_GetProfile_EnforcesInstitutionManagerPolicyAcrossAllRoles()
    {
        var method = typeof(InstitutionsController).GetMethod(nameof(InstitutionsController.GetProfile))!;
        var policy = method.GetCustomAttribute<AuthorizeAttribute>()?.Policy;
        Assert.That(policy, Is.EqualTo(PolicyNames.InstitutionManager));

        var institution = await AddInstitutionAsync(InstitutionStatus.Active);

        foreach (var roleName in RoleNames.All)
        {
            var user = await AddUserAsync();
            var isPlatformRole = roleName == RoleNames.PlatformAdmin;
            await AssignRoleAsync(user.Id, roleName, isPlatformRole ? null : institution.Id);

            var expectedAllowed = AllowedPoliciesByRole[roleName].Contains(policy!);
            var result = await AuthorizeAsync(user.Id, institution.Id, policy!);

            Assert.That(
                result.Succeeded,
                Is.EqualTo(expectedAllowed),
                $"Expected InstitutionsController.GetProfile to {(expectedAllowed ? "allow" : "deny")} {roleName}.");
        }
    }

    [TestCase(nameof(StudentsController.GetParentsInfo), PolicyNames.Student)]
    [TestCase(nameof(StudentsController.SubmitJustification), PolicyNames.Student)]
    [TestCase(nameof(StudentsController.GetLessonEvents), PolicyNames.StudentOrParent)]
    [TestCase(nameof(StudentsController.GetGrades), PolicyNames.StudentOrParent)]
    [TestCase(nameof(StudentsController.GetFinalOutcomes), PolicyNames.StudentOrParent)]
    [TestCase(nameof(StudentsController.GetSchedule), PolicyNames.StudentOrParent)]
    public async Task StudentsController_Actions_EnforceExpectedPolicyAcrossAllRoles(
        string actionName,
        string expectedPolicy)
    {
        var method = typeof(StudentsController).GetMethod(actionName)!;
        var policy = method.GetCustomAttribute<AuthorizeAttribute>()?.Policy;
        Assert.That(policy, Is.EqualTo(expectedPolicy));

        var institution = await AddInstitutionAsync(InstitutionStatus.Active);

        foreach (var roleName in RoleNames.All)
        {
            var user = await AddUserAsync();
            var isPlatformRole = roleName == RoleNames.PlatformAdmin;
            await AssignRoleAsync(user.Id, roleName, isPlatformRole ? null : institution.Id);

            var expectedAllowed = AllowedPoliciesByRole[roleName].Contains(policy!);
            var result = await AuthorizeAsync(user.Id, institution.Id, policy!);

            Assert.That(
                result.Succeeded,
                Is.EqualTo(expectedAllowed),
                $"Expected StudentsController.{actionName} ({policy}) to {(expectedAllowed ? "allow" : "deny")} {roleName}.");
        }
    }
}
