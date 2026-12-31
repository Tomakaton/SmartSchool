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
public class TeacherJustificationServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private TeacherJustificationService _service = null!;
    private Institution _school = null!;
    private CourseOffering _offering = null!;
    private User _teacher = null!;
    private User _student = null!;
    private EventJustificationRequest _pendingRequest = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"teacher-justification-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _service = new TeacherJustificationService(_dbContext, new FixedTimeProvider(FixedUtcNow));

        _school = new Institution { Name = "School A", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        _teacher = new User { Email = "t@example.com", PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        _student = new User { Email = "s@example.com", PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        _dbContext.Institutions.Add(_school);
        _dbContext.Users.AddRange(_teacher, _student);
        await _dbContext.SaveChangesAsync();

        var year = new AcademicYear { InstitutionId = _school.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var course = new Course { InstitutionId = _school.Id, Name = "Math", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        var building = new Building { InstitutionId = _school.Id, Name = "Main" };
        _dbContext.AcademicYears.Add(year);
        _dbContext.Courses.Add(course);
        _dbContext.Buildings.Add(building);
        await _dbContext.SaveChangesAsync();

        var term = new Term { AcademicYearId = year.Id, Name = "Fall", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        var room = new Room { BuildingId = building.Id, RoomNumber = "101", Capacity = 30 };
        _dbContext.Terms.Add(term);
        _dbContext.Rooms.Add(room);
        await _dbContext.SaveChangesAsync();

        _offering = new CourseOffering { InstitutionId = _school.Id, CourseId = course.Id, TermId = term.Id, Name = "Math A", GradeLevel = 12, Units = 5 };
        _dbContext.CourseOfferings.Add(_offering);
        await _dbContext.SaveChangesAsync();

        var template = new LessonTemplate { CourseOfferingId = _offering.Id, RoomId = room.Id, DayOfWeek = 1, StartTime = new(8, 0), EndTime = new(9, 30), IsActive = true };
        _dbContext.LessonTemplates.Add(template);
        await _dbContext.SaveChangesAsync();

        var lesson = new Lesson { LessonTemplateId = template.Id, Date = new(2026, 10, 22) };
        _dbContext.Lessons.Add(lesson);
        await _dbContext.SaveChangesAsync();

        var lessonEvent = new LessonEvent { LessonId = lesson.Id, UserId = _student.Id, Type = LessonEventType.Absent, IsJustified = false };
        _dbContext.LessonEvents.Add(lessonEvent);
        await _dbContext.SaveChangesAsync();

        _pendingRequest = new EventJustificationRequest
        {
            LessonEventId = lessonEvent.Id,
            UserId = _student.Id,
            Message = "Doctor appointment note",
            SentAt = FixedUtcNow.UtcDateTime.AddHours(-2),
            WasHandled = false
        };
        _dbContext.EventJustificationRequests.Add(_pendingRequest);
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task ListDetailAndReviewJustificationRequest_UpdatesEventAndRejectsRedecision()
    {
        var pendingList = await _service.GetJustificationRequestsAsync(_school.Id, _offering.Id, wasHandled: false, page: 1, limit: 20);
        var detail = await _service.GetJustificationRequestDetailAsync(_school.Id, _offering.Id, _pendingRequest.Id);

        var approve = await _service.ReviewJustificationRequestAsync(
            _school.Id, _offering.Id, _pendingRequest.Id, _teacher.Id, new ReviewJustificationRequest(true));
        var redecide = await _service.ReviewJustificationRequestAsync(
            _school.Id, _offering.Id, _pendingRequest.Id, _teacher.Id, new ReviewJustificationRequest(false));

        var handledList = await _service.GetJustificationRequestsAsync(_school.Id, _offering.Id, wasHandled: true, page: 1, limit: 20);
        var savedRequest = await _dbContext.EventJustificationRequests.Include(r => r.LessonEvent).SingleAsync(r => r.Id == _pendingRequest.Id);

        Assert.Multiple(() =>
        {
            Assert.That(pendingList.Succeeded, Is.True);
            Assert.That(pendingList.Value!.Total, Is.EqualTo(1));
            Assert.That(detail.Succeeded, Is.True);
            Assert.That(detail.Value!.Message, Is.EqualTo("Doctor appointment note"));
            Assert.That(approve.Succeeded, Is.True, approve.Error);
            Assert.That(redecide.Succeeded, Is.False);
            Assert.That(redecide.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(handledList.Value!.Total, Is.EqualTo(1));
            Assert.That(savedRequest.WasHandled, Is.True);
            Assert.That(savedRequest.HandledByUserId, Is.EqualTo(_teacher.Id));
            Assert.That(savedRequest.HandledAt, Is.EqualTo(FixedUtcNow.UtcDateTime));
            Assert.That(savedRequest.LessonEvent.IsJustified, Is.True);
        });
    }
}
