using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Services;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class UserIdentityServiceTests
{
    private ApplicationDbContext _dbContext = null!;
    private UserIdentityService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"user-identity-tests-{Guid.NewGuid()}")
                .Options);
        _service = new UserIdentityService(_dbContext);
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
}
