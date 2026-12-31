using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Scheduling;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Scheduling;
using SmartSchool.Domain.Scheduling;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class LessonTemplateServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private FixedTimeProvider _timeProvider = null!;
    private LessonTemplateService _service = null!;
    private Institution _schoolA = null!;
    private CourseOffering _offering1 = null!;
    private CourseOffering _offering2 = null!;
    private Room _room101 = null!;
    private Room _smallRoom = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"lesson-template-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _timeProvider = new FixedTimeProvider(FixedUtcNow);
        _service = new LessonTemplateService(_dbContext, new ScheduleSnapshotLoader(_dbContext), _timeProvider);

        _schoolA = new Institution { Name = "School A", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        _dbContext.Institutions.Add(_schoolA);
        await _dbContext.SaveChangesAsync();

        var year = new AcademicYear { InstitutionId = _schoolA.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var course = new Course { InstitutionId = _schoolA.Id, Name = "Science", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        var building = new Building { InstitutionId = _schoolA.Id, Name = "Main" };
        _dbContext.AcademicYears.Add(year);
        _dbContext.Courses.Add(course);
        _dbContext.Buildings.Add(building);
        await _dbContext.SaveChangesAsync();

        var term = new Term { AcademicYearId = year.Id, Name = "Fall", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        _room101 = new Room { BuildingId = building.Id, RoomNumber = "101", Capacity = 30 };
        _smallRoom = new Room { BuildingId = building.Id, RoomNumber = "Tiny", Capacity = 1 };
        _dbContext.Terms.Add(term);
        _dbContext.Rooms.AddRange(_room101, _smallRoom);
        await _dbContext.SaveChangesAsync();

        _offering1 = new CourseOffering { InstitutionId = _schoolA.Id, CourseId = course.Id, TermId = term.Id, Name = "Physics A", GradeLevel = 12, Units = 5 };
        _offering2 = new CourseOffering { InstitutionId = _schoolA.Id, CourseId = course.Id, TermId = term.Id, Name = "Chemistry A", GradeLevel = 12, Units = 5 };
        _dbContext.CourseOfferings.AddRange(_offering1, _offering2);

        var teacher = new User { Email = "albert@example.com", PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        teacher.UserInfo = new UserInfo { UserId = teacher.Id, User = teacher, FirstName = "Albert", LastName = "Einstein" };
        var student1 = new User { Email = "s1@example.com", PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        var student2 = new User { Email = "s2@example.com", PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        _dbContext.Users.AddRange(teacher, student1, student2);
        await _dbContext.SaveChangesAsync();

        var yesterday = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime).AddDays(-1);
        _dbContext.CourseInstructors.AddRange(
            new CourseInstructor { CourseOfferingId = _offering1.Id, InstructorUserId = teacher.Id, InstructorRole = InstructorRole.Primary },
            new CourseInstructor { CourseOfferingId = _offering2.Id, InstructorUserId = teacher.Id, InstructorRole = InstructorRole.Primary });
        _dbContext.Enrollments.AddRange(
            new Enrollment { CourseOfferingId = _offering1.Id, StudentUserId = student1.Id, Status = EnrollmentStatus.Active, EnrolledFrom = yesterday },
            new Enrollment { CourseOfferingId = _offering1.Id, StudentUserId = student2.Id, Status = EnrollmentStatus.Active, EnrolledFrom = yesterday },
            new Enrollment { CourseOfferingId = _offering2.Id, StudentUserId = student1.Id, Status = EnrollmentStatus.Active, EnrolledFrom = yesterday },
            new Enrollment { CourseOfferingId = _offering2.Id, StudentUserId = student2.Id, Status = EnrollmentStatus.Active, EnrolledFrom = yesterday });
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task CreateUpdateAndDeleteLessonTemplate_EnforcesCapacityAndAllThreeConflictTypes()
    {
        var capacityExceeded = await _service.CreateLessonTemplateAsync(
            _schoolA.Id,
            new CreateLessonTemplateRequest(_offering1.Id, _smallRoom.Id, 1, new(8, 0), new(9, 30)));

        var first = await _service.CreateLessonTemplateAsync(
            _schoolA.Id,
            new CreateLessonTemplateRequest(_offering1.Id, _room101.Id, 1, new(8, 0), new(9, 30)));

        var tripleConflict = await _service.CreateLessonTemplateAsync(
            _schoolA.Id,
            new CreateLessonTemplateRequest(_offering2.Id, _room101.Id, 1, new(8, 30), new(10, 0)));

        var selfUpdate = await _service.UpdateLessonTemplateAsync(
            _schoolA.Id,
            first.Value!.Id,
            new UpdateLessonTemplateRequest(_offering1.Id, _room101.Id, 1, new(8, 15), new(9, 45)));

        var deleted = await _service.DeleteLessonTemplateAsync(_schoolA.Id, first.Value.Id);

        var afterDeleteNowAllowed = await _service.CreateLessonTemplateAsync(
            _schoolA.Id,
            new CreateLessonTemplateRequest(_offering2.Id, _room101.Id, 1, new(8, 30), new(10, 0)));

        var activeTemplates = await _service.GetLessonTemplatesAsync(_schoolA.Id);

        Assert.Multiple(() =>
        {
            Assert.That(capacityExceeded.Succeeded, Is.False);
            Assert.That(capacityExceeded.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(first.Succeeded, Is.True, first.Error);
            Assert.That(tripleConflict.Succeeded, Is.False);
            Assert.That(tripleConflict.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(tripleConflict.Conflicts, Has.Count.EqualTo(3));
            Assert.That(tripleConflict.Conflicts!.Select(c => c.Type), Is.EquivalentTo(new[]
            {
                ScheduleConflictType.RoomDoubleBooking,
                ScheduleConflictType.InstructorDoubleBooking,
                ScheduleConflictType.StudentDoubleBooking
            }));
            Assert.That(selfUpdate.Succeeded, Is.True, selfUpdate.Error);
            Assert.That(deleted.Succeeded, Is.True, deleted.Error);
            Assert.That(afterDeleteNowAllowed.Succeeded, Is.True, afterDeleteNowAllowed.Error);
            Assert.That(activeTemplates, Has.Count.EqualTo(1));
        });
    }
}
