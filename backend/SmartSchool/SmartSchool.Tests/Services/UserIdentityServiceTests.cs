using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Services;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class UserIdentityServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 11, 18, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private UserIdentityService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"user-identity-tests-{Guid.NewGuid()}")
                .Options);
        _service = new UserIdentityService(_dbContext, new FixedTimeProvider(FixedUtcNow));
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task GetCurrentUserAsync_WhenUserHasProfile_ReturnsIdentityWithNames()
    {
        var user = new User
        {
            Email = "teacher@example.com",
            PasswordHash = "hash",
            IsActivated = true,
            UserInfo = new UserInfo
            {
                FirstName = "Ada",
                LastName = "Lovelace"
            }
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetCurrentUserAsync(user.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.Id, Is.EqualTo(user.Id));
            Assert.That(result.Value.Email, Is.EqualTo("teacher@example.com"));
            Assert.That(result.Value.FirstName, Is.EqualTo("Ada"));
            Assert.That(result.Value.LastName, Is.EqualTo("Lovelace"));
        });
    }

    [Test]
    public async Task GetCurrentUserAsync_WhenUserHasNoProfile_ReturnsIdentityWithNullNames()
    {
        var user = new User
        {
            Email = "admin@smartschool.local",
            PasswordHash = "hash",
            IsActivated = true
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetCurrentUserAsync(user.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.Id, Is.EqualTo(user.Id));
            Assert.That(result.Value.Email, Is.EqualTo("admin@smartschool.local"));
            Assert.That(result.Value.FirstName, Is.Null);
            Assert.That(result.Value.LastName, Is.Null);
        });
    }

    [Test]
    public async Task GetCurrentUserAsync_WhenUserDoesNotExist_ReturnsUnauthorizedFailure()
    {
        var result = await _service.GetCurrentUserAsync(Guid.NewGuid());

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Unauthorized));
            Assert.That(result.Value, Is.Null);
        });
    }

    [Test]
    public async Task GetMyInstitutionsAsync_ReturnsOnlyActiveMembershipsInActiveInstitutions()
    {
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);

        var alpha = await AddInstitutionAsync("Alpha Academy", InstitutionStatus.Active);
        var beta = await AddInstitutionAsync("Beta High", InstitutionStatus.Active);
        var suspended = await AddInstitutionAsync("Suspended School", InstitutionStatus.Suspended);
        var archived = await AddInstitutionAsync("Archived School", InstitutionStatus.Archived);

        var teacherRole = await AddRoleAsync(1, RoleNames.Teacher);
        var parentRole = await AddRoleAsync(2, RoleNames.Parent);
        var studentRole = await AddRoleAsync(3, RoleNames.Student);
        var inactiveRole = await AddRoleAsync(4, RoleNames.InstitutionManager, isActive: false);
        var platformRole = await AddRoleAsync(5, RoleNames.PlatformAdmin);

        var user = await AddUserAsync("user@example.com");
        var otherUser = await AddUserAsync("other@example.com");

        _dbContext.RoleAssignments.AddRange(
            // Two active roles in Beta High (open-ended and inclusive ValidTo = today).
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = teacherRole.Id,
                InstitutionId = beta.Id,
                ValidFrom = today.AddDays(-30)
            },
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = parentRole.Id,
                InstitutionId = beta.Id,
                ValidFrom = today.AddDays(-10),
                ValidTo = today
            },
            // Active role in Alpha Academy (should sort before Beta High).
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = studentRole.Id,
                InstitutionId = alpha.Id,
                ValidFrom = today
            },
            // Expired, future-dated, inactive role, suspended/archived schools, platform-wide, other user.
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = studentRole.Id,
                InstitutionId = beta.Id,
                ValidFrom = today.AddDays(-20),
                ValidTo = today.AddDays(-1)
            },
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = studentRole.Id,
                InstitutionId = beta.Id,
                ValidFrom = today.AddDays(1)
            },
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = inactiveRole.Id,
                InstitutionId = alpha.Id,
                ValidFrom = today
            },
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = teacherRole.Id,
                InstitutionId = suspended.Id,
                ValidFrom = today
            },
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = teacherRole.Id,
                InstitutionId = archived.Id,
                ValidFrom = today
            },
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = platformRole.Id,
                InstitutionId = null,
                ValidFrom = today
            },
            new RoleAssignment
            {
                UserId = otherUser.Id,
                RoleId = teacherRole.Id,
                InstitutionId = alpha.Id,
                ValidFrom = today
            });
        await _dbContext.SaveChangesAsync();

        var response = await _service.GetMyInstitutionsAsync(user.Id);

        Assert.Multiple(() =>
        {
            Assert.That(response.UserId, Is.EqualTo(user.Id));
            Assert.That(response.Institutions, Has.Count.EqualTo(3));

            Assert.That(response.Institutions[0].InstitutionId, Is.EqualTo(alpha.Id));
            Assert.That(response.Institutions[0].InstitutionName, Is.EqualTo("Alpha Academy"));
            Assert.That(response.Institutions[0].Role, Is.EqualTo(RoleNames.Student));

            Assert.That(response.Institutions[1].InstitutionId, Is.EqualTo(beta.Id));
            Assert.That(response.Institutions[1].Role, Is.EqualTo(RoleNames.Parent));
            Assert.That(response.Institutions[1].ValidTo, Is.EqualTo(today));

            Assert.That(response.Institutions[2].InstitutionId, Is.EqualTo(beta.Id));
            Assert.That(response.Institutions[2].Role, Is.EqualTo(RoleNames.Teacher));
            Assert.That(response.Institutions[2].ValidTo, Is.Null);
        });
    }

    [Test]
    public async Task GetMyInstitutionsAsync_UsesEachInstitutionsTimeZoneForToday()
    {
        // At 22:30 UTC on Nov 18, Asia/Jerusalem is already Nov 19 while UTC is still Nov 18.
        var lateUtc = new DateTimeOffset(2026, 11, 18, 22, 30, 0, TimeSpan.Zero);
        var service = new UserIdentityService(_dbContext, new FixedTimeProvider(lateUtc));

        var jerusalemSchool = await AddInstitutionAsync("Jerusalem High", InstitutionStatus.Active, "Asia/Jerusalem");
        var utcSchool = await AddInstitutionAsync("UTC High", InstitutionStatus.Active, "UTC");
        var role = await AddRoleAsync(1, RoleNames.Teacher);
        var user = await AddUserAsync("user@example.com");

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = role.Id,
                InstitutionId = jerusalemSchool.Id,
                ValidFrom = new DateOnly(2026, 11, 19)
            },
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = role.Id,
                InstitutionId = utcSchool.Id,
                ValidFrom = new DateOnly(2026, 11, 19)
            });
        await _dbContext.SaveChangesAsync();

        var response = await service.GetMyInstitutionsAsync(user.Id);

        Assert.That(response.Institutions, Has.Count.EqualTo(1));
        Assert.That(response.Institutions[0].InstitutionId, Is.EqualTo(jerusalemSchool.Id));
    }

    [Test]
    public async Task GetMyInstitutionsAsync_WhenUserHasNoActiveMemberships_ReturnsEmptyList()
    {
        var user = await AddUserAsync("empty@example.com");

        var response = await _service.GetMyInstitutionsAsync(user.Id);

        Assert.Multiple(() =>
        {
            Assert.That(response.UserId, Is.EqualTo(user.Id));
            Assert.That(response.Institutions, Is.Empty);
        });
    }

    private async Task<Institution> AddInstitutionAsync(
        string name,
        InstitutionStatus status,
        string timeZoneId = "UTC")
    {
        var institution = new Institution
        {
            Name = name,
            Type = "HIGH_SCHOOL",
            TimeZoneId = timeZoneId,
            Status = status,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Institutions.Add(institution);
        await _dbContext.SaveChangesAsync();
        return institution;
    }

    private async Task<Role> AddRoleAsync(long id, string name, bool isActive = true)
    {
        var role = new Role { Id = id, Name = name, IsActive = isActive };
        _dbContext.Roles.Add(role);
        await _dbContext.SaveChangesAsync();
        return role;
    }

    private async Task<User> AddUserAsync(string email)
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

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
