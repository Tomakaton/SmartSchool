using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Users;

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

    [Test]
    public async Task GetUserInstitutionRolesAsync_WhenCallerIsSelf_ReturnsActiveRolesAcrossActiveInstitutions()
    {
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        var schoolA = await AddInstitutionAsync("Alpha Academy", InstitutionStatus.Active);
        var schoolB = await AddInstitutionAsync("North Academy", InstitutionStatus.Active);
        var suspended = await AddInstitutionAsync("Suspended High", InstitutionStatus.Suspended);

        var teacherRole = await AddRoleAsync(1, RoleNames.Teacher);
        var parentRole = await AddRoleAsync(2, RoleNames.Parent);
        var user = await AddUserAsync("teacher@example.com");

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = user.Id, RoleId = teacherRole.Id, InstitutionId = schoolA.Id, ValidFrom = today },
            new RoleAssignment { UserId = user.Id, RoleId = parentRole.Id, InstitutionId = schoolB.Id, ValidFrom = today },
            new RoleAssignment { UserId = user.Id, RoleId = teacherRole.Id, InstitutionId = suspended.Id, ValidFrom = today },
            new RoleAssignment { UserId = user.Id, RoleId = parentRole.Id, InstitutionId = schoolA.Id, ValidFrom = today.AddDays(-5), ValidTo = today.AddDays(-1) });
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetUserInstitutionRolesAsync(user.Id, user.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value, Has.Count.EqualTo(2));
            Assert.That(result.Value![0].InstitutionId, Is.EqualTo(schoolA.Id));
            Assert.That(result.Value[0].InstitutionName, Is.EqualTo("Alpha Academy"));
            Assert.That(result.Value[0].Role, Is.EqualTo(RoleNames.Teacher));
            Assert.That(result.Value[1].InstitutionId, Is.EqualTo(schoolB.Id));
            Assert.That(result.Value[1].Role, Is.EqualTo(RoleNames.Parent));
        });
    }

    [TestCase(RoleNames.InstitutionManager)]
    [TestCase(RoleNames.InstitutionAdmin)]
    public async Task GetUserInstitutionRolesAsync_WhenCallerManagesSharedActiveInstitution_ReturnsTargetRoles(
        string managerRoleName)
    {
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        var sharedSchool = await AddInstitutionAsync("Shared High", InstitutionStatus.Active);
        var otherSchool = await AddInstitutionAsync("Other High", InstitutionStatus.Active);

        var managerRole = await AddRoleAsync(1, managerRoleName);
        var teacherRole = await AddRoleAsync(2, RoleNames.Teacher);
        var parentRole = await AddRoleAsync(3, RoleNames.Parent);

        var caller = await AddUserAsync("manager@example.com");
        var target = await AddUserAsync("teacher@example.com");

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = caller.Id, RoleId = managerRole.Id, InstitutionId = sharedSchool.Id, ValidFrom = today },
            new RoleAssignment { UserId = target.Id, RoleId = teacherRole.Id, InstitutionId = sharedSchool.Id, ValidFrom = today },
            new RoleAssignment { UserId = target.Id, RoleId = parentRole.Id, InstitutionId = otherSchool.Id, ValidFrom = today });
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetUserInstitutionRolesAsync(caller.Id, target.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value, Has.Count.EqualTo(2));
            Assert.That(result.Value!.Select(r => r.InstitutionId), Is.EquivalentTo([sharedSchool.Id, otherSchool.Id]));
        });
    }

    [Test]
    public async Task GetUserInstitutionRolesAsync_WhenCallerIsNotSelfAndLacksSharedManagerRole_ReturnsForbidden()
    {
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        var schoolA = await AddInstitutionAsync("School A", InstitutionStatus.Active);
        var schoolB = await AddInstitutionAsync("School B", InstitutionStatus.Active);
        var suspendedShared = await AddInstitutionAsync("Suspended Shared", InstitutionStatus.Suspended);

        var managerRole = await AddRoleAsync(1, RoleNames.InstitutionManager);
        var teacherRole = await AddRoleAsync(2, RoleNames.Teacher);
        var platformAdminRole = await AddRoleAsync(3, RoleNames.PlatformAdmin);

        var target = await AddUserAsync("target@example.com");
        var peerTeacher = await AddUserAsync("peer@example.com");
        var otherSchoolManager = await AddUserAsync("other-mgr@example.com");
        var expiredManager = await AddUserAsync("expired-mgr@example.com");
        var suspendedSchoolManager = await AddUserAsync("suspended-mgr@example.com");
        var platformAdmin = await AddUserAsync("platform@example.com");

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = target.Id, RoleId = teacherRole.Id, InstitutionId = schoolA.Id, ValidFrom = today },
            new RoleAssignment { UserId = target.Id, RoleId = teacherRole.Id, InstitutionId = suspendedShared.Id, ValidFrom = today },
            new RoleAssignment { UserId = peerTeacher.Id, RoleId = teacherRole.Id, InstitutionId = schoolA.Id, ValidFrom = today },
            new RoleAssignment { UserId = otherSchoolManager.Id, RoleId = managerRole.Id, InstitutionId = schoolB.Id, ValidFrom = today },
            new RoleAssignment { UserId = expiredManager.Id, RoleId = managerRole.Id, InstitutionId = schoolA.Id, ValidFrom = today.AddDays(-10), ValidTo = today.AddDays(-1) },
            new RoleAssignment { UserId = suspendedSchoolManager.Id, RoleId = managerRole.Id, InstitutionId = suspendedShared.Id, ValidFrom = today },
            new RoleAssignment { UserId = platformAdmin.Id, RoleId = platformAdminRole.Id, InstitutionId = null, ValidFrom = today });
        await _dbContext.SaveChangesAsync();

        var peerResult = await _service.GetUserInstitutionRolesAsync(peerTeacher.Id, target.Id);
        var otherSchoolResult = await _service.GetUserInstitutionRolesAsync(otherSchoolManager.Id, target.Id);
        var expiredResult = await _service.GetUserInstitutionRolesAsync(expiredManager.Id, target.Id);
        var suspendedResult = await _service.GetUserInstitutionRolesAsync(suspendedSchoolManager.Id, target.Id);
        var platformResult = await _service.GetUserInstitutionRolesAsync(platformAdmin.Id, target.Id);
        var unknownTargetResult = await _service.GetUserInstitutionRolesAsync(otherSchoolManager.Id, Guid.NewGuid());

        Assert.Multiple(() =>
        {
            Assert.That(peerResult.ErrorKind, Is.EqualTo(ResultErrorKind.Forbidden));
            Assert.That(otherSchoolResult.ErrorKind, Is.EqualTo(ResultErrorKind.Forbidden));
            Assert.That(expiredResult.ErrorKind, Is.EqualTo(ResultErrorKind.Forbidden));
            Assert.That(suspendedResult.ErrorKind, Is.EqualTo(ResultErrorKind.Forbidden));
            Assert.That(platformResult.ErrorKind, Is.EqualTo(ResultErrorKind.Forbidden));
            Assert.That(unknownTargetResult.ErrorKind, Is.EqualTo(ResultErrorKind.Forbidden));
        });
    }

    [Test]
    public async Task GetUserInfoAsync_WhenCallerIsSelf_ReturnsProfile()
    {
        var user = await AddUserAsync("student@example.com");
        _dbContext.UserInfos.Add(new UserInfo
        {
            UserId = user.Id,
            FirstName = "First",
            LastName = "Last",
            GovernmentId = "1234567890",
            DateOfBirth = new DateOnly(2012, 4, 21),
            Gender = Gender.Male,
            PhoneNumber = "+9725123456789"
        });
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetUserInfoAsync(user.Id, user.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.FirstName, Is.EqualTo("First"));
            Assert.That(result.Value.LastName, Is.EqualTo("Last"));
            Assert.That(result.Value.GovernmentId, Is.EqualTo("1234567890"));
            Assert.That(result.Value.DateOfBirth, Is.EqualTo(new DateOnly(2012, 4, 21)));
            Assert.That(result.Value.Gender, Is.EqualTo(Gender.Male));
            Assert.That(result.Value.PhoneNumber, Is.EqualTo("+9725123456789"));
        });
    }

    [Test]
    public async Task GetUserInfoAsync_WhenCallerIsSelfWithoutProfile_ReturnsNotFound()
    {
        var user = await AddUserAsync("noprofile@example.com");

        var result = await _service.GetUserInfoAsync(user.Id, user.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [TestCase(RoleNames.InstitutionManager)]
    [TestCase(RoleNames.InstitutionAdmin)]
    public async Task GetUserInfoAsync_WhenCallerManagesSharedActiveInstitution_ReturnsTargetProfile(
        string managerRoleName)
    {
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        var school = await AddInstitutionAsync("Shared School", InstitutionStatus.Active);
        var managerRole = await AddRoleAsync(1, managerRoleName);
        var studentRole = await AddRoleAsync(2, RoleNames.Student);

        var caller = await AddUserAsync("manager@example.com");
        var target = await AddUserAsync("student@example.com");
        _dbContext.UserInfos.Add(new UserInfo
        {
            UserId = target.Id,
            FirstName = "John",
            LastName = "Doe",
            GovernmentId = "987654321"
        });
        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = caller.Id, RoleId = managerRole.Id, InstitutionId = school.Id, ValidFrom = today },
            new RoleAssignment { UserId = target.Id, RoleId = studentRole.Id, InstitutionId = school.Id, ValidFrom = today });
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetUserInfoAsync(caller.Id, target.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.FirstName, Is.EqualTo("John"));
            Assert.That(result.Value.LastName, Is.EqualTo("Doe"));
            Assert.That(result.Value.GovernmentId, Is.EqualTo("987654321"));
        });
    }

    [Test]
    public async Task GetUserInfoAsync_WhenUnauthorizedOrOutOfScope_ReturnsNotFound()
    {
        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        var schoolA = await AddInstitutionAsync("School A", InstitutionStatus.Active);
        var schoolB = await AddInstitutionAsync("School B", InstitutionStatus.Active);
        var suspendedShared = await AddInstitutionAsync("Suspended Shared", InstitutionStatus.Suspended);

        var managerRole = await AddRoleAsync(1, RoleNames.InstitutionManager);
        var teacherRole = await AddRoleAsync(2, RoleNames.Teacher);
        var platformAdminRole = await AddRoleAsync(3, RoleNames.PlatformAdmin);

        var target = await AddUserAsync("target@example.com");
        _dbContext.UserInfos.Add(new UserInfo
        {
            UserId = target.Id,
            FirstName = "Target",
            LastName = "User",
            GovernmentId = "111222333"
        });
        var peerTeacher = await AddUserAsync("peer@example.com");
        var otherSchoolManager = await AddUserAsync("other-mgr@example.com");
        var expiredManager = await AddUserAsync("expired-mgr@example.com");
        var suspendedSchoolManager = await AddUserAsync("suspended-mgr@example.com");
        var platformAdmin = await AddUserAsync("platform@example.com");

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = target.Id, RoleId = teacherRole.Id, InstitutionId = schoolA.Id, ValidFrom = today },
            new RoleAssignment { UserId = target.Id, RoleId = teacherRole.Id, InstitutionId = suspendedShared.Id, ValidFrom = today },
            new RoleAssignment { UserId = peerTeacher.Id, RoleId = teacherRole.Id, InstitutionId = schoolA.Id, ValidFrom = today },
            new RoleAssignment { UserId = otherSchoolManager.Id, RoleId = managerRole.Id, InstitutionId = schoolB.Id, ValidFrom = today },
            new RoleAssignment { UserId = expiredManager.Id, RoleId = managerRole.Id, InstitutionId = schoolA.Id, ValidFrom = today.AddDays(-10), ValidTo = today.AddDays(-1) },
            new RoleAssignment { UserId = suspendedSchoolManager.Id, RoleId = managerRole.Id, InstitutionId = suspendedShared.Id, ValidFrom = today },
            new RoleAssignment { UserId = platformAdmin.Id, RoleId = platformAdminRole.Id, InstitutionId = null, ValidFrom = today });
        await _dbContext.SaveChangesAsync();

        var peerResult = await _service.GetUserInfoAsync(peerTeacher.Id, target.Id);
        var otherSchoolResult = await _service.GetUserInfoAsync(otherSchoolManager.Id, target.Id);
        var expiredResult = await _service.GetUserInfoAsync(expiredManager.Id, target.Id);
        var suspendedResult = await _service.GetUserInfoAsync(suspendedSchoolManager.Id, target.Id);
        var platformResult = await _service.GetUserInfoAsync(platformAdmin.Id, target.Id);
        var unknownTargetResult = await _service.GetUserInfoAsync(otherSchoolManager.Id, Guid.NewGuid());

        Assert.Multiple(() =>
        {
            Assert.That(peerResult.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(otherSchoolResult.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(expiredResult.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(suspendedResult.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(platformResult.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(unknownTargetResult.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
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
