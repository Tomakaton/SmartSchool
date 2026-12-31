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
public class TeacherGradebookServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private TeacherGradebookService _service = null!;
    private Institution _school = null!;
    private CourseOffering _offering = null!;
    private User _teacher = null!;
    private User _student1 = null!;
    private User _student2 = null!;
    private User _unenrolledStudent = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"teacher-gradebook-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _service = new TeacherGradebookService(_dbContext, new FixedTimeProvider(FixedUtcNow));

        _school = new Institution { Name = "School A", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        _teacher = CreateUser("teacher@example.com", "Albert", "Einstein");
        _student1 = CreateUser("s1@example.com", "John", "Doe");
        _student2 = CreateUser("s2@example.com", "Jane", "Roe");
        _unenrolledStudent = CreateUser("other@example.com", "Other", "Kid");
        _dbContext.Institutions.Add(_school);
        _dbContext.Users.AddRange(_teacher, _student1, _student2, _unenrolledStudent);
        await _dbContext.SaveChangesAsync();

        var year = new AcademicYear { InstitutionId = _school.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var course = new Course { InstitutionId = _school.Id, Name = "Mathematics", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        _dbContext.AcademicYears.Add(year);
        _dbContext.Courses.Add(course);
        await _dbContext.SaveChangesAsync();

        var term = new Term { AcademicYearId = year.Id, Name = "Fall", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        _dbContext.Terms.Add(term);
        await _dbContext.SaveChangesAsync();

        _offering = new CourseOffering { InstitutionId = _school.Id, CourseId = course.Id, TermId = term.Id, Name = "Math A", GradeLevel = 12, Units = 5 };
        _dbContext.CourseOfferings.Add(_offering);
        await _dbContext.SaveChangesAsync();

        _dbContext.Enrollments.AddRange(
            new Enrollment { CourseOfferingId = _offering.Id, StudentUserId = _student1.Id, Status = EnrollmentStatus.Active, EnrolledFrom = new(2026, 9, 1) },
            new Enrollment { CourseOfferingId = _offering.Id, StudentUserId = _student2.Id, Status = EnrollmentStatus.Active, EnrolledFrom = new(2026, 9, 1) });
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task AssessmentCrud_EnforcesWeightCapAndDeleteGuards()
    {
        var midterm = await _service.CreateAssessmentAsync(
            _school.Id, _offering.Id, new CreateAssessmentRequest("Midterm", AssessmentType.Test, 60, 100));
        var overCap = await _service.CreateAssessmentAsync(
            _school.Id, _offering.Id, new CreateAssessmentRequest("Final", AssessmentType.Exam, 50, 100));
        var finalExam = await _service.CreateAssessmentAsync(
            _school.Id, _offering.Id, new CreateAssessmentRequest("Final", AssessmentType.Exam, 40, 100));

        var updateMidterm = await _service.UpdateAssessmentAsync(
            _school.Id, _offering.Id, midterm.Value!.Id, new UpdateAssessmentRequest("Midterm v2", AssessmentType.Test, 60, 100));

        var recordScore = await _service.RecordScoreAsync(
            _school.Id, _offering.Id, _student1.Id, midterm.Value.Id, _teacher.Id, new RecordAssessmentScoreRequest(90));
        var deleteGraded = await _service.DeleteAssessmentAsync(_school.Id, _offering.Id, midterm.Value.Id);
        var deleteUngraded = await _service.DeleteAssessmentAsync(_school.Id, _offering.Id, finalExam.Value!.Id);

        Assert.Multiple(() =>
        {
            Assert.That(midterm.Succeeded, Is.True, midterm.Error);
            Assert.That(overCap.Succeeded, Is.False);
            Assert.That(overCap.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(finalExam.Succeeded, Is.True, finalExam.Error);
            Assert.That(updateMidterm.Succeeded, Is.True, updateMidterm.Error);
            Assert.That(recordScore.Succeeded, Is.True, recordScore.Error);
            Assert.That(deleteGraded.Succeeded, Is.False);
            Assert.That(deleteGraded.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(deleteUngraded.Succeeded, Is.True, deleteUngraded.Error);
        });
    }

    [Test]
    public async Task RecordScoreAsync_ValidatesBoundsEnrollmentAndRevertsPublishedFlag()
    {
        var assessment = (await _service.CreateAssessmentAsync(
            _school.Id, _offering.Id, new CreateAssessmentRequest("Quiz 1", AssessmentType.Quiz, 100, 50))).Value!;

        var outOfBounds = await _service.RecordScoreAsync(
            _school.Id, _offering.Id, _student1.Id, assessment.Id, _teacher.Id, new RecordAssessmentScoreRequest(51));
        var unenrolled = await _service.RecordScoreAsync(
            _school.Id, _offering.Id, _unenrolledStudent.Id, assessment.Id, _teacher.Id, new RecordAssessmentScoreRequest(40));

        var entity = await _dbContext.Assessments.SingleAsync(a => a.Id == assessment.Id);
        entity.IsPublished = true;
        await _dbContext.SaveChangesAsync();

        var scored = await _service.RecordScoreAsync(
            _school.Id, _offering.Id, _student1.Id, assessment.Id, _teacher.Id, new RecordAssessmentScoreRequest(45));
        var results = (await _service.GetAssessmentResultsAsync(_school.Id, _offering.Id, assessment.Id)).Value!;
        var refreshed = await _dbContext.Assessments.AsNoTracking().SingleAsync(a => a.Id == assessment.Id);

        Assert.Multiple(() =>
        {
            Assert.That(outOfBounds.Succeeded, Is.False);
            Assert.That(outOfBounds.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(unenrolled.Succeeded, Is.False);
            Assert.That(unenrolled.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(scored.Succeeded, Is.True, scored.Error);
            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].RawScore, Is.EqualTo(45));
            Assert.That(refreshed.IsPublished, Is.False);
        });
    }

    [Test]
    public async Task PublishAssessmentAsync_RequiresWeight100RecalculatesVersionedOutcomesAndPreservesHistory()
    {
        var midterm = (await _service.CreateAssessmentAsync(
            _school.Id, _offering.Id, new CreateAssessmentRequest("Midterm", AssessmentType.Test, 40, 100))).Value!;

        var publishUnder100 = await _service.PublishAssessmentAsync(
            _school.Id, _offering.Id, midterm.Id, _teacher.Id, new PublishAssessmentRequest(true));

        var finalExam = (await _service.CreateAssessmentAsync(
            _school.Id, _offering.Id, new CreateAssessmentRequest("Final", AssessmentType.Exam, 60, 100))).Value!;

        // Only student1 graded on midterm (partial data allowed: student2 has no score yet).
        await _service.RecordScoreAsync(
            _school.Id, _offering.Id, _student1.Id, midterm.Id, _teacher.Id, new RecordAssessmentScoreRequest(90));
        await _service.RecordScoreAsync(
            _school.Id, _offering.Id, _student1.Id, finalExam.Id, _teacher.Id, new RecordAssessmentScoreRequest(80));

        var publishMidterm = await _service.PublishAssessmentAsync(
            _school.Id, _offering.Id, midterm.Id, _teacher.Id, new PublishAssessmentRequest(true));
        var publishFinal = await _service.PublishAssessmentAsync(
            _school.Id, _offering.Id, finalExam.Id, _teacher.Id, new PublishAssessmentRequest(true));

        var deletePublished = await _service.DeleteAssessmentAsync(_school.Id, _offering.Id, midterm.Id);

        var unpublishFinal = await _service.PublishAssessmentAsync(
            _school.Id, _offering.Id, finalExam.Id, _teacher.Id, new PublishAssessmentRequest(false));

        var student1Outcomes = await _dbContext.FinalOutcomes
            .Where(o => o.StudentUserId == _student1.Id)
            .OrderBy(o => o.Version)
            .ToListAsync();
        var student2Outcomes = await _dbContext.FinalOutcomes
            .Where(o => o.StudentUserId == _student2.Id)
            .ToListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(publishUnder100.Succeeded, Is.False);
            Assert.That(publishUnder100.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(publishMidterm.Succeeded, Is.True, publishMidterm.Error);
            Assert.That(publishFinal.Succeeded, Is.True, publishFinal.Error);
            Assert.That(deletePublished.Succeeded, Is.False);
            Assert.That(deletePublished.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(unpublishFinal.Succeeded, Is.True, unpublishFinal.Error);
            Assert.That(student1Outcomes, Has.Count.EqualTo(2));
            Assert.That(student1Outcomes[0].Version, Is.EqualTo(1));
            Assert.That(student1Outcomes[0].FinalScore, Is.EqualTo(90));
            Assert.That(student1Outcomes[1].Version, Is.EqualTo(2));
            Assert.That(student1Outcomes[1].FinalScore, Is.EqualTo(84)); // 0.4*90 + 0.6*80 = 36 + 48 = 84
            Assert.That(student2Outcomes, Is.Empty);
        });
    }

    private static User CreateUser(string email, string firstName, string lastName)
    {
        var user = new User { Email = email, PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        user.UserInfo = new UserInfo { UserId = user.Id, User = user, FirstName = firstName, LastName = lastName };
        return user;
    }
}
