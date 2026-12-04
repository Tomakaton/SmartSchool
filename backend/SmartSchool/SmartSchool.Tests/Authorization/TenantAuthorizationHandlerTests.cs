using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SmartSchool.API.Authorization;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Users;

namespace SmartSchool.Tests.Authorization;

[TestFixture]
public class TenantAuthorizationHandlerTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 11, 18, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private IMemoryCache _cache = null!;
    private RoleResolutionService _roleResolutionService = null!;
    private InstitutionRoleHandler _institutionHandler = null!;
    private PlatformAdminHandler _platformHandler = null!;

    [SetUp]
    public void SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"tenant-authz-tests-{Guid.NewGuid()}")
                .Options);
        _cache = new MemoryCache(new MemoryCacheOptions());
        _roleResolutionService = new RoleResolutionService(
            _dbContext,
            _cache,
            new FixedTimeProvider(FixedUtcNow));
        _institutionHandler = new InstitutionRoleHandler(_roleResolutionService);
        _platformHandler = new PlatformAdminHandler(_roleResolutionService);
    }

    [TearDown]
    public void TearDown()
    {
        _cache.Dispose();
        _dbContext.Dispose();
    }

    [Test]
    public async Task InstitutionRoleHandler_WhenUserHoldsAllowedRoleInRouteInstitution_Succeeds()
    {
        var school = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        var adminRole = await AddRoleAsync(1, RoleNames.InstitutionAdmin);
        await AddAssignmentAsync(user.Id, adminRole.Id, school.Id);

        var requirement = new InstitutionRoleRequirement(
            RoleNames.InstitutionManager,
            RoleNames.InstitutionAdmin);
        var context = CreateAuthContext(requirement, user.Id, school.Id.ToString());

        await _institutionHandler.HandleAsync(context);

        Assert.That(context.HasSucceeded, Is.True);
    }

    [Test]
    public async Task InstitutionRoleHandler_WhenUserHoldsRoleInDifferentInstitution_DoesNotSucceed()
    {
        var schoolA = await AddInstitutionAsync(InstitutionStatus.Active);
        var schoolB = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        var teacherRole = await AddRoleAsync(1, RoleNames.Teacher);
        await AddAssignmentAsync(user.Id, teacherRole.Id, schoolA.Id);

        var requirement = new InstitutionRoleRequirement(RoleNames.Teacher);
        var context = CreateAuthContext(requirement, user.Id, schoolB.Id.ToString());

        await _institutionHandler.HandleAsync(context);

        Assert.That(context.HasSucceeded, Is.False);
    }

    [Test]
    public async Task InstitutionRoleHandler_WhenRouteInstitutionIdMissingOrInvalid_DoesNotSucceed()
    {
        var user = await AddUserAsync();
        var requirement = new InstitutionRoleRequirement(RoleNames.Teacher);

        var missingRouteContext = CreateAuthContext(requirement, user.Id, institutionIdRouteValue: null);
        var invalidRouteContext = CreateAuthContext(requirement, user.Id, institutionIdRouteValue: "not-a-guid");

        await _institutionHandler.HandleAsync(missingRouteContext);
        await _institutionHandler.HandleAsync(invalidRouteContext);

        Assert.Multiple(() =>
        {
            Assert.That(missingRouteContext.HasSucceeded, Is.False);
            Assert.That(invalidRouteContext.HasSucceeded, Is.False);
        });
    }

    [Test]
    public async Task InstitutionRoleHandler_WhenPlatformAdminWithoutTenantRole_DoesNotSucceed()
    {
        // Access Rule #4: Platform Admin is not a tenant bypass.
        var school = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        var platformAdminRole = await AddRoleAsync(1, RoleNames.PlatformAdmin);
        await AddAssignmentAsync(user.Id, platformAdminRole.Id, institutionId: null);

        var requirement = new InstitutionRoleRequirement(RoleNames.InstitutionAdmin);
        var context = CreateAuthContext(requirement, user.Id, school.Id.ToString());

        await _institutionHandler.HandleAsync(context);

        Assert.That(context.HasSucceeded, Is.False);
    }

    [Test]
    public async Task PlatformAdminHandler_WhenUserHoldsPlatformAdmin_Succeeds()
    {
        var user = await AddUserAsync();
        var platformAdminRole = await AddRoleAsync(1, RoleNames.PlatformAdmin);
        await AddAssignmentAsync(user.Id, platformAdminRole.Id, institutionId: null);

        var requirement = new PlatformAdminRequirement();
        var context = CreateAuthContext(requirement, user.Id, institutionIdRouteValue: null);

        await _platformHandler.HandleAsync(context);

        Assert.That(context.HasSucceeded, Is.True);
    }

    [Test]
    public async Task PlatformAdminHandler_WhenUserOnlyHoldsInstitutionAdmin_DoesNotSucceed()
    {
        var school = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        var institutionAdminRole = await AddRoleAsync(1, RoleNames.InstitutionAdmin);
        await AddAssignmentAsync(user.Id, institutionAdminRole.Id, school.Id);

        var requirement = new PlatformAdminRequirement();
        var context = CreateAuthContext(requirement, user.Id, institutionIdRouteValue: null);

        await _platformHandler.HandleAsync(context);

        Assert.That(context.HasSucceeded, Is.False);
    }

    private static AuthorizationHandlerContext CreateAuthContext(
        IAuthorizationRequirement requirement,
        Guid userId,
        string? institutionIdRouteValue)
    {
        var httpContext = new DefaultHttpContext();
        if (institutionIdRouteValue is not null)
        {
            httpContext.Request.RouteValues["institutionId"] = institutionIdRouteValue;
        }

        var identity = new ClaimsIdentity(
            [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())],
            "Bearer");
        var principal = new ClaimsPrincipal(identity);

        return new AuthorizationHandlerContext([requirement], principal, httpContext);
    }

    private async Task<Institution> AddInstitutionAsync(InstitutionStatus status)
    {
        var institution = new Institution
        {
            Name = "Test School",
            Type = "HIGH_SCHOOL",
            TimeZoneId = "UTC",
            Status = status,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Institutions.Add(institution);
        await _dbContext.SaveChangesAsync();
        return institution;
    }

    private async Task<User> AddUserAsync()
    {
        var user = new User
        {
            Email = $"user-{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();
        return user;
    }

    private async Task<Role> AddRoleAsync(long id, string name)
    {
        var role = new Role { Id = id, Name = name, IsActive = true };
        _dbContext.Roles.Add(role);
        await _dbContext.SaveChangesAsync();
        return role;
    }

    private async Task AddAssignmentAsync(Guid userId, long roleId, Guid? institutionId)
    {
        _dbContext.RoleAssignments.Add(new RoleAssignment
        {
            UserId = userId,
            RoleId = roleId,
            InstitutionId = institutionId,
            ValidFrom = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime)
        });
        await _dbContext.SaveChangesAsync();
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
