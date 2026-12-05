using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.AcademicCalendar;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.AcademicCalendar;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class TermServiceTests
{
    private ApplicationDbContext _dbContext = null!;
    private AcademicCalendarService _service = null!;
    private Institution _schoolA = null!;
    private Institution _schoolB = null!;
    private AcademicYear _yearA = null!;
    private AcademicYear _yearB = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"term-tests-{Guid.NewGuid()}")
                .Options);
        _service = new AcademicCalendarService(_dbContext);

        _schoolA = CreateInstitution("School A");
        _schoolB = CreateInstitution("School B");
        _yearA = new AcademicYear
        {
            InstitutionId = _schoolA.Id,
            Name = "2026-2027",
            StartDate = new(2026, 9, 1),
            EndDate = new(2027, 6, 30),
            IsCurrent = true
        };
        _yearB = new AcademicYear
        {
            InstitutionId = _schoolB.Id,
            Name = "2026-2027",
            StartDate = new(2026, 9, 1),
            EndDate = new(2027, 6, 30),
            IsCurrent = true
        };
        _dbContext.AddRange(_schoolA, _schoolB, _yearA, _yearB);
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task GetTermsAsync_WhenAcademicYearMissingOrCrossTenant_ReturnsNotFound()
    {
        var missing = await _service.GetTermsAsync(_schoolA.Id, 99999);
        var crossTenant = await _service.GetTermsAsync(_schoolA.Id, _yearB.Id);

        Assert.Multiple(() =>
        {
            Assert.That(missing.Succeeded, Is.False);
            Assert.That(missing.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(crossTenant.Succeeded, Is.False);
            Assert.That(crossTenant.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task GetTermsAsync_ReturnsTermsOrderedChronologically()
    {
        _dbContext.Terms.AddRange(
            new Term { AcademicYearId = _yearA.Id, Name = "Spring 2027", StartDate = new(2027, 1, 20), EndDate = new(2027, 6, 30) },
            new Term { AcademicYearId = _yearA.Id, Name = "Fall 2026", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 15), IsActive = true },
            new Term { AcademicYearId = _yearB.Id, Name = "Other School Fall", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 15), IsActive = true });
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetTermsAsync(_schoolA.Id, _yearA.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.Select(t => t.Name), Is.EqualTo(new[] { "Fall 2026", "Spring 2027" }));
            Assert.That(result.Value![0].IsActive, Is.True);
        });
    }

    [Test]
    public async Task CreateTermAsync_WithValidInput_PersistsAndReturnsTerm()
    {
        var result = await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("  Fall Semester 2026  ", new(2026, 9, 1), new(2027, 1, 15), IsActive: true));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.AcademicYearId, Is.EqualTo(_yearA.Id));
            Assert.That(result.Value.Name, Is.EqualTo("Fall Semester 2026"));
            Assert.That(result.Value.IsActive, Is.True);
        });
    }

    [Test]
    public async Task CreateTermAsync_WhenOutsideParentYearRange_ReturnsValidation()
    {
        var startsBefore = await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("Too Early", new(2026, 8, 31), new(2026, 12, 31), false));
        var endsAfter = await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("Too Late", new(2027, 1, 20), new(2027, 7, 1), false));

        Assert.Multiple(() =>
        {
            Assert.That(startsBefore.Succeeded, Is.False);
            Assert.That(startsBefore.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(endsAfter.Succeeded, Is.False);
            Assert.That(endsAfter.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task CreateTermAsync_WithDuplicateNameOrSecondActiveTerm_ReturnsConflictAndValidation()
    {
        await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("Fall 2026", new(2026, 9, 1), new(2027, 1, 15), IsActive: true));

        var duplicate = await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("Fall 2026", new(2027, 1, 20), new(2027, 6, 30), IsActive: false));
        var secondActive = await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("Spring 2027", new(2027, 1, 20), new(2027, 6, 30), IsActive: true));

        Assert.Multiple(() =>
        {
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(duplicate.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(secondActive.Succeeded, Is.False);
            Assert.That(secondActive.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task UpdateTermAsync_WhenMissingOrCrossTenantOrWrongYear_ReturnsNotFound()
    {
        var termInSchoolB = (await _service.CreateTermAsync(
            _schoolB.Id,
            _yearB.Id,
            new CreateTermRequest("Fall 2026", new(2026, 9, 1), new(2027, 1, 15), false))).Value!;

        var missing = await _service.UpdateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            99999,
            new UpdateTermRequest("Updated", new(2026, 9, 1), new(2027, 1, 15), false));
        var crossTenant = await _service.UpdateTermAsync(
            _schoolA.Id,
            _yearB.Id,
            termInSchoolB.Id,
            new UpdateTermRequest("Updated", new(2026, 9, 1), new(2027, 1, 15), false));

        Assert.Multiple(() =>
        {
            Assert.That(missing.Succeeded, Is.False);
            Assert.That(missing.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(crossTenant.Succeeded, Is.False);
            Assert.That(crossTenant.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task UpdateTermAsync_ValidatesParentRangeDuplicateNameAndActiveSibling()
    {
        var fall = (await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("Fall 2026", new(2026, 9, 1), new(2027, 1, 15), IsActive: true))).Value!;
        var spring = (await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("Spring 2027", new(2027, 1, 20), new(2027, 6, 30), IsActive: false))).Value!;

        var outsideRange = await _service.UpdateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            spring.Id,
            new UpdateTermRequest("Spring 2027", new(2027, 1, 20), new(2027, 7, 10), false));
        var duplicateName = await _service.UpdateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            spring.Id,
            new UpdateTermRequest("Fall 2026", new(2027, 1, 20), new(2027, 6, 30), false));
        var activateSecond = await _service.UpdateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            spring.Id,
            new UpdateTermRequest("Spring 2027", new(2027, 1, 20), new(2027, 6, 30), IsActive: true));

        var deactivateFall = await _service.UpdateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            fall.Id,
            new UpdateTermRequest("Fall 2026 (Closed)", new(2026, 9, 1), new(2027, 1, 15), IsActive: false));
        var activateSpringNow = await _service.UpdateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            spring.Id,
            new UpdateTermRequest("Spring 2027", new(2027, 1, 20), new(2027, 6, 30), IsActive: true));

        Assert.Multiple(() =>
        {
            Assert.That(outsideRange.Succeeded, Is.False);
            Assert.That(outsideRange.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(duplicateName.Succeeded, Is.False);
            Assert.That(duplicateName.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(activateSecond.Succeeded, Is.False);
            Assert.That(activateSecond.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(deactivateFall.Succeeded, Is.True, deactivateFall.Error);
            Assert.That(activateSpringNow.Succeeded, Is.True, activateSpringNow.Error);
        });
    }

    [Test]
    public async Task CreateTermAsync_WhenNameIsWhitespace_ReturnsTermSpecificMessage()
    {
        var result = await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("   ", new(2026, 9, 1), new(2027, 1, 15)));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(result.Error, Is.EqualTo("Term name is required."));
        });
    }

    [Test]
    public async Task UpdateTermAsync_WhenIsActiveOmitted_PreservesExistingFlag()
    {
        var created = (await _service.CreateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            new CreateTermRequest("Fall 2026", new(2026, 9, 1), new(2027, 1, 15), IsActive: true))).Value!;

        var result = await _service.UpdateTermAsync(
            _schoolA.Id,
            _yearA.Id,
            created.Id,
            new UpdateTermRequest("Fall 2026 Renamed", new(2026, 9, 1), new(2027, 1, 15)));

        var updated = await _dbContext.Terms.SingleAsync(term => term.Id == created.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(updated.Name, Is.EqualTo("Fall 2026 Renamed"));
            Assert.That(updated.IsActive, Is.True);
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
