using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Student;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Student;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class StudentPortalServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private StudentPortalService _service = null!;
    private Institution _school = null!;
    private AcademicYear _currentYear = null!;
    private Term _currentTerm = null!;
    private Term _oldTerm = null!;
    private User _student = null!;
    private User _otherStudent = null!;
    private User _linkedParent = null!;
    private User _unlinkedParent = null!;
    private User _teacher = null!;
    private Course _mathCourse = null!;
    private Room _room303 = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"student-portal-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _service = new StudentPortalService(_dbContext, new FixedTimeProvider(FixedUtcNow));

        var studentRole = new Role { Name = RoleNames.Student, IsActive = true };
        var parentRole = new Role { Name = RoleNames.Parent, IsActive = true };
        var teacherRole = new Role { Name = RoleNames.Teacher, IsActive = true };

        _school = new Institution { Name = "Central High", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        _student = CreateUser("student@example.com", "John", "Doe");
        _otherStudent = CreateUser("other@example.com", "Other", "Student");
        _linkedParent = CreateUser("parent@example.com", "FatherFirst", "FatherLast", "33333333", "+972539444334");
        _unlinkedParent = CreateUser("stranger@example.com", "Stranger", "Parent");
        _teacher = CreateUser("albert@example.com", "Albert", "Einstein");

        _dbContext.Roles.AddRange(studentRole, parentRole, teacherRole);
        _dbContext.Institutions.Add(_school);
        _dbContext.Users.AddRange(_student, _otherStudent, _linkedParent, _unlinkedParent, _teacher);
        await _dbContext.SaveChangesAsync();

        var oldYear = new AcademicYear { InstitutionId = _school.Id, Name = "2025-2026", StartDate = new(2025, 9, 1), EndDate = new(2026, 6, 30), IsCurrent = false };
        _currentYear = new AcademicYear { InstitutionId = _school.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        _mathCourse = new Course { InstitutionId = _school.Id, Name = "Mathematics", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        var building = new Building { InstitutionId = _school.Id, Name = "Main" };
        _dbContext.AcademicYears.AddRange(oldYear, _currentYear);
        _dbContext.Courses.Add(_mathCourse);
        _dbContext.Buildings.Add(building);
        await _dbContext.SaveChangesAsync();

        _oldTerm = new Term { AcademicYearId = oldYear.Id, Name = "Old Term", StartDate = new(2025, 9, 1), EndDate = new(2026, 1, 31), IsActive = true };
        _currentTerm = new Term { AcademicYearId = _currentYear.Id, Name = "Fall 2026", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        _room303 = new Room { BuildingId = building.Id, RoomNumber = "303", Capacity = 30 };
        _dbContext.Terms.AddRange(_oldTerm, _currentTerm);
        _dbContext.Rooms.Add(_room303);
        await _dbContext.SaveChangesAsync();

        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = _student.Id, RoleId = studentRole.Id, InstitutionId = _school.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _otherStudent.Id, RoleId = studentRole.Id, InstitutionId = _school.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _linkedParent.Id, RoleId = parentRole.Id, InstitutionId = _school.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _unlinkedParent.Id, RoleId = parentRole.Id, InstitutionId = _school.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _teacher.Id, RoleId = teacherRole.Id, InstitutionId = _school.Id, ValidFrom = today.AddDays(-10) });

        _dbContext.ParentChildRelations.Add(new ParentChildRelation
        {
            ParentUserId = _linkedParent.Id,
            ChildUserId = _student.Id,
            RelationType = ParentRelationshipType.Father,
            ValidFrom = today.AddDays(-10)
        });
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task GetParentsInfoAsync_ReturnsLinkedParentsForSelfAnd404ForOthers()
    {
        var selfResult = await _service.GetParentsInfoAsync(_school.Id, _student.Id, _student.Id);
        var otherStudentResult = await _service.GetParentsInfoAsync(_school.Id, _otherStudent.Id, _student.Id);
        var parentResult = await _service.GetParentsInfoAsync(_school.Id, _linkedParent.Id, _student.Id);

        Assert.Multiple(() =>
        {
            Assert.That(selfResult.Succeeded, Is.True, selfResult.Error);
            Assert.That(selfResult.Value, Has.Count.EqualTo(1));
            Assert.That(selfResult.Value![0].Id, Is.EqualTo(_linkedParent.Id));
            Assert.That(selfResult.Value[0].GovernmentId, Is.EqualTo("33333333"));
            Assert.That(selfResult.Value[0].PhoneNumber, Is.EqualTo("+972539444334"));
            Assert.That(otherStudentResult.Succeeded, Is.False);
            Assert.That(otherStudentResult.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(parentResult.Succeeded, Is.False);
            Assert.That(parentResult.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task LessonEventsAndJustification_FiltersCurrentSemesterAllowsLinkedParentAndBlocksDuplicatePending()
    {
        var currentOffering = new CourseOffering { InstitutionId = _school.Id, CourseId = _mathCourse.Id, TermId = _currentTerm.Id, Name = "Math 101", GradeLevel = 12, Units = 5 };
        var oldOffering = new CourseOffering { InstitutionId = _school.Id, CourseId = _mathCourse.Id, TermId = _oldTerm.Id, Name = "Math Old", GradeLevel = 11, Units = 5 };
        _dbContext.CourseOfferings.AddRange(currentOffering, oldOffering);
        await _dbContext.SaveChangesAsync();

        _dbContext.CourseInstructors.Add(new CourseInstructor { CourseOfferingId = currentOffering.Id, InstructorUserId = _teacher.Id, InstructorRole = InstructorRole.Primary });
        var currentTemplate = new LessonTemplate { CourseOfferingId = currentOffering.Id, RoomId = _room303.Id, DayOfWeek = 1, StartTime = new(12, 0), EndTime = new(14, 0), IsActive = true };
        var oldTemplate = new LessonTemplate { CourseOfferingId = oldOffering.Id, RoomId = _room303.Id, DayOfWeek = 1, StartTime = new(12, 0), EndTime = new(14, 0), IsActive = true };
        _dbContext.LessonTemplates.AddRange(currentTemplate, oldTemplate);
        await _dbContext.SaveChangesAsync();

        var currentLesson = new Lesson { LessonTemplateId = currentTemplate.Id, Date = new(2026, 10, 22) };
        var oldLesson = new Lesson { LessonTemplateId = oldTemplate.Id, Date = new(2025, 10, 22) };
        _dbContext.Lessons.AddRange(currentLesson, oldLesson);
        await _dbContext.SaveChangesAsync();

        var currentEvent = new LessonEvent { LessonId = currentLesson.Id, UserId = _student.Id, Type = LessonEventType.Late, IsJustified = false };
        var oldEvent = new LessonEvent { LessonId = oldLesson.Id, UserId = _student.Id, Type = LessonEventType.Absent, IsJustified = false };
        _dbContext.LessonEvents.AddRange(currentEvent, oldEvent);
        await _dbContext.SaveChangesAsync();

        var studentEvents = await _service.GetLessonEventsAsync(_school.Id, _student.Id, _student.Id, 1, 20);
        var linkedParentEvents = await _service.GetLessonEventsAsync(_school.Id, _linkedParent.Id, _student.Id, 1, 20);
        var unlinkedParentEvents = await _service.GetLessonEventsAsync(_school.Id, _unlinkedParent.Id, _student.Id, 1, 20);

        var parentJustifyDenied = await _service.SubmitJustificationAsync(
            _school.Id, _linkedParent.Id, _student.Id, currentEvent.Id, new SubmitJustificationRequest("Parent trying"));
        var firstJustify = await _service.SubmitJustificationAsync(
            _school.Id, _student.Id, _student.Id, currentEvent.Id, new SubmitJustificationRequest("Medical appointment reason"));
        var duplicatePending = await _service.SubmitJustificationAsync(
            _school.Id, _student.Id, _student.Id, currentEvent.Id, new SubmitJustificationRequest("Second attempt"));

        // Reject first request -> student may submit a new one.
        var req = await _dbContext.EventJustificationRequests.SingleAsync(r => r.Id == firstJustify.Value!.Id);
        req.WasHandled = true;
        await _dbContext.SaveChangesAsync();

        var afterRejection = await _service.SubmitJustificationAsync(
            _school.Id, _student.Id, _student.Id, currentEvent.Id, new SubmitJustificationRequest("Updated doctor note"));

        Assert.Multiple(() =>
        {
            Assert.That(studentEvents.Succeeded, Is.True, studentEvents.Error);
            Assert.That(studentEvents.Value!.Total, Is.EqualTo(1));
            Assert.That(studentEvents.Value.Items[0].Id, Is.EqualTo(currentEvent.Id));
            Assert.That(studentEvents.Value.Items[0].Lesson.InstructorName, Is.EqualTo("Albert Einstein"));
            Assert.That(linkedParentEvents.Succeeded, Is.True);
            Assert.That(linkedParentEvents.Value!.Total, Is.EqualTo(1));
            Assert.That(unlinkedParentEvents.Succeeded, Is.False);
            Assert.That(unlinkedParentEvents.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(parentJustifyDenied.Succeeded, Is.False);
            Assert.That(parentJustifyDenied.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(firstJustify.Succeeded, Is.True, firstJustify.Error);
            Assert.That(firstJustify.Value!.WasHandled, Is.False);
            Assert.That(duplicatePending.Succeeded, Is.False);
            Assert.That(duplicatePending.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(afterRejection.Succeeded, Is.True, afterRejection.Error);
        });
    }

    [Test]
    public async Task GradesAndFinalOutcomes_ReturnPublishedOnlyGradesAndAllOutcomeVersions()
    {
        var offering = new CourseOffering { InstitutionId = _school.Id, CourseId = _mathCourse.Id, TermId = _currentTerm.Id, Name = "Math A", GradeLevel = 12, Units = 5 };
        _dbContext.CourseOfferings.Add(offering);
        await _dbContext.SaveChangesAsync();

        _dbContext.CourseInstructors.Add(new CourseInstructor { CourseOfferingId = offering.Id, InstructorUserId = _teacher.Id, InstructorRole = InstructorRole.Primary });
        var published = new Assessment { CourseOfferingId = offering.Id, Name = "Midterm Exam", Type = AssessmentType.Test, Weight = 40, MaxScore = 100, IsPublished = true, PublishedAt = FixedUtcNow.UtcDateTime };
        var unpublished = new Assessment { CourseOfferingId = offering.Id, Name = "Draft Final", Type = AssessmentType.Exam, Weight = 60, MaxScore = 100, IsPublished = false };
        _dbContext.Assessments.AddRange(published, unpublished);
        await _dbContext.SaveChangesAsync();

        _dbContext.AssessmentResults.AddRange(
            new AssessmentResult { AssessmentId = published.Id, StudentUserId = _student.Id, RawScore = 98, RecordedAt = FixedUtcNow.UtcDateTime, RecordedByUserId = _teacher.Id },
            new AssessmentResult { AssessmentId = unpublished.Id, StudentUserId = _student.Id, RawScore = 50, RecordedAt = FixedUtcNow.UtcDateTime, RecordedByUserId = _teacher.Id });
        _dbContext.FinalOutcomes.AddRange(
            new FinalOutcome { CourseOfferingId = offering.Id, StudentUserId = _student.Id, FinalScore = 88, Version = 1, CalculatedAt = FixedUtcNow.UtcDateTime.AddDays(-1), IsFinal = false },
            new FinalOutcome { CourseOfferingId = offering.Id, StudentUserId = _student.Id, FinalScore = 91, Version = 2, CalculatedAt = FixedUtcNow.UtcDateTime, IsFinal = false });
        await _dbContext.SaveChangesAsync();

        var gradesSelf = await _service.GetGradesAsync(_school.Id, _student.Id, _student.Id, 1, 20);
        var gradesParent = await _service.GetGradesAsync(_school.Id, _linkedParent.Id, _student.Id, 1, 20);
        var gradesStranger = await _service.GetGradesAsync(_school.Id, _unlinkedParent.Id, _student.Id, 1, 20);
        var outcomesParent = await _service.GetFinalOutcomesAsync(_school.Id, _linkedParent.Id, _student.Id);

        Assert.Multiple(() =>
        {
            Assert.That(gradesSelf.Succeeded, Is.True, gradesSelf.Error);
            Assert.That(gradesSelf.Value!.Total, Is.EqualTo(1));
            Assert.That(gradesSelf.Value.Items[0].Score, Is.EqualTo(98));
            Assert.That(gradesSelf.Value.Items[0].Assessment.Name, Is.EqualTo("Midterm Exam"));
            Assert.That(gradesSelf.Value.Items[0].Assessment.InstructorName, Is.EqualTo("Albert Einstein"));
            Assert.That(gradesParent.Succeeded, Is.True);
            Assert.That(gradesParent.Value!.Total, Is.EqualTo(1));
            Assert.That(gradesStranger.Succeeded, Is.False);
            Assert.That(gradesStranger.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(outcomesParent.Succeeded, Is.True);
            Assert.That(outcomesParent.Value, Has.Count.EqualTo(2));
            Assert.That(outcomesParent.Value![0].Version, Is.EqualTo(2));
            Assert.That(outcomesParent.Value[0].FinalScore, Is.EqualTo(91));
            Assert.That(outcomesParent.Value[1].Version, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task GetScheduleAsync_ReturnsActiveCurrentTermTemplatesAndExcludesEndedOrInactive()
    {
        var activeOffering = new CourseOffering { InstitutionId = _school.Id, CourseId = _mathCourse.Id, TermId = _currentTerm.Id, Name = "Math A", GradeLevel = 12, Units = 5 };
        var droppedOffering = new CourseOffering { InstitutionId = _school.Id, CourseId = _mathCourse.Id, TermId = _currentTerm.Id, Name = "Math Dropped", GradeLevel = 12, Units = 5 };
        var oldOffering = new CourseOffering { InstitutionId = _school.Id, CourseId = _mathCourse.Id, TermId = _oldTerm.Id, Name = "Math Old", GradeLevel = 11, Units = 5 };
        _dbContext.CourseOfferings.AddRange(activeOffering, droppedOffering, oldOffering);
        await _dbContext.SaveChangesAsync();

        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        _dbContext.CourseInstructors.Add(new CourseInstructor { CourseOfferingId = activeOffering.Id, InstructorUserId = _teacher.Id, InstructorRole = InstructorRole.Primary });
        _dbContext.Enrollments.AddRange(
            new Enrollment { CourseOfferingId = activeOffering.Id, StudentUserId = _student.Id, Status = EnrollmentStatus.Active, EnrolledFrom = today.AddDays(-5) },
            new Enrollment { CourseOfferingId = droppedOffering.Id, StudentUserId = _student.Id, Status = EnrollmentStatus.Ended, EnrolledFrom = today.AddDays(-10), EnrolledTo = today.AddDays(-1) },
            new Enrollment { CourseOfferingId = oldOffering.Id, StudentUserId = _student.Id, Status = EnrollmentStatus.Active, EnrolledFrom = today.AddDays(-100) });
        _dbContext.LessonTemplates.AddRange(
            new LessonTemplate { CourseOfferingId = activeOffering.Id, RoomId = _room303.Id, DayOfWeek = 1, StartTime = new(12, 0), EndTime = new(14, 0), IsActive = true },
            new LessonTemplate { CourseOfferingId = activeOffering.Id, RoomId = _room303.Id, DayOfWeek = 3, StartTime = new(12, 0), EndTime = new(14, 0), IsActive = false },
            new LessonTemplate { CourseOfferingId = droppedOffering.Id, RoomId = _room303.Id, DayOfWeek = 2, StartTime = new(10, 0), EndTime = new(11, 30), IsActive = true },
            new LessonTemplate { CourseOfferingId = oldOffering.Id, RoomId = _room303.Id, DayOfWeek = 4, StartTime = new(10, 0), EndTime = new(11, 30), IsActive = true });
        await _dbContext.SaveChangesAsync();

        var selfSchedule = await _service.GetScheduleAsync(_school.Id, _student.Id, _student.Id);
        var parentSchedule = await _service.GetScheduleAsync(_school.Id, _linkedParent.Id, _student.Id);
        var strangerSchedule = await _service.GetScheduleAsync(_school.Id, _unlinkedParent.Id, _student.Id);

        Assert.Multiple(() =>
        {
            Assert.That(selfSchedule.Succeeded, Is.True, selfSchedule.Error);
            Assert.That(selfSchedule.Value, Has.Count.EqualTo(1));
            Assert.That(selfSchedule.Value![0].DayOfTheWeek, Is.EqualTo(1));
            Assert.That(selfSchedule.Value[0].Room, Is.EqualTo("303"));
            Assert.That(selfSchedule.Value[0].CourseName, Is.EqualTo("Mathematics"));
            Assert.That(selfSchedule.Value[0].InstructorName, Is.EqualTo("Albert Einstein"));
            Assert.That(parentSchedule.Succeeded, Is.True);
            Assert.That(parentSchedule.Value, Has.Count.EqualTo(1));
            Assert.That(strangerSchedule.Succeeded, Is.False);
            Assert.That(strangerSchedule.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    private static User CreateUser(
        string email,
        string firstName,
        string lastName,
        string? governmentId = null,
        string? phoneNumber = null)
    {
        var user = new User { Email = email, PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        user.UserInfo = new UserInfo
        {
            UserId = user.Id,
            User = user,
            FirstName = firstName,
            LastName = lastName,
            GovernmentId = governmentId,
            PhoneNumber = phoneNumber
        };
        return user;
    }
}
