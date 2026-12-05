using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Admin;
using SmartSchool.API.Services.Users;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class AdminUserServiceTests
{
    private static readonly DateTime BaseUtc = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = DateOnly.FromDateTime(BaseUtc);

    private ApplicationDbContext _dbContext = null!;
    private IMemoryCache _cache = null!;
    private RoleResolutionService _roleResolutionService = null!;
    private AdminUserService _service = null!;
    private Role _platformAdminRole = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"admin-user-tests-{Guid.NewGuid()}")
                .Options);
        _cache = new MemoryCache(new MemoryCacheOptions());
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(BaseUtc));
        _roleResolutionService = new RoleResolutionService(_dbContext, _cache, timeProvider);
        _service = new AdminUserService(_dbContext, _roleResolutionService, timeProvider);

        _platformAdminRole = AddRole(1, RoleNames.PlatformAdmin, isActive: true);
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _cache.Dispose();
        _dbContext.Dispose();
    }

    [Test]
    public async Task GetUsersAsync_Unfiltered_ReturnsPaginatedNewestFirstIncludingUsersWithoutProfile()
    {
        var oldest = await AddUserAsync("oldest@example.com", BaseUtc.AddDays(-2), isActivated: true, "Alice", "Cohen");
        var middle = await AddUserAsync("noprofile@example.com", BaseUtc.AddDays(-1), isActivated: false);
        var newest = await AddUserAsync("newest@example.com", BaseUtc, isActivated: true, "Dan", "Levi");

        var page1 = await _service.GetUsersAsync(query: null, page: 1, limit: 2);
        var page2 = await _service.GetUsersAsync(query: "   ", page: 2, limit: 2);

        Assert.Multiple(() =>
        {
            Assert.That(page1.Total, Is.EqualTo(3));
            Assert.That(page1.Items.Select(u => u.UserId), Is.EqualTo(new[] { newest.Id, middle.Id }));
            Assert.That(page1.Items[1].FirstName, Is.Null);
            Assert.That(page1.Items[1].LastName, Is.Null);
            Assert.That(page1.Items[1].IsActivated, Is.False);

            Assert.That(page2.Total, Is.EqualTo(3));
            Assert.That(page2.Items.Select(u => u.UserId), Is.EqualTo(new[] { oldest.Id }));
        });
    }

    [TestCase("ALICE@EXAMPLE")]
    [TestCase("ali")]
    [TestCase("COHEN")]
    [TestCase("321654")]
    public async Task GetUsersAsync_SearchesCaseInsensitivelyAcrossEmailNamesAndGovernmentId(string query)
    {
        var target = await AddUserAsync(
            "alice@example.com",
            BaseUtc,
            isActivated: true,
            firstName: "Alice",
            lastName: "Cohen",
            governmentId: "321654987");
        await AddUserAsync(
            "bob@example.com",
            BaseUtc.AddMinutes(-1),
            isActivated: true,
            firstName: "Bob",
            lastName: "Levi",
            governmentId: "111222333");

        var result = await _service.GetUsersAsync(query, page: 1, limit: 20);

        Assert.Multiple(() =>
        {
            Assert.That(result.Total, Is.EqualTo(1));
            Assert.That(result.Items.Single().UserId, Is.EqualTo(target.Id));
        });
    }

    [Test]
    public void EscapeLikePattern_EscapesBackslashPercentAndUnderscore()
    {
        Assert.That(
            AdminUserService.EscapeLikePattern(@"100%_a\b"),
            Is.EqualTo(@"100\%\_a\\b"));
    }

    [Test]
    public async Task GetUsersAsync_WithPercentWildcardQuery_MatchesLiterally()
    {
        await AddUserAsync("alice@example.com", BaseUtc, isActivated: true, "Alice", "Cohen");

        var result = await _service.GetUsersAsync("%", page: 1, limit: 20);

        Assert.Multiple(() =>
        {
            Assert.That(result.Total, Is.Zero);
            Assert.That(result.Items, Is.Empty);
        });
    }

    [Test]
    public async Task GetUsersAsync_WithIntMaxValuePage_DoesNotOverflow()
    {
        await AddUserAsync("alice@example.com", BaseUtc, isActivated: true);

        var result = await _service.GetUsersAsync(null, page: int.MaxValue, limit: 20);

        Assert.Multiple(() =>
        {
            Assert.That(result.Total, Is.EqualTo(1));
            Assert.That(result.Items, Is.Empty);
        });
    }

    [Test]
    public async Task GetUserInstitutionsAsync_WhenUserMissing_ReturnsNotFound()
    {
        var result = await _service.GetUserInstitutionsAsync(Guid.NewGuid());

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task GetUserInstitutionsAsync_ReturnsAllTenantAssignmentsIncludingHistoricalAndSuspended_ExcludingPlatformRoles()
    {
        var user = await AddUserAsync("multi@example.com", BaseUtc, isActivated: true, "Maya", "Shapiro");

        var activeSchool = AddInstitution("Tel Aviv Academy", InstitutionStatus.Active);
        var suspendedSchool = AddInstitution("Herzliya High", InstitutionStatus.Suspended);
        var studentRole = AddRole(2, RoleNames.Student, isActive: true);
        var retiredRole = AddRole(3, RoleNames.Teacher, isActive: false);

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = _platformAdminRole.Id,
                InstitutionId = null,
                ValidFrom = new DateOnly(2025, 1, 1)
            },
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = studentRole.Id,
                InstitutionId = activeSchool.Id,
                ValidFrom = new DateOnly(2026, 9, 1),
                ValidTo = null
            },
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = retiredRole.Id,
                InstitutionId = suspendedSchool.Id,
                ValidFrom = new DateOnly(2024, 9, 1),
                ValidTo = new DateOnly(2025, 6, 30)
            });
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetUserInstitutionsAsync(user.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.UserId, Is.EqualTo(user.Id));
            Assert.That(result.Value.Assignments, Has.Count.EqualTo(2));

            Assert.That(result.Value.Assignments[0].InstitutionId, Is.EqualTo(activeSchool.Id));
            Assert.That(result.Value.Assignments[0].InstitutionName, Is.EqualTo("Tel Aviv Academy"));
            Assert.That(result.Value.Assignments[0].Role, Is.EqualTo(RoleNames.Student));
            Assert.That(result.Value.Assignments[0].ValidFrom, Is.EqualTo(new DateOnly(2026, 9, 1)));
            Assert.That(result.Value.Assignments[0].ValidTo, Is.Null);

            Assert.That(result.Value.Assignments[1].InstitutionId, Is.EqualTo(suspendedSchool.Id));
            Assert.That(result.Value.Assignments[1].InstitutionName, Is.EqualTo("Herzliya High"));
            Assert.That(result.Value.Assignments[1].Role, Is.EqualTo(RoleNames.Teacher));
            Assert.That(result.Value.Assignments[1].ValidFrom, Is.EqualTo(new DateOnly(2024, 9, 1)));
            Assert.That(result.Value.Assignments[1].ValidTo, Is.EqualTo(new DateOnly(2025, 6, 30)));
        });
    }

    [TestCase("TEACHER")]
    [TestCase("")]
    [TestCase("   ")]
    public async Task UpdatePlatformRoleAsync_WithUnsupportedRole_ReturnsValidation(string invalidRole)
    {
        var user = await AddUserAsync("user@example.com", BaseUtc, isActivated: true);

        var result = await _service.UpdatePlatformRoleAsync(
            Guid.NewGuid(),
            user.Id,
            new UpdatePlatformRoleRequest(invalidRole));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task UpdatePlatformRoleAsync_WhenTargetUserMissing_ReturnsNotFound()
    {
        var result = await _service.UpdatePlatformRoleAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new UpdatePlatformRoleRequest(RoleNames.PlatformAdmin));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task UpdatePlatformRoleAsync_Grant_AddsPlatformRoleRotatesSecurityStampAndEvictsCache_AndIsIdempotent()
    {
        var caller = await AddUserAsync("caller@example.com", BaseUtc, isActivated: true);
        var target = await AddUserAsync("target@example.com", BaseUtc, isActivated: true);
        var originalStamp = target.SecurityStamp;

        var rolesBefore = await _roleResolutionService.GetActivePlatformRolesAsync(target.Id);

        var firstGrant = await _service.UpdatePlatformRoleAsync(
            caller.Id,
            target.Id,
            new UpdatePlatformRoleRequest(RoleNames.PlatformAdmin));

        var rolesAfterFirst = await _roleResolutionService.GetActivePlatformRolesAsync(target.Id);
        var stampAfterFirst = (await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == target.Id)).SecurityStamp;

        var secondGrant = await _service.UpdatePlatformRoleAsync(
            caller.Id,
            target.Id,
            new UpdatePlatformRoleRequest(RoleNames.PlatformAdmin));

        var assignments = await _dbContext.RoleAssignments
            .Where(a => a.UserId == target.Id && a.InstitutionId == null)
            .ToListAsync();
        var stampAfterSecond = (await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == target.Id)).SecurityStamp;

        Assert.Multiple(() =>
        {
            Assert.That(rolesBefore, Is.Empty);
            Assert.That(firstGrant.Succeeded, Is.True, firstGrant.Error);
            Assert.That(rolesAfterFirst, Contains.Item(RoleNames.PlatformAdmin));
            Assert.That(stampAfterFirst, Is.Not.EqualTo(originalStamp));

            Assert.That(secondGrant.Succeeded, Is.True, secondGrant.Error);
            Assert.That(assignments, Has.Count.EqualTo(1));
            Assert.That(assignments[0].ValidFrom, Is.EqualTo(Today));
            Assert.That(assignments[0].ValidTo, Is.Null);
            Assert.That(stampAfterSecond, Is.EqualTo(stampAfterFirst));
        });
    }

    [Test]
    public async Task UpdatePlatformRoleAsync_SelfDemotion_ReturnsValidationAndPreservesRoleAndStamp()
    {
        var admin = await AddUserAsync("admin@example.com", BaseUtc, isActivated: true);
        var otherAdmin = await AddUserAsync("other@example.com", BaseUtc, isActivated: true);
        var originalStamp = admin.SecurityStamp;

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = admin.Id, RoleId = _platformAdminRole.Id, InstitutionId = null, ValidFrom = Today.AddDays(-5) },
            new RoleAssignment { UserId = otherAdmin.Id, RoleId = _platformAdminRole.Id, InstitutionId = null, ValidFrom = Today.AddDays(-5) });
        await _dbContext.SaveChangesAsync();

        var result = await _service.UpdatePlatformRoleAsync(
            admin.Id,
            admin.Id,
            new UpdatePlatformRoleRequest(null));

        var activeRoles = await _roleResolutionService.GetActivePlatformRolesAsync(admin.Id);
        var storedStamp = (await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == admin.Id)).SecurityStamp;

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(activeRoles, Contains.Item(RoleNames.PlatformAdmin));
            Assert.That(storedStamp, Is.EqualTo(originalStamp));
        });
    }

    [Test]
    public async Task UpdatePlatformRoleAsync_RevokingLastActivePlatformAdmin_ReturnsConflictEvenIfUnactivatedAdminExists()
    {
        var caller = await AddUserAsync("caller@example.com", BaseUtc, isActivated: true);
        var lastActiveAdmin = await AddUserAsync("sole@example.com", BaseUtc, isActivated: true);
        var unactivatedAdmin = await AddUserAsync("pending@example.com", BaseUtc, isActivated: false);
        var originalStamp = lastActiveAdmin.SecurityStamp;

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = lastActiveAdmin.Id, RoleId = _platformAdminRole.Id, InstitutionId = null, ValidFrom = Today.AddDays(-2) },
            new RoleAssignment { UserId = unactivatedAdmin.Id, RoleId = _platformAdminRole.Id, InstitutionId = null, ValidFrom = Today.AddDays(-2) });
        await _dbContext.SaveChangesAsync();

        var result = await _service.UpdatePlatformRoleAsync(
            caller.Id,
            lastActiveAdmin.Id,
            new UpdatePlatformRoleRequest(null));

        var activeRoles = await _roleResolutionService.GetActivePlatformRolesAsync(lastActiveAdmin.Id);
        var storedStamp = (await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == lastActiveAdmin.Id)).SecurityStamp;

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(activeRoles, Contains.Item(RoleNames.PlatformAdmin));
            Assert.That(storedStamp, Is.EqualTo(originalStamp));
        });
    }

    [Test]
    public async Task UpdatePlatformRoleAsync_RevokePriorDayAssignment_EndDatesYesterdayRotatesStampAndEvictsCache()
    {
        var caller = await AddUserAsync("caller@example.com", BaseUtc, isActivated: true);
        var target = await AddUserAsync("target@example.com", BaseUtc, isActivated: true);
        var originalStamp = target.SecurityStamp;

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = caller.Id, RoleId = _platformAdminRole.Id, InstitutionId = null, ValidFrom = Today.AddDays(-10) },
            new RoleAssignment { UserId = target.Id, RoleId = _platformAdminRole.Id, InstitutionId = null, ValidFrom = Today.AddDays(-5) });
        await _dbContext.SaveChangesAsync();

        var rolesBefore = await _roleResolutionService.GetActivePlatformRolesAsync(target.Id);

        var result = await _service.UpdatePlatformRoleAsync(
            caller.Id,
            target.Id,
            new UpdatePlatformRoleRequest(null));

        var rolesAfter = await _roleResolutionService.GetActivePlatformRolesAsync(target.Id);
        var storedAssignment = await _dbContext.RoleAssignments
            .AsNoTracking()
            .SingleAsync(a => a.UserId == target.Id && a.InstitutionId == null);
        var storedStamp = (await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == target.Id)).SecurityStamp;

        Assert.Multiple(() =>
        {
            Assert.That(rolesBefore, Contains.Item(RoleNames.PlatformAdmin));
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(rolesAfter, Is.Empty);
            Assert.That(storedAssignment.ValidTo, Is.EqualTo(Today.AddDays(-1)));
            Assert.That(storedStamp, Is.Not.EqualTo(originalStamp));
        });
    }

    [Test]
    public async Task UpdatePlatformRoleAsync_RevokeSameDayAssignment_RemovesRowRotatesStampAndEvictsCache()
    {
        var caller = await AddUserAsync("caller@example.com", BaseUtc, isActivated: true);
        var target = await AddUserAsync("target@example.com", BaseUtc, isActivated: true);
        var originalStamp = target.SecurityStamp;

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = caller.Id, RoleId = _platformAdminRole.Id, InstitutionId = null, ValidFrom = Today.AddDays(-1) },
            new RoleAssignment { UserId = target.Id, RoleId = _platformAdminRole.Id, InstitutionId = null, ValidFrom = Today });
        await _dbContext.SaveChangesAsync();

        var rolesBefore = await _roleResolutionService.GetActivePlatformRolesAsync(target.Id);

        var result = await _service.UpdatePlatformRoleAsync(
            caller.Id,
            target.Id,
            new UpdatePlatformRoleRequest(null));

        var rolesAfter = await _roleResolutionService.GetActivePlatformRolesAsync(target.Id);
        var remainingAssignments = await _dbContext.RoleAssignments
            .CountAsync(a => a.UserId == target.Id && a.InstitutionId == null);
        var storedStamp = (await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == target.Id)).SecurityStamp;

        Assert.Multiple(() =>
        {
            Assert.That(rolesBefore, Contains.Item(RoleNames.PlatformAdmin));
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(rolesAfter, Is.Empty);
            Assert.That(remainingAssignments, Is.Zero);
            Assert.That(storedStamp, Is.Not.EqualTo(originalStamp));
        });
    }

    private async Task<User> AddUserAsync(
        string email,
        DateTime createdAt,
        bool isActivated,
        string? firstName = null,
        string? lastName = null,
        string? governmentId = null)
    {
        var user = new User
        {
            Email = email,
            PasswordHash = isActivated ? "hash" : string.Empty,
            IsActivated = isActivated,
            DateCreated = createdAt
        };
        _dbContext.Users.Add(user);

        if (firstName is not null && lastName is not null)
        {
            _dbContext.UserInfos.Add(new UserInfo
            {
                UserId = user.Id,
                User = user,
                FirstName = firstName,
                LastName = lastName,
                GovernmentId = governmentId
            });
        }

        await _dbContext.SaveChangesAsync();
        return user;
    }

    private Institution AddInstitution(string name, InstitutionStatus status)
    {
        var institution = new Institution
        {
            Name = name,
            Type = "HIGH_SCHOOL",
            TimeZoneId = "Asia/Jerusalem",
            Status = status,
            DateCreated = BaseUtc
        };
        _dbContext.Institutions.Add(institution);
        return institution;
    }

    private Role AddRole(long id, string name, bool isActive)
    {
        var role = new Role { Id = id, Name = name, IsActive = isActive };
        _dbContext.Roles.Add(role);
        return role;
    }
}
