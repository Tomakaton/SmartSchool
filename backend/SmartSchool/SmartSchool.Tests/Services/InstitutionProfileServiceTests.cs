using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Institutions;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class InstitutionProfileServiceTests
{
    private ApplicationDbContext _dbContext = null!;
    private InstitutionProfileService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"institution-profile-tests-{Guid.NewGuid()}")
                .Options);
        _service = new InstitutionProfileService(_dbContext);
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task GetProfileAsync_WhenInstitutionExists_ReturnsProfile()
    {
        var createdAt = new DateTime(2026, 8, 15, 10, 0, 0, DateTimeKind.Utc);
        var institution = new Institution
        {
            Name = "Central High School",
            Type = "HIGH_SCHOOL",
            Address = "1 Herzl St, Herzliya",
            TimeZoneId = "Asia/Jerusalem",
            Status = InstitutionStatus.Active,
            DateCreated = createdAt
        };
        _dbContext.Institutions.Add(institution);
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetProfileAsync(institution.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.Id, Is.EqualTo(institution.Id));
            Assert.That(result.Value.Name, Is.EqualTo("Central High School"));
            Assert.That(result.Value.InstitutionType, Is.EqualTo("HIGH_SCHOOL"));
            Assert.That(result.Value.Address, Is.EqualTo("1 Herzl St, Herzliya"));
            Assert.That(result.Value.Status, Is.EqualTo(InstitutionStatus.Active));
            Assert.That(result.Value.TimeZoneId, Is.EqualTo("Asia/Jerusalem"));
            Assert.That(result.Value.CreatedAt, Is.EqualTo(createdAt));
        });
    }

    [Test]
    public async Task GetProfileAsync_WhenInstitutionMissing_ReturnsNotFound()
    {
        var result = await _service.GetProfileAsync(Guid.NewGuid());

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }
}
