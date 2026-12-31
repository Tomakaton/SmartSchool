using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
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
