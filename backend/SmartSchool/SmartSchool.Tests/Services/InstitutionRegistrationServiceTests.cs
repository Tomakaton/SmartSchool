using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Data;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Institutions;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class InstitutionRegistrationServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 4, 15, 30, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private InstitutionRegistrationService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"institution-registration-tests-{Guid.NewGuid()}")
                .Options);
        _service = new InstitutionRegistrationService(_dbContext, new FixedTimeProvider(FixedUtcNow));
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task SubmitRequestAsync_WithValidInput_PersistsPendingRequestAndNormalizesFields()
    {
        var request = new SubmitInstitutionRegistrationRequest(
            "  Haifa Science School  ",
            "  HIGH_SCHOOL ",
            "  10 Technion Way, Haifa  ",
            " Asia/Jerusalem ",
            "  Principal@HaifaScience.EDU ",
            " David ",
            " Levi ",
            " 123456789 ",
            new DateOnly(1980, 5, 14),
            Gender.Female,
            " +972501234567 ");

        var result = await _service.SubmitRequestAsync(request);
        var stored = await _dbContext.InstitutionRegistrationRequests.SingleOrDefaultAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.Id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(result.Value.InstitutionName, Is.EqualTo("Haifa Science School"));
            Assert.That(result.Value.InstitutionType, Is.EqualTo("HIGH_SCHOOL"));
            Assert.That(result.Value.Address, Is.EqualTo("10 Technion Way, Haifa"));
            Assert.That(result.Value.TimeZoneId, Is.EqualTo("Asia/Jerusalem"));
            Assert.That(result.Value.ContactEmail, Is.EqualTo("principal@haifascience.edu"));
            Assert.That(result.Value.ContactFirstName, Is.EqualTo("David"));
            Assert.That(result.Value.ContactLastName, Is.EqualTo("Levi"));
            Assert.That(result.Value.Status, Is.EqualTo(InstitutionRegistrationRequestStatus.Pending));
            Assert.That(result.Value.SubmittedAt, Is.EqualTo(FixedUtcNow.UtcDateTime));

            Assert.That(stored, Is.Not.Null);
            Assert.That(stored!.Id, Is.EqualTo(result.Value.Id));
            Assert.That(stored.GovernmentId, Is.EqualTo("123456789"));
            Assert.That(stored.DateOfBirth, Is.EqualTo(new DateOnly(1980, 5, 14)));
            Assert.That(stored.Gender, Is.EqualTo(Gender.Female));
            Assert.That(stored.PhoneNumber, Is.EqualTo("+972501234567"));
            Assert.That(stored.ReviewedAt, Is.Null);
            Assert.That(stored.ReviewedByUserId, Is.Null);
        });
    }

    [Test]
    public async Task SubmitRequestAsync_WithWhitespaceOptionalFields_StoresNull()
    {
        var request = new SubmitInstitutionRegistrationRequest(
            "Tel Aviv Academy",
            "HIGH_SCHOOL",
            "   ",
            "UTC",
            "admin@taacademy.edu",
            "Sarah",
            "Cohen",
            "   ",
            null,
            null,
            " ");

        var result = await _service.SubmitRequestAsync(request);
        var stored = await _dbContext.InstitutionRegistrationRequests.SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(stored.Address, Is.Null);
            Assert.That(stored.GovernmentId, Is.Null);
            Assert.That(stored.Gender, Is.Null);
            Assert.That(stored.PhoneNumber, Is.Null);
        });
    }

    [TestCase("Mars/Olympus")]
    [TestCase("Invalid/Timezone")]
    [TestCase("   ")]
    public async Task SubmitRequestAsync_WithUnknownTimeZone_ReturnsValidationAndDoesNotPersist(string timeZoneId)
    {
        var request = new SubmitInstitutionRegistrationRequest(
            "Haifa Science School",
            "HIGH_SCHOOL",
            null,
            timeZoneId,
            "principal@haifascience.edu",
            "David",
            "Levi");

        var result = await _service.SubmitRequestAsync(request);
        var count = await _dbContext.InstitutionRegistrationRequests.CountAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(count, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task SubmitRequestAsync_WithFutureDateOfBirth_ReturnsValidationAndDoesNotPersist()
    {
        var request = new SubmitInstitutionRegistrationRequest(
            "Haifa Science School",
            "HIGH_SCHOOL",
            null,
            "Asia/Jerusalem",
            "principal@haifascience.edu",
            "David",
            "Levi",
            DateOfBirth: DateOnly.FromDateTime(FixedUtcNow.UtcDateTime).AddDays(1));

        var result = await _service.SubmitRequestAsync(request);
        var count = await _dbContext.InstitutionRegistrationRequests.CountAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(count, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task SubmitRequestAsync_WithBlankRequiredField_ReturnsValidationAndDoesNotPersist()
    {
        var request = new SubmitInstitutionRegistrationRequest(
            "   ",
            "HIGH_SCHOOL",
            null,
            "UTC",
            "principal@haifascience.edu",
            "David",
            "Levi");

        var result = await _service.SubmitRequestAsync(request);
        var count = await _dbContext.InstitutionRegistrationRequests.CountAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(count, Is.EqualTo(0));
        });
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
