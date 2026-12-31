using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Teacher;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class TeacherOfferingServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private TeacherOfferingService _service = null!;
    private Institution _schoolA = null!;
    private Institution _schoolB = null!;
    private User _teacher = null!;
    private User _student1 = null!;
    private User _student2 = null!;
    private CourseOffering _offeringA = null!;
    private CourseOffering _expiredOfferingA = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"teacher-offering-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _service = new TeacherOfferingService(_dbContext, new FixedTimeProvider(FixedUtcNow));

        _schoolA = new Institution { Name = "School A", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        _schoolB = new Institution { Name = "School B", Type = "HIGH_SCHOOL", TimeZoneId = "UTC", Status = InstitutionStatus.Active, DateCreated = FixedUtcNow.UtcDateTime };
        _teacher = CreateUser("albert@example.com", "Albert", "Einstein");
        _student1 = CreateUser("s1@example.com", "John", "Doe");
        _student2 = CreateUser("s2@example.com", "Jane", "Adams");
        _dbContext.Institutions.AddRange(_schoolA, _schoolB);
        _dbContext.Users.AddRange(_teacher, _student1, _student2);
        await _dbContext.SaveChangesAsync();

        var yearA = new AcademicYear { InstitutionId = _schoolA.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var courseA = new Course { InstitutionId = _schoolA.Id, Name = "Mathematics", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        _dbContext.AcademicYears.Add(yearA);
        _dbContext.Courses.Add(courseA);
        await _dbContext.SaveChangesAsync();

        var termA = new Term { AcademicYearId = yearA.Id, Name = "Fall", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        var homeroomA = new Homeroom { AcademicYearId = yearA.Id, Name = "Y-12A", GradeLevel = 12 };
        _dbContext.Terms.Add(termA);
        _dbContext.Homerooms.Add(homeroomA);
        await _dbContext.SaveChangesAsync();

        _offeringA = new CourseOffering { InstitutionId = _schoolA.Id, CourseId = courseA.Id, TermId = termA.Id, Name = "Math Section A", GradeLevel = 12, Units = 5 };
        _expiredOfferingA = new CourseOffering { InstitutionId = _schoolA.Id, CourseId = courseA.Id, TermId = termA.Id, Name = "Math Old", GradeLevel = 12, Units = 5 };
        _dbContext.CourseOfferings.AddRange(_offeringA, _expiredOfferingA);
        await _dbContext.SaveChangesAsync();

        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        _dbContext.CourseInstructors.AddRange(
            new CourseInstructor { CourseOfferingId = _offeringA.Id, InstructorUserId = _teacher.Id, InstructorRole = InstructorRole.Primary },
            new CourseInstructor { CourseOfferingId = _expiredOfferingA.Id, InstructorUserId = _teacher.Id, InstructorRole = InstructorRole.Substitute, ValidFrom = today.AddDays(-10), ValidTo = today.AddDays(-1) });
        _dbContext.Enrollments.AddRange(
            new Enrollment { CourseOfferingId = _offeringA.Id, StudentUserId = _student1.Id, Status = EnrollmentStatus.Active, EnrolledFrom = today.AddDays(-5) },
            new Enrollment { CourseOfferingId = _offeringA.Id, StudentUserId = _student2.Id, Status = EnrollmentStatus.Ended, EnrolledFrom = today.AddDays(-10), EnrolledTo = today.AddDays(-1) });
        _dbContext.HomeroomAssignments.Add(
            new HomeroomAssignment { HomeroomId = homeroomA.Id, StudentUserId = _student1.Id, AssignedFrom = today.AddDays(-5) });
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task GetAssignedOfferingsAsync_ReturnsOnlyActiveAssignmentsWithActiveStudentCount()
    {
        var result = await _service.GetAssignedOfferingsAsync(_schoolA.Id, _teacher.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value, Has.Count.EqualTo(1));
            Assert.That(result.Value![0].Id, Is.EqualTo(_offeringA.Id));
            Assert.That(result.Value[0].CourseName, Is.EqualTo("Mathematics"));
            Assert.That(result.Value[0].StudentCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task GetOfferingStudentsAsync_ReturnsActiveEnrolledStudentsWithHomeroomAndRejectsCrossTenant()
    {
        var roster = await _service.GetOfferingStudentsAsync(_schoolA.Id, _offeringA.Id);
        var crossTenant = await _service.GetOfferingStudentsAsync(_schoolB.Id, _offeringA.Id);

        Assert.Multiple(() =>
        {
            Assert.That(roster.Succeeded, Is.True, roster.Error);
            Assert.That(roster.Value, Has.Count.EqualTo(1));
            Assert.That(roster.Value![0].Id, Is.EqualTo(_student1.Id));
            Assert.That(roster.Value[0].Homeroom, Is.EqualTo("Y-12A"));
            Assert.That(crossTenant.Succeeded, Is.False);
            Assert.That(crossTenant.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    private static User CreateUser(string email, string firstName, string lastName)
    {
        var user = new User { Email = email, PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        user.UserInfo = new UserInfo { UserId = user.Id, User = user, FirstName = firstName, LastName = lastName };
        return user;
    }
}
