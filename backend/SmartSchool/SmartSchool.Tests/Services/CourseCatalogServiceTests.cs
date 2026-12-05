using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Courses;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Courses;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class CourseCatalogServiceTests
{
    private ApplicationDbContext _dbContext = null!;
    private CourseCatalogService _service = null!;
    private Institution _schoolA = null!;
    private Institution _schoolB = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"course-catalog-tests-{Guid.NewGuid()}")
                .Options);
        _service = new CourseCatalogService(_dbContext);

        _schoolA = CreateInstitution("School A");
        _schoolB = CreateInstitution("School B");
        _dbContext.AddRange(_schoolA, _schoolB);
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task GetCoursesAsync_ReturnsOnlyTenantCoursesOrderedByGradeLevelAndName()
    {
        await _service.CreateCourseAsync(_schoolA.Id, new CreateCourseRequest("Physics 101", 13, 4));
        await _service.CreateCourseAsync(_schoolA.Id, new CreateCourseRequest("Biology", 10, 3));
        await _service.CreateCourseAsync(_schoolA.Id, new CreateCourseRequest("Algebra", 10, 5));
        await _service.CreateCourseAsync(_schoolB.Id, new CreateCourseRequest("Other School Course", 10, 4));

        var courses = await _service.GetCoursesAsync(_schoolA.Id);

        Assert.Multiple(() =>
        {
            Assert.That(courses.Select(c => c.Name), Is.EqualTo(new[] { "Algebra", "Biology", "Physics 101" }));
            Assert.That(courses[2].GradeLevel, Is.EqualTo(Course.NonGradeSpecificLevel));
        });
    }

    [Test]
    public async Task CreateCourseAsync_AllowsSameNameAtDifferentGradeLevel_RejectsExactDuplicate()
    {
        var grade10 = await _service.CreateCourseAsync(_schoolA.Id, new CreateCourseRequest("Mathematics", 10, 4));
        var grade11 = await _service.CreateCourseAsync(_schoolA.Id, new CreateCourseRequest("Mathematics", 11, 5));
        var duplicate = await _service.CreateCourseAsync(_schoolA.Id, new CreateCourseRequest("Mathematics", 10, 5));

        Assert.Multiple(() =>
        {
            Assert.That(grade10.Succeeded, Is.True, grade10.Error);
            Assert.That(grade11.Succeeded, Is.True, grade11.Error);
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(duplicate.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
        });
    }

    [TestCase(0, 4)]
    [TestCase(14, 4)]
    [TestCase(10, 0)]
    public async Task CreateCourseAsync_WithOutOfRangeGradeLevelOrUnits_ReturnsValidation(int gradeLevel, int defaultUnits)
    {
        var result = await _service.CreateCourseAsync(
            _schoolA.Id,
            new CreateCourseRequest("Invalid Course", gradeLevel, defaultUnits));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task UpdateCourseAsync_UpdatesMetadataAndRejectsCrossTenantOrDuplicate()
    {
        var physics = (await _service.CreateCourseAsync(_schoolA.Id, new CreateCourseRequest("Physics 101", 13, 4))).Value!;
        await _service.CreateCourseAsync(_schoolA.Id, new CreateCourseRequest("Chemistry", 13, 4));
        var schoolBCourse = (await _service.CreateCourseAsync(_schoolB.Id, new CreateCourseRequest("History", 11, 3))).Value!;

        var crossTenant = await _service.UpdateCourseAsync(
            _schoolA.Id,
            schoolBCourse.Id,
            new UpdateCourseRequest("Hacked", 5));
        var duplicate = await _service.UpdateCourseAsync(
            _schoolA.Id,
            physics.Id,
            new UpdateCourseRequest("Chemistry", 5));
        var validUpdate = await _service.UpdateCourseAsync(
            _schoolA.Id,
            physics.Id,
            new UpdateCourseRequest("Physics 101: Advanced", 5, IsActive: false));

        var stored = await _dbContext.Courses.AsNoTracking().SingleAsync(c => c.Id == physics.Id);

        Assert.Multiple(() =>
        {
            Assert.That(crossTenant.Succeeded, Is.False);
            Assert.That(crossTenant.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(duplicate.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(validUpdate.Succeeded, Is.True, validUpdate.Error);
            Assert.That(stored.Name, Is.EqualTo("Physics 101: Advanced"));
            Assert.That(stored.DefaultUnits, Is.EqualTo(5));
            Assert.That(stored.IsActive, Is.False);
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
