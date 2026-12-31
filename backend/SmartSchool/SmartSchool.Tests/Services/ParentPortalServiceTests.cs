using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Student;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class ParentPortalServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private ParentPortalService _service = null!;
    private Institution _activeSchoolA = null!;
    private Institution _activeSchoolB = null!;
    private Institution _suspendedSchool = null!;
    private User _parent = null!;
    private User _nonParent = null!;
    private User _childA = null!;
    private User _childB = null!;
    private User _childSuspended = null!;
    private User _expiredChild = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"parent-portal-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _service = new ParentPortalService(_dbContext, new FixedTimeProvider(FixedUtcNow));

        var parentRole = new Role { Name = RoleNames.Parent, IsActive = true };
        var studentRole = new Role { Name = RoleNames.Student, IsActive = true };
        _activeSchoolA = CreateInstitution("School A", InstitutionStatus.Active);
        _activeSchoolB = CreateInstitution("School B", InstitutionStatus.Active);
        _suspendedSchool = CreateInstitution("School C", InstitutionStatus.Suspended);
        _parent = CreateUser("parent@example.com", "Parent", "One");
        _nonParent = CreateUser("student-only@example.com", "No", "Parent");
        _childA = CreateUser("childA@example.com", "Alice", "Adams");
        _childB = CreateUser("childB@example.com", "Bob", "Brown");
        _childSuspended = CreateUser("childS@example.com", "Sam", "Suspended");
        _expiredChild = CreateUser("childE@example.com", "Eve", "Expired");

        _dbContext.Roles.AddRange(parentRole, studentRole);
        _dbContext.Institutions.AddRange(_activeSchoolA, _activeSchoolB, _suspendedSchool);
        _dbContext.Users.AddRange(_parent, _nonParent, _childA, _childB, _childSuspended, _expiredChild);
        await _dbContext.SaveChangesAsync();

        var yearA = new AcademicYear { InstitutionId = _activeSchoolA.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        _dbContext.AcademicYears.Add(yearA);
        await _dbContext.SaveChangesAsync();

        var homeroomA = new Homeroom { AcademicYearId = yearA.Id, Name = "Y-12A", GradeLevel = 12 };
        _dbContext.Homerooms.Add(homeroomA);
        await _dbContext.SaveChangesAsync();

        var today = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);
        _dbContext.RoleAssignments.AddRange(
            new RoleAssignment { UserId = _parent.Id, RoleId = parentRole.Id, InstitutionId = _activeSchoolA.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _parent.Id, RoleId = parentRole.Id, InstitutionId = _activeSchoolB.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _parent.Id, RoleId = parentRole.Id, InstitutionId = _suspendedSchool.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _nonParent.Id, RoleId = studentRole.Id, InstitutionId = _activeSchoolA.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _childA.Id, RoleId = studentRole.Id, InstitutionId = _activeSchoolA.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _childB.Id, RoleId = studentRole.Id, InstitutionId = _activeSchoolB.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _childSuspended.Id, RoleId = studentRole.Id, InstitutionId = _suspendedSchool.Id, ValidFrom = today.AddDays(-10) },
            new RoleAssignment { UserId = _expiredChild.Id, RoleId = studentRole.Id, InstitutionId = _activeSchoolA.Id, ValidFrom = today.AddDays(-10) });

        _dbContext.ParentChildRelations.AddRange(
            new ParentChildRelation { ParentUserId = _parent.Id, ChildUserId = _childA.Id, RelationType = ParentRelationshipType.Father, ValidFrom = today.AddDays(-10) },
            new ParentChildRelation { ParentUserId = _parent.Id, ChildUserId = _childB.Id, RelationType = ParentRelationshipType.Guardian, ValidFrom = today.AddDays(-10) },
            new ParentChildRelation { ParentUserId = _parent.Id, ChildUserId = _childSuspended.Id, RelationType = ParentRelationshipType.Father, ValidFrom = today.AddDays(-10) },
            new ParentChildRelation { ParentUserId = _parent.Id, ChildUserId = _expiredChild.Id, RelationType = ParentRelationshipType.Father, ValidFrom = today.AddDays(-20), ValidTo = today.AddDays(-1) });

        _dbContext.HomeroomAssignments.Add(
            new HomeroomAssignment { HomeroomId = homeroomA.Id, StudentUserId = _childA.Id, AssignedFrom = today.AddDays(-5) });
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task GetMyChildrenAsync_ReturnsActiveChildrenAcrossActiveSchoolsAndForbidsNonParents()
    {
        var childrenResult = await _service.GetMyChildrenAsync(_parent.Id);
        var nonParentResult = await _service.GetMyChildrenAsync(_nonParent.Id);

        Assert.Multiple(() =>
        {
            Assert.That(childrenResult.Succeeded, Is.True, childrenResult.Error);
            Assert.That(childrenResult.Value, Has.Count.EqualTo(2));
            Assert.That(childrenResult.Value![0].StudentId, Is.EqualTo(_childA.Id));
            Assert.That(childrenResult.Value[0].InstitutionId, Is.EqualTo(_activeSchoolA.Id));
            Assert.That(childrenResult.Value[0].Homeroom, Is.EqualTo("Y-12A"));
            Assert.That(childrenResult.Value[0].RelationshipType, Is.EqualTo(ParentRelationshipType.Father));
            Assert.That(childrenResult.Value[1].StudentId, Is.EqualTo(_childB.Id));
            Assert.That(childrenResult.Value[1].InstitutionId, Is.EqualTo(_activeSchoolB.Id));
            Assert.That(childrenResult.Value[1].Homeroom, Is.Null);
            Assert.That(nonParentResult.Succeeded, Is.False);
            Assert.That(nonParentResult.ErrorKind, Is.EqualTo(ResultErrorKind.Forbidden));
        });
    }

    private static Institution CreateInstitution(string name, InstitutionStatus status) => new()
    {
        Name = name,
        Type = "HIGH_SCHOOL",
        TimeZoneId = "UTC",
        Status = status,
        DateCreated = FixedUtcNow.UtcDateTime
    };

    private static User CreateUser(string email, string firstName, string lastName)
    {
        var user = new User { Email = email, PasswordHash = "hash", IsActivated = true, DateCreated = FixedUtcNow.UtcDateTime };
        user.UserInfo = new UserInfo { UserId = user.Id, User = user, FirstName = firstName, LastName = lastName };
        return user;
    }
}
