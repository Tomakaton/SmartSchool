using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Student;
using SmartSchool.API.Contracts.Teacher;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Student;
using SmartSchool.API.Services.Teacher;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Workflows;

/// <summary>
/// End-to-end Phase 5 (M5) vertical-slice acceptance test covering cross-institution parent
/// discovery, strict student/parent scoping (404 on out-of-scope IDs), attendance events and
/// student-to-teacher justification round-trip, published-only grades, versioned final outcomes,
/// and current-semester schedule.
/// </summary>
[TestFixture]
public class Phase5StudentParentFlowTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ServiceProvider _serviceProvider = null!;

    [SetUp]
    public void SetUp()
    {
        var dbName = $"phase5-e2e-flow-{Guid.NewGuid()}";
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddScoped<IParentPortalService, ParentPortalService>();
        services.AddScoped<IStudentPortalService, StudentPortalService>();
        services.AddScoped<ITeacherAttendanceService, TeacherAttendanceService>();
        services.AddScoped<ITeacherJustificationService, TeacherJustificationService>();
        services.AddScoped<ITeacherGradebookService, TeacherGradebookService>();
        _serviceProvider = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown() => _serviceProvider.Dispose();

    [Test]
    public async Task FullPhase5Workflow_ParentDiscoveryScopingJustifyGradesOutcomesAndSchedule()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var parentPortal = scope.ServiceProvider.GetRequiredService<IParentPortalService>();
        var studentPortal = scope.ServiceProvider.GetRequiredService<IStudentPortalService>();
        var teacherAttendance = scope.ServiceProvider.GetRequiredService<ITeacherAttendanceService>();
        var teacherJustifications = scope.ServiceProvider.GetRequiredService<ITeacherJustificationService>();
        var teacherGradebook = scope.ServiceProvider.GetRequiredService<ITeacherGradebookService>();

        var studentRole = new Role { Name = RoleNames.Student, IsActive = true };
        var parentRole = new Role { Name = RoleNames.Parent, IsActive = true };
        var teacherRole = new Role { Name = RoleNames.Teacher, IsActive = true };
        db.Roles.AddRange(studentRole, parentRole, teacherRole);

        var activeSchool = new Institution { Name = "Central High", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        var suspendedSchool = new Institution { Name = "Closed Academy", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Suspended, DateCreated = FixedUtcNow.UtcDateTime };
        var student = CreateUser("john@school.edu", "John", "Doe");
        var peerStudent = CreateUser("peer@school.edu", "Peer", "Kid");
        var parent = CreateUser("father@school.edu", "Father", "Doe", "11112222", "+972501234567");
        var unlinkedParent = CreateUser("other-parent@school.edu", "Other", "Parent");
        var teacher = CreateUser("albert@school.edu", "Albert", "Einstein");

        db.Institutions.AddRange(activeSchool, suspendedSchool);
        db.Users.AddRange(student, peerStudent, parent, unlinkedParent, teacher);
        await db.SaveChangesAsync();

        var year = new AcademicYear { InstitutionId = activeSchool.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var course = new Course { InstitutionId = activeSchool.Id, Name = "Mathematics", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        var building = new Building { InstitutionId = activeSchool.Id, Name = "Main" };
        db.AcademicYears.Add(year);
        db.Courses.Add(course);
        db.Buildings.Add(building);
        await db.SaveChangesAsync();

        var term = new Term { AcademicYearId = year.Id, Name = "Fall 2026", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        var room = new Room { BuildingId = building.Id, RoomNumber = "303", Capacity = 30 };
        var homeroom = new Homeroom { AcademicYearId = year.Id, Name = "Y-12A", GradeLevel = 12 };
        db.Terms.Add(term);
        db.Rooms.Add(room);
        db.Homerooms.Add(homeroom);
        await db.SaveChangesAsync();

        var offering = new CourseOffering { InstitutionId = activeSchool.Id, CourseId = course.Id, TermId = term.Id, Name = "Math A", GradeLevel = 12, Units = 5 };
        db.CourseOfferings.Add(offering);
        await db.SaveChangesAsync();

        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        db.RoleAssignments.AddRange(
            new RoleAssignment { UserId = student.Id, RoleId = studentRole.Id, InstitutionId = activeSchool.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = student.Id, RoleId = studentRole.Id, InstitutionId = suspendedSchool.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = peerStudent.Id, RoleId = studentRole.Id, InstitutionId = activeSchool.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = parent.Id, RoleId = parentRole.Id, InstitutionId = activeSchool.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = parent.Id, RoleId = parentRole.Id, InstitutionId = suspendedSchool.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = unlinkedParent.Id, RoleId = parentRole.Id, InstitutionId = activeSchool.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = teacher.Id, RoleId = teacherRole.Id, InstitutionId = activeSchool.Id, ValidFrom = today.AddDays(-10) });

        db.ParentChildRelations.Add(new ParentChildRelation
        {
            ParentUserId = parent.Id,
            ChildUserId = student.Id,
            RelationType = ParentRelationshipType.Father,
            ValidFrom = today.AddDays(-10)
        });
        db.HomeroomAssignments.Add(new HomeroomAssignment { HomeroomId = homeroom.Id, StudentUserId = student.Id, AssignedFrom = today.AddDays(-10) });
        db.CourseInstructors.Add(new CourseInstructor { CourseOfferingId = offering.Id, InstructorUserId = teacher.Id, InstructorRole = InstructorRole.Primary });
        db.Enrollments.Add(new Enrollment { CourseOfferingId = offering.Id, StudentUserId = student.Id, Status = EnrollmentStatus.Active, EnrolledFrom = today.AddDays(-10) });
        db.LessonTemplates.Add(new LessonTemplate { CourseOfferingId = offering.Id, RoomId = room.Id, DayOfWeek = 1, StartTime = new(12, 0), EndTime = new(14, 0), IsActive = true });
        await db.SaveChangesAsync();

        // 1. Parent discovery returns only active school child.
        var myChildren = await parentPortal.GetMyChildrenAsync(parent.Id);

        // 2. Student reads parent info; parent calling student-only endpoint gets 404.
        var parentsInfo = await studentPortal.GetParentsInfoAsync(activeSchool.Id, student.Id, student.Id);
        var parentCallingParentsInfo = await studentPortal.GetParentsInfoAsync(activeSchool.Id, parent.Id, student.Id);

        // 3. Teacher ensures lesson and marks absence -> student & linked parent see it; unlinked parent & peer get 404.
        var lesson = (await teacherAttendance.EnsureLessonAsync(
            activeSchool.Id, offering.Id, new EnsureLessonRequest(1, new(12, 0), new(14, 0), new(2026, 10, 22)))).Value!;
        await teacherAttendance.UpsertLessonEventsAsync(
            activeSchool.Id, offering.Id, lesson.Id,
            new UpsertLessonEventsRequest([new UpsertLessonEventItemRequest(student.Id, LessonEventType.Absent)]));

        var eventsBefore = await studentPortal.GetLessonEventsAsync(activeSchool.Id, parent.Id, student.Id, 1, 20);
        var unlinkedEvents = await studentPortal.GetLessonEventsAsync(activeSchool.Id, unlinkedParent.Id, student.Id, 1, 20);
        var peerEvents = await studentPortal.GetLessonEventsAsync(activeSchool.Id, peerStudent.Id, student.Id, 1, 20);

        // 4. Student submits justification -> duplicate pending returns 409 -> teacher approves -> IsJustified becomes true.
        var eventId = eventsBefore.Value!.Items[0].Id;
        var submitted = await studentPortal.SubmitJustificationAsync(
            activeSchool.Id, student.Id, student.Id, eventId, new SubmitJustificationRequest("Medical appointment"));
        var duplicatePending = await studentPortal.SubmitJustificationAsync(
            activeSchool.Id, student.Id, student.Id, eventId, new SubmitJustificationRequest("Duplicate"));
        var teacherApproved = await teacherJustifications.ReviewJustificationRequestAsync(
            activeSchool.Id, offering.Id, submitted.Value!.Id, teacher.Id, new ReviewJustificationRequest(true));
        var eventsAfter = await studentPortal.GetLessonEventsAsync(activeSchool.Id, student.Id, student.Id, 1, 20);

        // 5. Teacher creates assessments (40% + 60%), enters scores, publishes midterm only, then final.
        var midterm = (await teacherGradebook.CreateAssessmentAsync(
            activeSchool.Id, offering.Id, new CreateAssessmentRequest("Midterm", AssessmentType.Test, 40, 100))).Value!;
        var finalExam = (await teacherGradebook.CreateAssessmentAsync(
            activeSchool.Id, offering.Id, new CreateAssessmentRequest("Final", AssessmentType.Exam, 60, 100))).Value!;
        await teacherGradebook.RecordScoreAsync(activeSchool.Id, offering.Id, student.Id, midterm.Id, teacher.Id, new RecordAssessmentScoreRequest(90));
        await teacherGradebook.RecordScoreAsync(activeSchool.Id, offering.Id, student.Id, finalExam.Id, teacher.Id, new RecordAssessmentScoreRequest(80));

        await teacherGradebook.PublishAssessmentAsync(activeSchool.Id, offering.Id, midterm.Id, teacher.Id, new PublishAssessmentRequest(true));
        var gradesAfterMidterm = await studentPortal.GetGradesAsync(activeSchool.Id, parent.Id, student.Id, 1, 20);
        var outcomesAfterMidterm = await studentPortal.GetFinalOutcomesAsync(activeSchool.Id, parent.Id, student.Id);

        await teacherGradebook.PublishAssessmentAsync(activeSchool.Id, offering.Id, finalExam.Id, teacher.Id, new PublishAssessmentRequest(true));
        var gradesAfterFinal = await studentPortal.GetGradesAsync(activeSchool.Id, student.Id, student.Id, 1, 20);
        var outcomesAfterFinal = await studentPortal.GetFinalOutcomesAsync(activeSchool.Id, student.Id, student.Id);

        // 6. Schedule for student and linked parent.
        var schedule = await studentPortal.GetScheduleAsync(activeSchool.Id, parent.Id, student.Id);

        Assert.Multiple(() =>
        {
            Assert.That(myChildren.Succeeded, Is.True, myChildren.Error);
            Assert.That(myChildren.Value, Has.Count.EqualTo(1));
            Assert.That(myChildren.Value![0].InstitutionId, Is.EqualTo(activeSchool.Id));
            Assert.That(myChildren.Value[0].Homeroom, Is.EqualTo("Y-12A"));
            Assert.That(parentsInfo.Succeeded, Is.True);
            Assert.That(parentsInfo.Value, Has.Count.EqualTo(1));
            Assert.That(parentCallingParentsInfo.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(eventsBefore.Value!.Total, Is.EqualTo(1));
            Assert.That(eventsBefore.Value.Items[0].IsJustified, Is.False);
            Assert.That(unlinkedEvents.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(peerEvents.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(submitted.Succeeded, Is.True, submitted.Error);
            Assert.That(duplicatePending.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(teacherApproved.Succeeded, Is.True, teacherApproved.Error);
            Assert.That(eventsAfter.Value!.Items[0].IsJustified, Is.True);
            Assert.That(gradesAfterMidterm.Value!.Total, Is.EqualTo(1));
            Assert.That(outcomesAfterMidterm.Value, Has.Count.EqualTo(1));
            Assert.That(outcomesAfterMidterm.Value![0].FinalScore, Is.EqualTo(90));
            Assert.That(gradesAfterFinal.Value!.Total, Is.EqualTo(2));
            Assert.That(outcomesAfterFinal.Value, Has.Count.EqualTo(2));
            Assert.That(outcomesAfterFinal.Value![0].Version, Is.EqualTo(2));
            Assert.That(outcomesAfterFinal.Value[0].FinalScore, Is.EqualTo(84));
            Assert.That(schedule.Succeeded, Is.True);
            Assert.That(schedule.Value, Has.Count.EqualTo(1));
            Assert.That(schedule.Value![0].Room, Is.EqualTo("303"));
            Assert.That(schedule.Value[0].InstructorName, Is.EqualTo("Albert Einstein"));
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
