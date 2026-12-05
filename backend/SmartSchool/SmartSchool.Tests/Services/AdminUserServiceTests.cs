using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Admin;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class AdminUserServiceTests
{
    private static readonly DateTime BaseUtc = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);

    private ApplicationDbContext _dbContext = null!;
    private AdminUserService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"admin-user-tests-{Guid.NewGuid()}")
                .Options);
        _service = new AdminUserService(_dbContext);
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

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
        var platformRole = AddRole(1, RoleNames.PlatformAdmin, isActive: true);
        var studentRole = AddRole(2, RoleNames.Student, isActive: true);
        var retiredRole = AddRole(3, RoleNames.Teacher, isActive: false);

        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment
            {
                UserId = user.Id,
                RoleId = platformRole.Id,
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
