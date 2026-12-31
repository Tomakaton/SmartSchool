using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.People;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.People;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class StudentParentServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private FixedTimeProvider _timeProvider = null!;
    private StudentParentService _service = null!;
    private Institution _schoolA = null!;
    private Institution _schoolB = null!;
    private User _student = null!;
    private User _parent = null!;
    private User _foreignParent = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"student-parent-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _timeProvider = new FixedTimeProvider(FixedUtcNow);
        _service = new StudentParentService(_dbContext, _timeProvider);

        var studentRole = new Role { Name = RoleNames.Student, IsActive = true };
        var parentRole = new Role { Name = RoleNames.Parent, IsActive = true };
        _schoolA = CreateInstitution("School A");
        _schoolB = CreateInstitution("School B");
        _student = CreateUser("student@example.com");
        _parent = CreateUser("parent@example.com");
        _foreignParent = CreateUser("foreign-parent@example.com");

        _dbContext.Roles.AddRange(studentRole, parentRole);
        _dbContext.Institutions.AddRange(_schoolA, _schoolB);
        _dbContext.Users.AddRange(_student, _parent, _foreignParent);
        await _dbContext.SaveChangesAsync();

        var yesterday = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime).AddDays(-1);
        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = _student.Id, RoleId = studentRole.Id, InstitutionId = _schoolA.Id, ValidFrom = yesterday },
            new RoleAssignment { UserId = _parent.Id, RoleId = parentRole.Id, InstitutionId = _schoolA.Id, ValidFrom = yesterday },
            new RoleAssignment { UserId = _foreignParent.Id, RoleId = parentRole.Id, InstitutionId = _schoolB.Id, ValidFrom = yesterday });
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task LinkParentAsync_ValidatesRolesTenantDuplicatesAndSelfLink()
    {
        var selfLink = await _service.LinkParentAsync(
            _schoolA.Id,
            _student.Id,
            new LinkStudentParentRequest(_student.Id, ParentRelationshipType.Guardian));

        var foreignParent = await _service.LinkParentAsync(
            _schoolA.Id,
            _student.Id,
            new LinkStudentParentRequest(_foreignParent.Id, ParentRelationshipType.Mother));

        var linked = await _service.LinkParentAsync(
            _schoolA.Id,
            _student.Id,
            new LinkStudentParentRequest(_parent.Id, ParentRelationshipType.Father));

        var duplicate = await _service.LinkParentAsync(
            _schoolA.Id,
            _student.Id,
            new LinkStudentParentRequest(_parent.Id, ParentRelationshipType.Guardian));

        Assert.Multiple(() =>
        {
            Assert.That(selfLink.Succeeded, Is.False);
            Assert.That(selfLink.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(foreignParent.Succeeded, Is.False);
            Assert.That(foreignParent.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(linked.Succeeded, Is.True, linked.Error);
            Assert.That(linked.Value!.RelationshipType, Is.EqualTo(ParentRelationshipType.Father));
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(duplicate.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
        });
    }

    [Test]
    public async Task UnlinkParentAsync_EndsHistoricalLinkTemporallyAndAllowsRelinking()
    {
        var yesterday = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime).AddDays(-1);
        _dbContext.ParentChildRelations.Add(new ParentChildRelation
        {
            ParentUserId = _parent.Id,
            ChildUserId = _student.Id,
            RelationType = ParentRelationshipType.Father,
            ValidFrom = yesterday
        });
        await _dbContext.SaveChangesAsync();

        var unlinked = await _service.UnlinkParentAsync(_schoolA.Id, _student.Id, _parent.Id);
        var unlinkAgain = await _service.UnlinkParentAsync(_schoolA.Id, _student.Id, _parent.Id);
        var relinked = await _service.LinkParentAsync(
            _schoolA.Id,
            _student.Id,
            new LinkStudentParentRequest(_parent.Id, ParentRelationshipType.Guardian));

        var rows = await _dbContext.ParentChildRelations
            .OrderBy(r => r.Id)
            .ToListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(unlinked.Succeeded, Is.True, unlinked.Error);
            Assert.That(unlinkAgain.Succeeded, Is.False);
            Assert.That(unlinkAgain.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(relinked.Succeeded, Is.True, relinked.Error);
            Assert.That(rows, Has.Count.EqualTo(2));
            Assert.That(rows[0].ValidTo, Is.EqualTo(yesterday));
            Assert.That(rows[1].ValidTo, Is.Null);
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
