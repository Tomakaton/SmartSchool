using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Teacher;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class TeacherAttendanceServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private TeacherAttendanceService _service = null!;
    private Institution _school = null!;
    private CourseOffering _offering = null!;
    private User _enrolledStudent = null!;
    private User _unenrolledStudent = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"teacher-attendance-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _service = new TeacherAttendanceService(_dbContext, new FixedTimeProvider(FixedUtcNow));

        _school = new Institution { Name = "School A", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        _enrolledStudent = CreateUser("enrolled@example.com", "John", "Doe");
        _unenrolledStudent = CreateUser("other@example.com", "Other", "Student");
        _dbContext.Institutions.Add(_school);
        _dbContext.Users.AddRange(_enrolledStudent, _unenrolledStudent);
        await _dbContext.SaveChangesAsync();

        var year = new AcademicYear { InstitutionId = _school.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var course = new Course { InstitutionId = _school.Id, Name = "Math", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        var building = new Building { InstitutionId = _school.Id, Name = "Main" };
        _dbContext.AcademicYears.Add(year);
        _dbContext.Courses.Add(course);
        _dbContext.Buildings.Add(building);
        await _dbContext.SaveChangesAsync();

        var term = new Term { AcademicYearId = year.Id, Name = "Fall", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        var room = new Room { BuildingId = building.Id, RoomNumber = "303", Capacity = 30 };
        _dbContext.Terms.Add(term);
        _dbContext.Rooms.Add(room);
        await _dbContext.SaveChangesAsync();

        _offering = new CourseOffering { InstitutionId = _school.Id, CourseId = course.Id, TermId = term.Id, Name = "Math A", GradeLevel = 12, Units = 5 };
        _dbContext.CourseOfferings.Add(_offering);
        await _dbContext.SaveChangesAsync();

        _dbContext.LessonTemplates.Add(new LessonTemplate
        {
            CourseOfferingId = _offering.Id,
            RoomId = room.Id,
            DayOfWeek = 1,
            StartTime = new(12, 0),
            EndTime = new(14, 0),
            IsActive = true
        });
        _dbContext.Enrollments.Add(new Enrollment
        {
            CourseOfferingId = _offering.Id,
            StudentUserId = _enrolledStudent.Id,
            Status = EnrollmentStatus.Active,
            EnrolledFrom = new(2026, 9, 1)
        });
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task EnsureLessonAsync_IsIdempotentAndRejectsUnmatchedSlotWithConflict()
    {
        var first = await _service.EnsureLessonAsync(
            _school.Id, _offering.Id, new EnsureLessonRequest(1, new(12, 0), new(14, 0), new(2026, 10, 22)));
        var second = await _service.EnsureLessonAsync(
            _school.Id, _offering.Id, new EnsureLessonRequest(1, new(12, 0), new(14, 0), new(2026, 10, 22)));
        var unmatched = await _service.EnsureLessonAsync(
            _school.Id, _offering.Id, new EnsureLessonRequest(2, new(12, 0), new(14, 0), new(2026, 10, 22)));

        Assert.Multiple(() =>
        {
            Assert.That(first.Succeeded, Is.True, first.Error);
            Assert.That(second.Succeeded, Is.True, second.Error);
            Assert.That(second.Value!.Id, Is.EqualTo(first.Value!.Id));
            Assert.That(unmatched.Succeeded, Is.False);
            Assert.That(unmatched.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
        });
    }

    [Test]
    public async Task UpsertAndDeleteLessonEvents_EnforcesEnrollmentUpsertsIdempotentlyAndDeletesCleanly()
    {
        var lesson = (await _service.EnsureLessonAsync(
            _school.Id, _offering.Id, new EnsureLessonRequest(1, new(12, 0), new(14, 0), new(2026, 10, 22)))).Value!;

        var unenrolledAttempt = await _service.UpsertLessonEventsAsync(
            _school.Id,
            _offering.Id,
            lesson.Id,
            new UpsertLessonEventsRequest([new UpsertLessonEventItemRequest(_unenrolledStudent.Id, LessonEventType.Absent)]));

        var markAbsent = await _service.UpsertLessonEventsAsync(
            _school.Id,
            _offering.Id,
            lesson.Id,
            new UpsertLessonEventsRequest([new UpsertLessonEventItemRequest(_enrolledStudent.Id, LessonEventType.Absent)]));

        var updateToLate = await _service.UpsertLessonEventsAsync(
            _school.Id,
            _offering.Id,
            lesson.Id,
            new UpsertLessonEventsRequest([new UpsertLessonEventItemRequest(_enrolledStudent.Id, LessonEventType.Late)]));

        var eventsAfterUpsert = (await _service.GetLessonEventsAsync(_school.Id, _offering.Id, lesson.Id)).Value!;
        var deleted = await _service.DeleteLessonEventAsync(_school.Id, _offering.Id, lesson.Id, eventsAfterUpsert[0].Id);
        var eventsAfterDelete = (await _service.GetLessonEventsAsync(_school.Id, _offering.Id, lesson.Id)).Value!;

        Assert.Multiple(() =>
        {
            Assert.That(unenrolledAttempt.Succeeded, Is.False);
            Assert.That(unenrolledAttempt.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(markAbsent.Succeeded, Is.True, markAbsent.Error);
            Assert.That(updateToLate.Succeeded, Is.True, updateToLate.Error);
            Assert.That(eventsAfterUpsert, Has.Count.EqualTo(1));
            Assert.That(eventsAfterUpsert[0].Type, Is.EqualTo(LessonEventType.Late));
            Assert.That(deleted.Succeeded, Is.True, deleted.Error);
            Assert.That(eventsAfterDelete, Is.Empty);
        });
    }

    private static User CreateUser(string email, string firstName, string lastName)
    {
        var user = new User { Email = email, PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        user.UserInfo = new UserInfo { UserId = user.Id, User = user, FirstName = firstName, LastName = lastName };
        return user;
    }
}
