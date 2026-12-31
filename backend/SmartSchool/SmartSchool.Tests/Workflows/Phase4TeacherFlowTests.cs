using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Teacher;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Workflows;

/// <summary>
/// End-to-end Phase 4 (M4) vertical-slice acceptance test covering teacher offerings & roster,
/// lazy lesson creation (lessons/ensure), attendance upsert + delete, justification review,
/// assessment creation with weight validation, score entry, publication -> versioned FinalOutcome
/// recalculation, and post-publish score edit invalidating publication.
/// </summary>
[TestFixture]
public class Phase4TeacherFlowTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ServiceProvider _serviceProvider = null!;

    [SetUp]
    public void SetUp()
    {
        var dbName = $"phase4-e2e-flow-{Guid.NewGuid()}";
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddScoped<ITeacherOfferingService, TeacherOfferingService>();
        services.AddScoped<ITeacherAttendanceService, TeacherAttendanceService>();
        services.AddScoped<ITeacherJustificationService, TeacherJustificationService>();
        services.AddScoped<ITeacherGradebookService, TeacherGradebookService>();
        _serviceProvider = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown() => _serviceProvider.Dispose();

    [Test]
    public async Task FullPhase4Workflow_OfferingsAttendanceJustificationsAndGradebookPublish()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var offerings = scope.ServiceProvider.GetRequiredService<ITeacherOfferingService>();
        var attendance = scope.ServiceProvider.GetRequiredService<ITeacherAttendanceService>();
        var justifications = scope.ServiceProvider.GetRequiredService<ITeacherJustificationService>();
        var gradebook = scope.ServiceProvider.GetRequiredService<ITeacherGradebookService>();

        // 1. Seed school, academic year, term, room, course, offering, teacher, student, homeroom, lesson template.
        var school = new Institution { Name = "Central High", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        var teacher = CreateUser("albert@school.edu", "Albert", "Einstein");
        var student = CreateUser("john@school.edu", "John", "Doe");
        db.Institutions.Add(school);
        db.Users.AddRange(teacher, student);
        await db.SaveChangesAsync();

        var year = new AcademicYear { InstitutionId = school.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var course = new Course { InstitutionId = school.Id, Name = "Mathematics", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        var building = new Building { InstitutionId = school.Id, Name = "Main" };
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

        var offering = new CourseOffering { InstitutionId = school.Id, CourseId = course.Id, TermId = term.Id, Name = "Math Section A", GradeLevel = 12, Units = 5 };
        db.CourseOfferings.Add(offering);
        await db.SaveChangesAsync();

        db.CourseInstructors.Add(new CourseInstructor { CourseOfferingId = offering.Id, InstructorUserId = teacher.Id, InstructorRole = InstructorRole.Primary });
        db.Enrollments.Add(new Enrollment { CourseOfferingId = offering.Id, StudentUserId = student.Id, Status = EnrollmentStatus.Active, EnrolledFrom = new(2026, 9, 1) });
        db.HomeroomAssignments.Add(new HomeroomAssignment { HomeroomId = homeroom.Id, StudentUserId = student.Id, AssignedFrom = new(2026, 9, 1) });
        db.LessonTemplates.Add(new LessonTemplate { CourseOfferingId = offering.Id, RoomId = room.Id, DayOfWeek = 1, StartTime = new(12, 0), EndTime = new(14, 0), IsActive = true });
        await db.SaveChangesAsync();

        // 2. Teacher reads assigned offerings and student roster.
        var assignedOfferings = (await offerings.GetAssignedOfferingsAsync(school.Id, teacher.Id)).Value!;
        var roster = (await offerings.GetOfferingStudentsAsync(school.Id, offering.Id)).Value!;

        // 3. Ensure lesson lazily + record attendance + simulate student justification request + approve it.
        var ensured1 = (await attendance.EnsureLessonAsync(school.Id, offering.Id, new EnsureLessonRequest(1, new(12, 0), new(14, 0), new(2026, 10, 22)))).Value!;
        var ensured2 = (await attendance.EnsureLessonAsync(school.Id, offering.Id, new EnsureLessonRequest(1, new(12, 0), new(14, 0), new(2026, 10, 22)))).Value!;

        await attendance.UpsertLessonEventsAsync(
            school.Id, offering.Id, ensured1.Id,
            new UpsertLessonEventsRequest([new UpsertLessonEventItemRequest(student.Id, LessonEventType.Absent)]));
        var events = (await attendance.GetLessonEventsAsync(school.Id, offering.Id, ensured1.Id)).Value!;

        var justReq = new EventJustificationRequest
        {
            LessonEventId = events[0].Id,
            UserId = student.Id,
            Message = "Doctor note",
            SentAt = FixedUtcNow.UtcDateTime.AddHours(-1),
            WasHandled = false
        };
        db.EventJustificationRequests.Add(justReq);
        await db.SaveChangesAsync();

        var reviewResult = await justifications.ReviewJustificationRequestAsync(
            school.Id, offering.Id, justReq.Id, teacher.Id, new ReviewJustificationRequest(true));
        var eventsAfterReview = (await attendance.GetLessonEventsAsync(school.Id, offering.Id, ensured1.Id)).Value!;

        // 4. Create assessments totaling 100%, enter scores, publish both, verify FinalOutcome versions.
        var midterm = (await gradebook.CreateAssessmentAsync(
            school.Id, offering.Id, new CreateAssessmentRequest("Midterm", AssessmentType.Test, 30, 100))).Value!;
        var finalExam = (await gradebook.CreateAssessmentAsync(
            school.Id, offering.Id, new CreateAssessmentRequest("Final", AssessmentType.Exam, 70, 100))).Value!;

        await gradebook.RecordScoreAsync(school.Id, offering.Id, student.Id, midterm.Id, teacher.Id, new RecordAssessmentScoreRequest(100));
        await gradebook.RecordScoreAsync(school.Id, offering.Id, student.Id, finalExam.Id, teacher.Id, new RecordAssessmentScoreRequest(80));

        var pub1 = await gradebook.PublishAssessmentAsync(school.Id, offering.Id, midterm.Id, teacher.Id, new PublishAssessmentRequest(true));
        var pub2 = await gradebook.PublishAssessmentAsync(school.Id, offering.Id, finalExam.Id, teacher.Id, new PublishAssessmentRequest(true));

        // 5. Post-publish score edit reverts publication and recalculates FinalOutcome (version 3).
        await gradebook.RecordScoreAsync(school.Id, offering.Id, student.Id, finalExam.Id, teacher.Id, new RecordAssessmentScoreRequest(90));
        var finalAfterEdit = await db.Assessments.AsNoTracking().SingleAsync(a => a.Id == finalExam.Id);

        // Re-publish final exam -> version 4 (0.3*100 + 0.7*90 = 93).
        await gradebook.PublishAssessmentAsync(school.Id, offering.Id, finalExam.Id, teacher.Id, new PublishAssessmentRequest(true));

        var outcomes = await db.FinalOutcomes
            .Where(o => o.StudentUserId == student.Id && o.CourseOfferingId == offering.Id)
            .OrderBy(o => o.Version)
            .ToListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(assignedOfferings, Has.Count.EqualTo(1));
            Assert.That(assignedOfferings[0].StudentCount, Is.EqualTo(1));
            Assert.That(roster, Has.Count.EqualTo(1));
            Assert.That(roster[0].Homeroom, Is.EqualTo("Y-12A"));
            Assert.That(ensured2.Id, Is.EqualTo(ensured1.Id));
            Assert.That(reviewResult.Succeeded, Is.True, reviewResult.Error);
            Assert.That(eventsAfterReview[0].IsJustified, Is.True);
            Assert.That(pub1.Succeeded, Is.True, pub1.Error);
            Assert.That(pub2.Succeeded, Is.True, pub2.Error);
            Assert.That(finalAfterEdit.IsPublished, Is.False);
            Assert.That(outcomes, Has.Count.EqualTo(4));
            Assert.That(outcomes[0].FinalScore, Is.EqualTo(100)); // only midterm published
            Assert.That(outcomes[1].FinalScore, Is.EqualTo(86));  // 0.3*100 + 0.7*80
            Assert.That(outcomes[2].FinalScore, Is.EqualTo(100)); // final reverted on edit, only midterm published
            Assert.That(outcomes[3].FinalScore, Is.EqualTo(93));  // 0.3*100 + 0.7*90 after re-publish
        });
    }

    private static User CreateUser(string email, string firstName, string lastName)
    {
        var user = new User { Email = email, PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        user.UserInfo = new UserInfo { UserId = user.Id, User = user, FirstName = firstName, LastName = lastName };
        return user;
    }
}
