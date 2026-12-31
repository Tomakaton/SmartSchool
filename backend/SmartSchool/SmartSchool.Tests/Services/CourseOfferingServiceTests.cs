using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Offerings;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Offerings;
using SmartSchool.API.Services.Scheduling;
using SmartSchool.Domain.Scheduling;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class CourseOfferingServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private FixedTimeProvider _timeProvider = null!;
    private CourseOfferingService _service = null!;
    private Institution _schoolA = null!;
    private Institution _schoolB = null!;
    private Term _termA = null!;
    private Term _termB = null!;
    private Course _activeCourseA = null!;
    private Course _inactiveCourseA = null!;
    private User _teacherA = null!;
    private User _studentA = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"course-offering-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _timeProvider = new FixedTimeProvider(FixedUtcNow);
        _service = new CourseOfferingService(_dbContext, new ScheduleSnapshotLoader(_dbContext), _timeProvider);

        var teacherRole = new Role { Name = RoleNames.Teacher, IsActive = true };
        var studentRole = new Role { Name = RoleNames.Student, IsActive = true };
        _schoolA = CreateInstitution("School A");
        _schoolB = CreateInstitution("School B");
        _dbContext.Roles.AddRange(teacherRole, studentRole);
        _dbContext.Institutions.AddRange(_schoolA, _schoolB);
        await _dbContext.SaveChangesAsync();

        var yearA = new AcademicYear { InstitutionId = _schoolA.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var yearB = new AcademicYear { InstitutionId = _schoolB.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        _dbContext.AcademicYears.AddRange(yearA, yearB);
        await _dbContext.SaveChangesAsync();

        _termA = new Term { AcademicYearId = yearA.Id, Name = "Fall 2026", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        _termB = new Term { AcademicYearId = yearB.Id, Name = "Fall 2026", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        _activeCourseA = new Course { InstitutionId = _schoolA.Id, Name = "Mathematics", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        _inactiveCourseA = new Course { InstitutionId = _schoolA.Id, Name = "Legacy", GradeLevel = 12, DefaultUnits = 2, IsActive = false };
        _teacherA = CreateUser("teacher@example.com", "Albert", "Einstein");
        _studentA = CreateUser("student@example.com", "John", "Doe");
        _dbContext.Terms.AddRange(_termA, _termB);
        _dbContext.Courses.AddRange(_activeCourseA, _inactiveCourseA);
        _dbContext.Users.AddRange(_teacherA, _studentA);
        await _dbContext.SaveChangesAsync();

        var yesterday = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime).AddDays(-1);
        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = _teacherA.Id, RoleId = teacherRole.Id, InstitutionId = _schoolA.Id, ValidFrom = yesterday },
            new RoleAssignment { UserId = _studentA.Id, RoleId = studentRole.Id, InstitutionId = _schoolA.Id, ValidFrom = yesterday });
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task CreateOfferingAsync_ValidatesCourseStatusTermOwnershipAndDuplicates()
    {
        var created = await _service.CreateOfferingAsync(
            _schoolA.Id,
            new CreateCourseOfferingRequest(_activeCourseA.Id, _termA.Id, "Math - Section A", 12, 5));
        var duplicate = await _service.CreateOfferingAsync(
            _schoolA.Id,
            new CreateCourseOfferingRequest(_activeCourseA.Id, _termA.Id, "Math - Section A", 12, 5));
        var inactiveCourse = await _service.CreateOfferingAsync(
            _schoolA.Id,
            new CreateCourseOfferingRequest(_inactiveCourseA.Id, _termA.Id, "Legacy A", 12, 2));
        var foreignTerm = await _service.CreateOfferingAsync(
            _schoolA.Id,
            new CreateCourseOfferingRequest(_activeCourseA.Id, _termB.Id, "Cross Tenant", 12, 5));

        Assert.Multiple(() =>
        {
            Assert.That(created.Succeeded, Is.True, created.Error);
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(duplicate.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(inactiveCourse.Succeeded, Is.False);
            Assert.That(inactiveCourse.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(foreignTerm.Succeeded, Is.False);
            Assert.That(foreignTerm.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task InstructorAndEnrollmentLifecycle_ValidatesDatesDuplicatesAndTemporalDeletes()
    {
        var offering = (await _service.CreateOfferingAsync(
            _schoolA.Id,
            new CreateCourseOfferingRequest(_activeCourseA.Id, _termA.Id, "Math - Section A", 12, 5))).Value!;

        var outOfTerm = await _service.AssignInstructorAsync(
            _schoolA.Id,
            offering.Id,
            new AssignCourseInstructorRequest(_teacherA.Id, InstructorRole.Substitute, new(2027, 2, 1), new(2027, 2, 10)));
        var assigned = await _service.AssignInstructorAsync(
            _schoolA.Id,
            offering.Id,
            new AssignCourseInstructorRequest(_teacherA.Id, InstructorRole.Primary, new(2026, 9, 1), null));
        var updated = await _service.UpdateInstructorAsync(
            _schoolA.Id,
            offering.Id,
            assigned.Value!.Id,
            new UpdateCourseInstructorRequest(InstructorRole.CoTeacher, new(2026, 9, 1), new(2027, 1, 15)));
        var removedInstructor = await _service.RemoveInstructorAsync(_schoolA.Id, offering.Id, assigned.Value.Id);

        var enrolled = await _service.EnrollStudentAsync(
            _schoolA.Id, offering.Id, new EnrollStudentRequest(_studentA.Id));
        var duplicateEnroll = await _service.EnrollStudentAsync(
            _schoolA.Id, offering.Id, new EnrollStudentRequest(_studentA.Id));
        var studentsBefore = await _service.GetEnrolledStudentsAsync(_schoolA.Id, offering.Id, 1, 20);
        var unenrolled = await _service.UnenrollStudentAsync(_schoolA.Id, offering.Id, _studentA.Id);
        var studentsAfter = await _service.GetEnrolledStudentsAsync(_schoolA.Id, offering.Id, 1, 20);

        Assert.Multiple(() =>
        {
            Assert.That(outOfTerm.Succeeded, Is.False);
            Assert.That(outOfTerm.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(assigned.Succeeded, Is.True, assigned.Error);
            Assert.That(updated.Succeeded, Is.True, updated.Error);
            Assert.That(removedInstructor.Succeeded, Is.True, removedInstructor.Error);
            Assert.That(enrolled.Succeeded, Is.True, enrolled.Error);
            Assert.That(duplicateEnroll.Succeeded, Is.False);
            Assert.That(duplicateEnroll.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(studentsBefore.Value!.Total, Is.EqualTo(1));
            Assert.That(unenrolled.Succeeded, Is.True, unenrolled.Error);
            Assert.That(studentsAfter.Value!.Total, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task AssignInstructorAsync_WhenScheduleOverlapsAnotherOffering_ReturnsConflictWithDetails()
    {
        var offering1 = (await _service.CreateOfferingAsync(
            _schoolA.Id,
            new CreateCourseOfferingRequest(_activeCourseA.Id, _termA.Id, "Math A", 12, 5))).Value!;
        var offering2 = (await _service.CreateOfferingAsync(
            _schoolA.Id,
            new CreateCourseOfferingRequest(_activeCourseA.Id, _termA.Id, "Math B", 12, 5))).Value!;

        var building = new Building { InstitutionId = _schoolA.Id, Name = "Main" };
        _dbContext.Buildings.Add(building);
        await _dbContext.SaveChangesAsync();

        var room1 = new Room { BuildingId = building.Id, RoomNumber = "101", Capacity = 30 };
        var room2 = new Room { BuildingId = building.Id, RoomNumber = "102", Capacity = 30 };
        _dbContext.Rooms.AddRange(room1, room2);
        await _dbContext.SaveChangesAsync();

        _dbContext.LessonTemplates.AddRange(
            new LessonTemplate { CourseOfferingId = offering1.Id, RoomId = room1.Id, DayOfWeek = 1, StartTime = new(8, 0), EndTime = new(9, 30), IsActive = true },
            new LessonTemplate { CourseOfferingId = offering2.Id, RoomId = room2.Id, DayOfWeek = 1, StartTime = new(9, 0), EndTime = new(10, 30), IsActive = true });
        await _dbContext.SaveChangesAsync();

        var firstAssign = await _service.AssignInstructorAsync(
            _schoolA.Id,
            offering1.Id,
            new AssignCourseInstructorRequest(_teacherA.Id, InstructorRole.Primary));

        var conflictingAssign = await _service.AssignInstructorAsync(
            _schoolA.Id,
            offering2.Id,
            new AssignCourseInstructorRequest(_teacherA.Id, InstructorRole.Primary));

        Assert.Multiple(() =>
        {
            Assert.That(firstAssign.Succeeded, Is.True, firstAssign.Error);
            Assert.That(conflictingAssign.Succeeded, Is.False);
            Assert.That(conflictingAssign.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(conflictingAssign.Conflicts, Has.Count.EqualTo(1));
            Assert.That(conflictingAssign.Conflicts![0].Type, Is.EqualTo(ScheduleConflictType.InstructorDoubleBooking));
        });
    }

    private static Institution CreateInstitution(string name) => new()
    {
        Name = name,
        Type = "HIGH_SCHOOL",
        TimeZoneId = "UTC",
        Status = InstitutionStatus.Active,
        DateCreated = FixedUtcNow.UtcDateTime
    };

    private static User CreateUser(string email, string firstName, string lastName)
    {
        var user = new User
        {
            Email = email,
            PasswordHash = "hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        user.UserInfo = new UserInfo
        {
            UserId = user.Id,
            User = user,
            FirstName = firstName,
            LastName = lastName
        };
        return user;
    }
}
