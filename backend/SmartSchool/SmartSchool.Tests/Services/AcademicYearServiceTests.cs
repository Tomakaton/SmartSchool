using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.AcademicCalendar;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.AcademicCalendar;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class AcademicYearServiceTests
{
    private ApplicationDbContext _dbContext = null!;
    private AcademicCalendarService _service = null!;
    private Institution _schoolA = null!;
    private Institution _schoolB = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"academic-year-tests-{Guid.NewGuid()}")
                .Options);
        _service = new AcademicCalendarService(_dbContext);

        _schoolA = CreateInstitution("School A");
        _schoolB = CreateInstitution("School B");
        _dbContext.Institutions.AddRange(_schoolA, _schoolB);
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task GetAcademicYearsAsync_ReturnsOnlyTenantYearsOrderedNewestFirst()
    {
        _dbContext.AcademicYears.AddRange(
            new AcademicYear { InstitutionId = _schoolA.Id, Name = "2025-2026", StartDate = new(2025, 9, 1), EndDate = new(2026, 6, 30) },
            new AcademicYear { InstitutionId = _schoolA.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true },
            new AcademicYear { InstitutionId = _schoolB.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true });
        await _dbContext.SaveChangesAsync();

        var years = await _service.GetAcademicYearsAsync(_schoolA.Id);

        Assert.Multiple(() =>
        {
            Assert.That(years, Has.Count.EqualTo(2));
            Assert.That(years.Select(y => y.Name), Is.EqualTo(new[] { "2026-2027", "2025-2026" }));
            Assert.That(years[0].IsCurrent, Is.True);
        });
    }

    [Test]
    public async Task CreateAcademicYearAsync_WithValidInput_PersistsAndAllowsSameNameInDifferentInstitution()
    {
        var request = new CreateAcademicYearRequest(
            "  2026-2027  ",
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 6, 30),
            IsCurrent: true);

        var first = await _service.CreateAcademicYearAsync(_schoolA.Id, request);
        var secondSchool = await _service.CreateAcademicYearAsync(_schoolB.Id, request);

        Assert.Multiple(() =>
        {
            Assert.That(first.Succeeded, Is.True, first.Error);
            Assert.That(first.Value!.Name, Is.EqualTo("2026-2027"));
            Assert.That(first.Value.IsCurrent, Is.True);
            Assert.That(secondSchool.Succeeded, Is.True, secondSchool.Error);
        });
    }

    [Test]
    public async Task CreateAcademicYearAsync_WithDuplicateNameInSameInstitution_ReturnsConflict()
    {
        await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 6, 30), false));

        var duplicate = await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 6, 30), false));

        Assert.Multiple(() =>
        {
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(duplicate.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
        });
    }

    [Test]
    public async Task CreateAcademicYearAsync_WhenEndDateNotAfterStartDate_ReturnsValidation()
    {
        var sameDay = await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("Bad Year", new(2026, 9, 1), new(2026, 9, 1), false));
        var reversed = await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("Reversed Year", new(2026, 9, 2), new(2026, 9, 1), false));

        Assert.Multiple(() =>
        {
            Assert.That(sameDay.Succeeded, Is.False);
            Assert.That(sameDay.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(reversed.Succeeded, Is.False);
            Assert.That(reversed.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task CreateAcademicYearAsync_WhenAnotherYearIsAlreadyCurrent_ReturnsValidation()
    {
        await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 6, 30), IsCurrent: true));

        var secondCurrent = await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("2027-2028", new(2027, 9, 1), new(2028, 6, 30), IsCurrent: true));

        Assert.Multiple(() =>
        {
            Assert.That(secondCurrent.Succeeded, Is.False);
            Assert.That(secondCurrent.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task UpdateAcademicYearAsync_WhenMissingOrInDifferentInstitution_ReturnsNotFound()
    {
        var otherYear = (await _service.CreateAcademicYearAsync(
            _schoolB.Id,
            new CreateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 6, 30), false))).Value!;

        var missing = await _service.UpdateAcademicYearAsync(
            _schoolA.Id,
            99999,
            new UpdateAcademicYearRequest("Updated", new(2026, 9, 1), new(2027, 6, 30), false));
        var crossTenant = await _service.UpdateAcademicYearAsync(
            _schoolA.Id,
            otherYear.Id,
            new UpdateAcademicYearRequest("Updated", new(2026, 9, 1), new(2027, 6, 30), false));

        Assert.Multiple(() =>
        {
            Assert.That(missing.Succeeded, Is.False);
            Assert.That(missing.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(crossTenant.Succeeded, Is.False);
            Assert.That(crossTenant.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task UpdateAcademicYearAsync_WhenShrinkingRangeStrandsChildTerm_ReturnsValidation()
    {
        var created = (await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 6, 30), true))).Value!;

        _dbContext.Terms.Add(new Term
        {
            AcademicYearId = created.Id,
            Name = "Fall Semester",
            StartDate = new(2026, 9, 1),
            EndDate = new(2027, 1, 15),
            IsActive = true
        });
        await _dbContext.SaveChangesAsync();

        var shrinkStart = await _service.UpdateAcademicYearAsync(
            _schoolA.Id,
            created.Id,
            new UpdateAcademicYearRequest("2026-2027", new(2026, 9, 2), new(2027, 6, 30), true));
        var shrinkEnd = await _service.UpdateAcademicYearAsync(
            _schoolA.Id,
            created.Id,
            new UpdateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 1, 10), true));
        var validUpdate = await _service.UpdateAcademicYearAsync(
            _schoolA.Id,
            created.Id,
            new UpdateAcademicYearRequest("2026-2027 (Updated)", new(2026, 9, 1), new(2027, 1, 15), true));

        Assert.Multiple(() =>
        {
            Assert.That(shrinkStart.Succeeded, Is.False);
            Assert.That(shrinkStart.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(shrinkEnd.Succeeded, Is.False);
            Assert.That(shrinkEnd.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(validUpdate.Succeeded, Is.True, validUpdate.Error);
        });
    }

    [Test]
    public async Task UpdateAcademicYearAsync_WhenSettingCurrentWhileSiblingIsCurrent_ReturnsValidation()
    {
        await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 6, 30), IsCurrent: true));
        var second = (await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("2027-2028", new(2027, 9, 1), new(2028, 6, 30), IsCurrent: false))).Value!;

        var result = await _service.UpdateAcademicYearAsync(
            _schoolA.Id,
            second.Id,
            new UpdateAcademicYearRequest("2027-2028", new(2027, 9, 1), new(2028, 6, 30), IsCurrent: true));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task UpdateAcademicYearAsync_WhenIsCurrentOmitted_PreservesExistingFlag()
    {
        var created = (await _service.CreateAcademicYearAsync(
            _schoolA.Id,
            new CreateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 6, 30), IsCurrent: true))).Value!;

        var result = await _service.UpdateAcademicYearAsync(
            _schoolA.Id,
            created.Id,
            new UpdateAcademicYearRequest("2026-2027 Renamed", new(2026, 9, 1), new(2027, 6, 30)));

        var updated = await _dbContext.AcademicYears.SingleAsync(year => year.Id == created.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(updated.Name, Is.EqualTo("2026-2027 Renamed"));
            Assert.That(updated.IsCurrent, Is.True);
        });
    }

    private static Institution CreateInstitution(string name) => new()
    {
        Name = name,
        Type = "HIGH_SCHOOL",
        TimeZoneId = "Asia/Jerusalem",
        Status = InstitutionStatus.Active,
        DateCreated = DateTime.UtcNow
    };
}
