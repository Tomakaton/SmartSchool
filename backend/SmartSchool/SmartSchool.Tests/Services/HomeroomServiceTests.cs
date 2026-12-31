using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Homerooms;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Homerooms;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class HomeroomServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private FixedTimeProvider _timeProvider = null!;
    private HomeroomService _service = null!;
    private Institution _schoolA = null!;
    private Institution _schoolB = null!;
    private AcademicYear _yearA = null!;
    private AcademicYear _yearB = null!;
    private Room _roomA = null!;
    private User _teacherA = null!;
    private User _studentA = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"homeroom-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _timeProvider = new FixedTimeProvider(FixedUtcNow);
        _service = new HomeroomService(_dbContext, _timeProvider);

        var teacherRole = new Role { Name = RoleNames.Teacher, IsActive = true };
        var studentRole = new Role { Name = RoleNames.Student, IsActive = true };
        _schoolA = CreateInstitution("School A");
        _schoolB = CreateInstitution("School B");
        _dbContext.Roles.AddRange(teacherRole, studentRole);
        _dbContext.Institutions.AddRange(_schoolA, _schoolB);
        await _dbContext.SaveChangesAsync();

        _yearA = new AcademicYear
        {
            InstitutionId = _schoolA.Id,
            Name = "2026-2027",
            StartDate = new(2026, 9, 1),
            EndDate = new(2027, 6, 30),
            IsCurrent = true
        };
        _yearB = new AcademicYear
        {
            InstitutionId = _schoolB.Id,
            Name = "2026-2027",
            StartDate = new(2026, 9, 1),
            EndDate = new(2027, 6, 30),
            IsCurrent = true
        };
        var buildingA = new Building { InstitutionId = _schoolA.Id, Name = "Main" };
        _dbContext.AcademicYears.AddRange(_yearA, _yearB);
        _dbContext.Buildings.Add(buildingA);
        await _dbContext.SaveChangesAsync();

        _roomA = new Room { BuildingId = buildingA.Id, RoomNumber = "101", Capacity = 30 };
        _teacherA = CreateUser("teacher@example.com");
        _studentA = CreateUser("student@example.com");
        _dbContext.Rooms.Add(_roomA);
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
    public async Task CreateUpdateAndDeleteHomeroom_EnforcesTenantGuardsDuplicatesAndDeleteRules()
    {
        var created = await _service.CreateHomeroomAsync(
            _schoolA.Id,
            new CreateHomeroomRequest("12-A", 12, _yearA.Id, _roomA.Id, _teacherA.Id));
        var duplicate = await _service.CreateHomeroomAsync(
            _schoolA.Id,
            new CreateHomeroomRequest("12-A", 12, _yearA.Id));
        var crossTenantYear = await _service.CreateHomeroomAsync(
            _schoolA.Id,
            new CreateHomeroomRequest("12-B", 12, _yearB.Id));

        var deleteWithTeacher = await _service.DeleteHomeroomAsync(_schoolA.Id, created.Value!.Id);

        var clearTeacherAndRoom = await _service.UpdateHomeroomAsync(
            _schoolA.Id,
            created.Value.Id,
            new UpdateHomeroomRequest("12-A Renamed", RoomId: null, HomeroomTeacherId: null));

        var deleteWhenEmpty = await _service.DeleteHomeroomAsync(_schoolA.Id, created.Value.Id);

        Assert.Multiple(() =>
        {
            Assert.That(created.Succeeded, Is.True, created.Error);
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(duplicate.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(crossTenantYear.Succeeded, Is.False);
            Assert.That(crossTenantYear.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(deleteWithTeacher.Succeeded, Is.False);
            Assert.That(deleteWithTeacher.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(clearTeacherAndRoom.Succeeded, Is.True, clearTeacherAndRoom.Error);
            Assert.That(deleteWhenEmpty.Succeeded, Is.True, deleteWhenEmpty.Error);
        });
    }

    [Test]
    public async Task AssignAndRemoveStudent_EnforcesOneActiveHomeroomPerYearAndBlocksDelete()
    {
        var hr1 = (await _service.CreateHomeroomAsync(
            _schoolA.Id, new CreateHomeroomRequest("12-A", 12, _yearA.Id))).Value!;
        var hr2 = (await _service.CreateHomeroomAsync(
            _schoolA.Id, new CreateHomeroomRequest("12-B", 12, _yearA.Id))).Value!;

        var firstAssign = await _service.AssignStudentAsync(
            _schoolA.Id, hr1.Id, new AssignHomeroomStudentRequest(_studentA.Id));
        var secondYearConflict = await _service.AssignStudentAsync(
            _schoolA.Id, hr2.Id, new AssignHomeroomStudentRequest(_studentA.Id));
        var deleteWithStudent = await _service.DeleteHomeroomAsync(_schoolA.Id, hr1.Id);
        var removed = await _service.RemoveStudentAsync(_schoolA.Id, hr1.Id, _studentA.Id);
        var reassignToHr2 = await _service.AssignStudentAsync(
            _schoolA.Id, hr2.Id, new AssignHomeroomStudentRequest(_studentA.Id));

        Assert.Multiple(() =>
        {
            Assert.That(firstAssign.Succeeded, Is.True, firstAssign.Error);
            Assert.That(secondYearConflict.Succeeded, Is.False);
            Assert.That(secondYearConflict.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(deleteWithStudent.Succeeded, Is.False);
            Assert.That(deleteWithStudent.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(removed.Succeeded, Is.True, removed.Error);
            Assert.That(reassignToHr2.Succeeded, Is.True, reassignToHr2.Error);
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

    private static User CreateUser(string email) => new()
    {
        Email = email,
        PasswordHash = "hash",
        IsActivated = true,
        DateCreated = FixedUtcNow.UtcDateTime
    };
}
