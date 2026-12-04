using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Users;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class RoleResolutionServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 11, 18, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private IMemoryCache _cache = null!;
    private RoleResolutionService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"role-resolution-tests-{Guid.NewGuid()}")
                .Options);
        _cache = new MemoryCache(new MemoryCacheOptions());
        _service = new RoleResolutionService(_dbContext, _cache, new FixedTimeProvider(FixedUtcNow));
    }

    [TearDown]
    public void TearDown()
    {
        _cache.Dispose();
        _dbContext.Dispose();
    }

    [Test]
    public async Task GetActiveInstitutionRolesAsync_FiltersByInstitutionDateWindowAndRoleStatus()
    {
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        var schoolA = await AddInstitutionAsync(InstitutionStatus.Active);
        var schoolB = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();

        var teacherRole = await AddRoleAsync(1, RoleNames.Teacher, isActive: true);
        var parentRole = await AddRoleAsync(2, RoleNames.Parent, isActive: true);
        var studentRole = await AddRoleAsync(3, RoleNames.Student, isActive: true);
        var inactiveRole = await AddRoleAsync(4, RoleNames.InstitutionManager, isActive: false);
        var platformRole = await AddRoleAsync(5, RoleNames.PlatformAdmin, isActive: true);

        _dbContext.RoleAssignments.AddRange(
            // Open-ended active assignment in school A.
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = teacherRole.Id,
                InstitutionId = schoolA.Id,
                ValidFrom = today.AddDays(-10)
            },
            // Bounded assignment ending today (inclusive) in school A.
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = parentRole.Id,
                InstitutionId = schoolA.Id,
                ValidFrom = today.AddDays(-10),
                ValidTo = today
            },
            // Expired yesterday in school A.
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = studentRole.Id,
                InstitutionId = schoolA.Id,
                ValidFrom = today.AddDays(-10),
                ValidTo = today.AddDays(-1)
            },
            // Future-dated in school A.
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = studentRole.Id,
                InstitutionId = schoolA.Id,
                ValidFrom = today.AddDays(1)
            },
            // Inactive role in school A.
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = inactiveRole.Id,
                InstitutionId = schoolA.Id,
                ValidFrom = today
            },
            // Active role in school B (different tenant).
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = studentRole.Id,
                InstitutionId = schoolB.Id,
                ValidFrom = today
            },
            // Platform-wide role (InstitutionId == null).
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = platformRole.Id,
                InstitutionId = null,
                ValidFrom = today
            });
        await _dbContext.SaveChangesAsync();

        var roles = await _service.GetActiveInstitutionRolesAsync(user.Id, schoolA.Id);

        Assert.That(roles, Is.EquivalentTo([RoleNames.Teacher, RoleNames.Parent]));
    }

    [TestCase(InstitutionStatus.Suspended)]
    [TestCase(InstitutionStatus.Archived)]
    public async Task GetActiveInstitutionRolesAsync_WhenInstitutionIsNotActive_ReturnsEmpty(
        InstitutionStatus status)
    {
        var school = await AddInstitutionAsync(status);
        var user = await AddUserAsync();
        var role = await AddRoleAsync(1, RoleNames.Teacher);

        _dbContext.RoleAssignments.Add(new RoleAssignment
        {
            UserId = user.Id,
            RoleId = role.Id,
            InstitutionId = school.Id,
            ValidFrom = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime)
        });
        await _dbContext.SaveChangesAsync();

        var roles = await _service.GetActiveInstitutionRolesAsync(user.Id, school.Id);

        Assert.That(roles, Is.Empty);
    }

    [Test]
    public async Task GetActiveInstitutionRolesAsync_UsesInstitutionTimeZoneForToday()
    {
        // 22:30 UTC on Nov 18 is already 00:30 on Nov 19 in Asia/Jerusalem (UTC+2).
        var lateUtc = new DateTimeOffset(2026, 11, 18, 22, 30, 0, TimeSpan.Zero);
        var service = new RoleResolutionService(_dbContext, _cache, new FixedTimeProvider(lateUtc));

        var school = await AddInstitutionAsync(InstitutionStatus.Active, "Asia/Jerusalem");
        var user = await AddUserAsync();
        var role = await AddRoleAsync(1, RoleNames.Teacher);

        _dbContext.RoleAssignments.Add(new RoleAssignment
        {
            UserId = user.Id,
            RoleId = role.Id,
            InstitutionId = school.Id,
            ValidFrom = new DateOnly(2026, 11, 19)
        });
        await _dbContext.SaveChangesAsync();

        var roles = await service.GetActiveInstitutionRolesAsync(user.Id, school.Id);

        Assert.That(roles, Is.EquivalentTo([RoleNames.Teacher]));
    }

    [Test]
    public async Task EvictUserRoles_ClearsOnlyTargetUserInstitutionCache()
    {
        var schoolA = await AddInstitutionAsync(InstitutionStatus.Active);
        var schoolB = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        var teacherRole = await AddRoleAsync(1, RoleNames.Teacher);
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);

        var assignmentA = new RoleAssignment
        {
            UserId = user.Id,
            RoleId = teacherRole.Id,
            InstitutionId = schoolA.Id,
            ValidFrom = today
        };
        var assignmentB = new RoleAssignment
        {
            UserId = user.Id,
            RoleId = teacherRole.Id,
            InstitutionId = schoolB.Id,
            ValidFrom = today
        };
        _dbContext.RoleAssignments.AddRange(assignmentA, assignmentB);
        await _dbContext.SaveChangesAsync();

        // Warm both caches.
        Assert.That(await _service.GetActiveInstitutionRolesAsync(user.Id, schoolA.Id),
            Is.EquivalentTo([RoleNames.Teacher]));
        Assert.That(await _service.GetActiveInstitutionRolesAsync(user.Id, schoolB.Id),
            Is.EquivalentTo([RoleNames.Teacher]));

        // End both assignments in DB.
        assignmentA.ValidTo = today.AddDays(-1);
        assignmentB.ValidTo = today.AddDays(-1);
        await _dbContext.SaveChangesAsync();

        // Before eviction, both remain cached.
        Assert.That(await _service.GetActiveInstitutionRolesAsync(user.Id, schoolA.Id),
            Is.EquivalentTo([RoleNames.Teacher]));

        // Evict only school A; school A updates immediately while school B stays cached.
        _service.EvictUserRoles(user.Id, schoolA.Id);

        var rolesAfterEvictA = await _service.GetActiveInstitutionRolesAsync(user.Id, schoolA.Id);
        var rolesAfterEvictB = await _service.GetActiveInstitutionRolesAsync(user.Id, schoolB.Id);

        Assert.Multiple(() =>
        {
            Assert.That(rolesAfterEvictA, Is.Empty);
            Assert.That(rolesAfterEvictB, Is.EquivalentTo([RoleNames.Teacher]));
        });
    }

    [Test]
    public async Task EvictInstitution_EvictsAllCachedUsersForThatInstitution()
    {
        var schoolA = await AddInstitutionAsync(InstitutionStatus.Active);
        var schoolB = await AddInstitutionAsync(InstitutionStatus.Active);
        var user1 = await AddUserAsync("u1@example.com");
        var user2 = await AddUserAsync("u2@example.com");
        var teacherRole = await AddRoleAsync(1, RoleNames.Teacher);
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = user1.Id, RoleId = teacherRole.Id, InstitutionId = schoolA.Id, ValidFrom = today },
            new RoleAssignment { UserId = user2.Id, RoleId = teacherRole.Id, InstitutionId = schoolA.Id, ValidFrom = today },
            new RoleAssignment { UserId = user1.Id, RoleId = teacherRole.Id, InstitutionId = schoolB.Id, ValidFrom = today });
        await _dbContext.SaveChangesAsync();

        // Warm caches.
        await _service.GetActiveInstitutionRolesAsync(user1.Id, schoolA.Id);
        await _service.GetActiveInstitutionRolesAsync(user2.Id, schoolA.Id);
        await _service.GetActiveInstitutionRolesAsync(user1.Id, schoolB.Id);

        // Suspend school A and school B in DB, then evict only school A.
        schoolA.Status = InstitutionStatus.Suspended;
        schoolB.Status = InstitutionStatus.Suspended;
        await _dbContext.SaveChangesAsync();

        _service.EvictInstitution(schoolA.Id);

        var user1SchoolA = await _service.GetActiveInstitutionRolesAsync(user1.Id, schoolA.Id);
        var user2SchoolA = await _service.GetActiveInstitutionRolesAsync(user2.Id, schoolA.Id);
        var user1SchoolB = await _service.GetActiveInstitutionRolesAsync(user1.Id, schoolB.Id);

        Assert.Multiple(() =>
        {
            Assert.That(user1SchoolA, Is.Empty);
            Assert.That(user2SchoolA, Is.Empty);
            Assert.That(user1SchoolB, Is.EquivalentTo([RoleNames.Teacher]));
        });
    }

    [Test]
    public async Task GetActivePlatformRolesAsync_ReturnsOnlyPlatformWideActiveRolesAndSupportsEviction()
    {
        var school = await AddInstitutionAsync(InstitutionStatus.Active);
        var user = await AddUserAsync();
        var platformRole = await AddRoleAsync(1, RoleNames.PlatformAdmin);
        var teacherRole = await AddRoleAsync(2, RoleNames.Teacher);
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);

        var platformAssignment = new RoleAssignment
        {
            UserId = user.Id,
            RoleId = platformRole.Id,
            InstitutionId = null,
            ValidFrom = today
        };
        _dbContext.RoleAssignments.AddRange(
            platformAssignment,
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = teacherRole.Id,
                InstitutionId = school.Id,
                ValidFrom = today
            });
        await _dbContext.SaveChangesAsync();

        var initial = await _service.GetActivePlatformRolesAsync(user.Id);
        Assert.That(initial, Is.EquivalentTo([RoleNames.PlatformAdmin]));

        platformAssignment.ValidTo = today.AddDays(-1);
        await _dbContext.SaveChangesAsync();

        _service.EvictUserRoles(user.Id, null);

        var afterEviction = await _service.GetActivePlatformRolesAsync(user.Id);
        Assert.That(afterEviction, Is.Empty);
    }

    private async Task<Institution> AddInstitutionAsync(
        InstitutionStatus status,
        string timeZoneId = "UTC")
    {
        var institution = new Institution
        {
            Name = "Test School",
            Type = "HIGH_SCHOOL",
            TimeZoneId = timeZoneId,
            Status = status,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Institutions.Add(institution);
        await _dbContext.SaveChangesAsync();
        return institution;
    }

    private async Task<User> AddUserAsync(string email = "user@example.com")
    {
        var user = new User
        {
            Email = email,
            PasswordHash = "hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();
        return user;
    }

    private async Task<Role> AddRoleAsync(long id, string name, bool isActive = true)
    {
        var role = new Role { Id = id, Name = name, IsActive = isActive };
        _dbContext.Roles.Add(role);
        await _dbContext.SaveChangesAsync();
        return role;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
