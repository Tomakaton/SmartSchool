using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.People;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Options;
using SmartSchool.API.Services.Auth;
using SmartSchool.API.Services.People;
using SmartSchool.API.Services.Users;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class InstitutionUserServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private MemoryCache _cache = null!;
    private FixedTimeProvider _timeProvider = null!;
    private RoleResolutionService _roleResolutionService = null!;
    private RecordingAuthEmailSender _emailSender = null!;
    private InstitutionUserService _service = null!;
    private Institution _schoolA = null!;
    private Institution _schoolB = null!;

    [SetUp]
    public async Task SetUp()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"institution-user-tests-{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _cache = new MemoryCache(new MemoryCacheOptions());
        _timeProvider = new FixedTimeProvider(FixedUtcNow);
        _roleResolutionService = new RoleResolutionService(_dbContext, _cache, _timeProvider);
        _emailSender = new RecordingAuthEmailSender();
        var tokenService = new TokenService(Options.Create(new JwtSettings
        {
            Issuer = "SmartSchool.Tests",
            Audience = "SmartSchool.Tests.Client",
            SigningKey = "unit-test-signing-key-that-is-at-least-32-bytes-long",
            AccessTokenExpiryMinutes = 15,
            RefreshTokenExpiryDays = 30
        }));
        var verificationTokenService = new VerificationTokenService(_dbContext, tokenService, _timeProvider);
        _service = new InstitutionUserService(
            _dbContext,
            _roleResolutionService,
            verificationTokenService,
            _emailSender,
            _timeProvider);

        foreach (var roleName in RoleNames.All)
        {
            _dbContext.Roles.Add(new Role { Name = roleName, IsActive = true });
        }

        _schoolA = CreateInstitution("School A");
        _schoolB = CreateInstitution("School B");
        _dbContext.Institutions.AddRange(_schoolA, _schoolB);
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _cache.Dispose();
    }

    [Test]
    public async Task LookupUserAsync_MatchesByEmailOrGovernmentId_AndNeverExposesGovernmentId()
    {
        var user = new User
        {
            Email = "john.doe@example.com",
            PasswordHash = "existing-hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        var userInfo = new UserInfo
        {
            UserId = user.Id,
            User = user,
            FirstName = "John",
            LastName = "Doe",
            GovernmentId = "123456789"
        };
        _dbContext.Users.Add(user);
        _dbContext.UserInfos.Add(userInfo);
        await _dbContext.SaveChangesAsync();

        var byEmail = await _service.LookupUserAsync(_schoolA.Id, "  JOHN.DOE@EXAMPLE.COM ");
        var byGovId = await _service.LookupUserAsync(_schoolA.Id, "123456789");
        var missing = await _service.LookupUserAsync(_schoolA.Id, "nobody@example.com");
        var blank = await _service.LookupUserAsync(_schoolA.Id, "   ");

        Assert.Multiple(() =>
        {
            Assert.That(byEmail.Succeeded, Is.True);
            Assert.That(byEmail.Value!.Exists, Is.True);
            Assert.That(byEmail.Value.UserId, Is.EqualTo(user.Id));
            Assert.That(byEmail.Value.FirstName, Is.EqualTo("John"));
            Assert.That(byGovId.Succeeded, Is.True);
            Assert.That(byGovId.Value!.Exists, Is.True);
            Assert.That(byGovId.Value.UserId, Is.EqualTo(user.Id));
            Assert.That(missing.Succeeded, Is.True);
            Assert.That(missing.Value!.Exists, Is.False);
            Assert.That(missing.Value.UserId, Is.Null);
            Assert.That(blank.Succeeded, Is.False);
            Assert.That(blank.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task ProvisionUserAsync_CreatesNewUserLinksExistingPreservesPasswordAndEvictsCache()
    {
        var created = await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("new.student@example.com", "Alice", "Smith", RoleNames.Student, "GOV-1"));

        var existingUser = new User
        {
            Email = "teacher@example.com",
            PasswordHash = "secret-password-hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Users.Add(existingUser);
        _dbContext.UserInfos.Add(new UserInfo
        {
            UserId = existingUser.Id,
            User = existingUser,
            FirstName = "Albert",
            LastName = "Einstein"
        });
        await _dbContext.SaveChangesAsync();

        // Warm role cache before provisioning to confirm eviction happens.
        var cachedBefore = await _roleResolutionService.GetActiveInstitutionRolesAsync(existingUser.Id, _schoolA.Id);

        var linked = await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("TEACHER@EXAMPLE.COM", "Ignored", "Name", RoleNames.Teacher));

        var cachedAfter = await _roleResolutionService.GetActiveInstitutionRolesAsync(existingUser.Id, _schoolA.Id);
        var duplicate = await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("teacher@example.com", "Albert", "Einstein", RoleNames.Teacher));
        var platformAdminAttempt = await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("boss@example.com", "Big", "Boss", RoleNames.PlatformAdmin));

        var persistedExisting = await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == existingUser.Id);
        var persistedCreated = await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == created.Value!.UserId);

        Assert.Multiple(() =>
        {
            Assert.That(created.Succeeded, Is.True, created.Error);
            Assert.That(created.Value!.Status, Is.EqualTo(UserProvisioningStatus.PendingActivation));
            Assert.That(persistedCreated.IsActivated, Is.False);
            Assert.That(cachedBefore, Is.Empty);
            Assert.That(linked.Succeeded, Is.True, linked.Error);
            Assert.That(linked.Value!.Status, Is.EqualTo(UserProvisioningStatus.Linked));
            Assert.That(persistedExisting.PasswordHash, Is.EqualTo("secret-password-hash"));
            Assert.That(persistedExisting.IsActivated, Is.True);
            Assert.That(cachedAfter, Does.Contain(RoleNames.Teacher));
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(duplicate.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(platformAdminAttempt.Succeeded, Is.False);
            Assert.That(platformAdminAttempt.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task ProvisionUsersBatchAsync_ProcessesMixedValidAndInvalidRowsWithoutAborting()
    {
        var existingUser = new User
        {
            Email = "existing@example.com",
            PasswordHash = "hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Users.Add(existingUser);
        _dbContext.UserInfos.Add(new UserInfo
        {
            UserId = existingUser.Id,
            User = existingUser,
            FirstName = "Jane",
            LastName = "Doe"
        });
        await _dbContext.SaveChangesAsync();

        var batchResult = await _service.ProvisionUsersBatchAsync(
            _schoolA.Id,
            new BatchProvisionUsersRequest(
            [
                new ProvisionUserRequest("student1@example.com", "John", "Doe", RoleNames.Student, "111"),
                new ProvisionUserRequest("existing@example.com", "Jane", "Doe", RoleNames.Parent),
                new ProvisionUserRequest("student1@example.com", "John", "Doe", RoleNames.Student),
                new ProvisionUserRequest("bad-admin@example.com", "Bad", "Admin", RoleNames.PlatformAdmin),
                new ProvisionUserRequest("not-an-email", "Bad", "Email", RoleNames.Student)
            ]));

        var studentCount = await _dbContext.RoleAssignments.CountAsync(a => a.InstitutionId == _schoolA.Id);

        Assert.Multiple(() =>
        {
            Assert.That(batchResult.Succeeded, Is.True, batchResult.Error);
            Assert.That(batchResult.Value!.Created, Is.EqualTo(1));
            Assert.That(batchResult.Value.Linked, Is.EqualTo(1));
            Assert.That(batchResult.Value.Failed, Has.Count.EqualTo(3));
            Assert.That(studentCount, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task UpdateUserProfileAsync_UpdatesMemberAndRejectsCrossTenantOrFutureDob()
    {
        var provisioned = (await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("student@example.com", "John", "Doe", RoleNames.Student))).Value!;

        var validUpdate = await _service.UpdateUserProfileAsync(
            _schoolA.Id,
            provisioned.UserId,
            new UpdateInstitutionUserRequest("Jonathan", "Doe", "+972512345678", new(2012, 4, 21), Gender.Male));
        var crossTenant = await _service.UpdateUserProfileAsync(
            _schoolB.Id,
            provisioned.UserId,
            new UpdateInstitutionUserRequest("Hacker", "Name"));
        var futureDob = await _service.UpdateUserProfileAsync(
            _schoolA.Id,
            provisioned.UserId,
            new UpdateInstitutionUserRequest("Jonathan", "Doe", DateOfBirth: new(2027, 1, 1)));

        var info = await _dbContext.UserInfos.AsNoTracking().SingleAsync(i => i.UserId == provisioned.UserId);

        Assert.Multiple(() =>
        {
            Assert.That(validUpdate.Succeeded, Is.True, validUpdate.Error);
            Assert.That(info.FirstName, Is.EqualTo("Jonathan"));
            Assert.That(info.Gender, Is.EqualTo(Gender.Male));
            Assert.That(info.PhoneNumber, Is.EqualTo("+972512345678"));
            Assert.That(crossTenant.Succeeded, Is.False);
            Assert.That(crossTenant.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(futureDob.Succeeded, Is.False);
            Assert.That(futureDob.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task RemoveUserRoleAsync_RevokesImmediatelyPreservesSiblingRolesAndProtectsAdmins()
    {
        var admin = (await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("admin@example.com", "Admin", "One", RoleNames.InstitutionAdmin))).Value!;
        var teacherParent = (await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("tp@example.com", "Taylor", "Smith", RoleNames.Teacher))).Value!;
        await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("tp@example.com", "Taylor", "Smith", RoleNames.Parent));

        var selfRemove = await _service.RemoveUserRoleAsync(
            _schoolA.Id, admin.UserId, admin.UserId, RoleNames.InstitutionAdmin);
        var lastAdminRemove = await _service.RemoveUserRoleAsync(
            _schoolA.Id, teacherParent.UserId, admin.UserId, RoleNames.InstitutionAdmin);

        // Warm role cache before removing Teacher role.
        var rolesBefore = await _roleResolutionService.GetActiveInstitutionRolesAsync(teacherParent.UserId, _schoolA.Id);

        var removeTeacher = await _service.RemoveUserRoleAsync(
            _schoolA.Id, admin.UserId, teacherParent.UserId, RoleNames.Teacher);

        var rolesAfter = await _roleResolutionService.GetActiveInstitutionRolesAsync(teacherParent.UserId, _schoolA.Id);
        var missingRemove = await _service.RemoveUserRoleAsync(
            _schoolA.Id, admin.UserId, teacherParent.UserId, RoleNames.Teacher);

        Assert.Multiple(() =>
        {
            Assert.That(selfRemove.Succeeded, Is.False);
            Assert.That(selfRemove.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(lastAdminRemove.Succeeded, Is.False);
            Assert.That(lastAdminRemove.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(rolesBefore, Does.Contain(RoleNames.Teacher));
            Assert.That(rolesBefore, Does.Contain(RoleNames.Parent));
            Assert.That(removeTeacher.Succeeded, Is.True, removeTeacher.Error);
            Assert.That(rolesAfter, Does.Not.Contain(RoleNames.Teacher));
            Assert.That(rolesAfter, Does.Contain(RoleNames.Parent));
            Assert.That(missingRemove.Succeeded, Is.False);
            Assert.That(missingRemove.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task DirectoryListings_ReturnPaginatedTenantScopedActivePeople()
    {
        await _service.ProvisionUserAsync(
            _schoolA.Id, new ProvisionUserRequest("s1@example.com", "Alice", "Brown", RoleNames.Student));
        await _service.ProvisionUserAsync(
            _schoolA.Id, new ProvisionUserRequest("s2@example.com", "Bob", "Adams", RoleNames.Student));
        await _service.ProvisionUserAsync(
            _schoolB.Id, new ProvisionUserRequest("s3@example.com", "Other", "School", RoleNames.Student));
        await _service.ProvisionUserAsync(
            _schoolA.Id, new ProvisionUserRequest("t1@example.com", "Albert", "Einstein", RoleNames.Teacher));
        await _service.ProvisionUserAsync(
            _schoolA.Id, new ProvisionUserRequest("p1@example.com", "Parent", "One", RoleNames.Parent));

        var studentsPage1 = await _service.GetStudentsAsync(_schoolA.Id, page: 1, limit: 1);
        var teachers = await _service.GetTeachersAsync(_schoolA.Id, page: 1, limit: 20);
        var parents = await _service.GetParentsAsync(_schoolA.Id, page: 1, limit: 20);

        Assert.Multiple(() =>
        {
            Assert.That(studentsPage1.Total, Is.EqualTo(2));
            Assert.That(studentsPage1.Items, Has.Count.EqualTo(1));
            Assert.That(studentsPage1.Items[0].LastName, Is.EqualTo("Adams"));
            Assert.That(teachers.Total, Is.EqualTo(1));
            Assert.That(teachers.Items[0].FirstName, Is.EqualTo("Albert"));
            Assert.That(parents.Total, Is.EqualTo(1));
            Assert.That(parents.Items[0].FirstName, Is.EqualTo("Parent"));
        });
    }

    [Test]
    public async Task SendMagicLinkAsync_IssuesAndRevokesPriorTokensAndRejectsActivatedOrForeignUsers()
    {
        var unactivated = (await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("invite@example.com", "New", "User", RoleNames.Student))).Value!;

        var activated = new User
        {
            Email = "active@example.com",
            PasswordHash = "hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Users.Add(activated);
        _dbContext.UserInfos.Add(new UserInfo { UserId = activated.Id, User = activated, FirstName = "Act", LastName = "User" });
        await _dbContext.SaveChangesAsync();
        await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("active@example.com", "Act", "User", RoleNames.Teacher));

        var firstSend = await _service.SendMagicLinkAsync(_schoolA.Id, unactivated.UserId);
        var secondSend = await _service.SendMagicLinkAsync(_schoolA.Id, unactivated.UserId);
        var activatedAttempt = await _service.SendMagicLinkAsync(_schoolA.Id, activated.Id);
        var crossTenantAttempt = await _service.SendMagicLinkAsync(_schoolB.Id, unactivated.UserId);

        var tokens = await _dbContext.VerificationTokens
            .Where(t => t.UserId == unactivated.UserId)
            .OrderBy(t => t.Id)
            .ToListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(firstSend.Succeeded, Is.True, firstSend.Error);
            Assert.That(secondSend.Succeeded, Is.True, secondSend.Error);
            Assert.That(_emailSender.SentMagicLinks, Has.Count.EqualTo(2));
            Assert.That(tokens, Has.Count.EqualTo(2));
            Assert.That(tokens[0].RevokedAt, Is.Not.Null);
            Assert.That(tokens[1].RevokedAt, Is.Null);
            Assert.That(activatedAttempt.Succeeded, Is.False);
            Assert.That(activatedAttempt.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(crossTenantAttempt.Succeeded, Is.False);
            Assert.That(crossTenantAttempt.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task SendBatchMagicLinksAsync_SendsEligibleDeduplicatesAndCountsFailures()
    {
        var user1 = (await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("u1@example.com", "One", "Student", RoleNames.Student))).Value!;
        var user2 = (await _service.ProvisionUserAsync(
            _schoolB.Id,
            new ProvisionUserRequest("u2@example.com", "Foreign", "Student", RoleNames.Student))).Value!;

        var activeUser = new User
        {
            Email = "already@example.com",
            PasswordHash = "hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Users.Add(activeUser);
        _dbContext.UserInfos.Add(new UserInfo { UserId = activeUser.Id, User = activeUser, FirstName = "Already", LastName = "Active" });
        await _dbContext.SaveChangesAsync();
        await _service.ProvisionUserAsync(
            _schoolA.Id,
            new ProvisionUserRequest("already@example.com", "Already", "Active", RoleNames.Parent));

        var result = await _service.SendBatchMagicLinksAsync(
            _schoolA.Id,
            new BatchMagicLinkRequest([user1.UserId, user1.UserId, user2.UserId, activeUser.Id, Guid.NewGuid()]));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.SentCount, Is.EqualTo(1));
            Assert.That(result.Value.FailedCount, Is.EqualTo(3));
            Assert.That(_emailSender.SentMagicLinks, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task StudentsDirectoryAndRoleRemoval_ReflectAndCascadeHomeroomAssignment()
    {
        var admin = (await _service.ProvisionUserAsync(
            _schoolA.Id, new ProvisionUserRequest("admin@example.com", "Admin", "One", RoleNames.InstitutionAdmin))).Value!;
        var student = (await _service.ProvisionUserAsync(
            _schoolA.Id, new ProvisionUserRequest("stud@example.com", "John", "Doe", RoleNames.Student))).Value!;

        var year = new AcademicYear
        {
            InstitutionId = _schoolA.Id,
            Name = "2026-2027",
            StartDate = new(2026, 9, 1),
            EndDate = new(2027, 6, 30),
            IsCurrent = true
        };
        _dbContext.AcademicYears.Add(year);
        await _dbContext.SaveChangesAsync();

        var homeroom = new Homeroom { AcademicYearId = year.Id, Name = "Y-12A", GradeLevel = 12 };
        _dbContext.Homerooms.Add(homeroom);
        await _dbContext.SaveChangesAsync();

        var yesterday = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime).AddDays(-1);
        _dbContext.HomeroomAssignments.Add(new HomeroomAssignment
        {
            HomeroomId = homeroom.Id,
            StudentUserId = student.UserId,
            AssignedFrom = yesterday
        });
        await _dbContext.SaveChangesAsync();

        var directoryBefore = await _service.GetStudentsAsync(_schoolA.Id, 1, 20);
        var removeRole = await _service.RemoveUserRoleAsync(
            _schoolA.Id, admin.UserId, student.UserId, RoleNames.Student);
        var updatedAssignment = await _dbContext.HomeroomAssignments.SingleAsync(a => a.StudentUserId == student.UserId);

        Assert.Multiple(() =>
        {
            Assert.That(directoryBefore.Items, Has.Count.EqualTo(1));
            Assert.That(directoryBefore.Items[0].Homeroom, Is.EqualTo("Y-12A"));
            Assert.That(removeRole.Succeeded, Is.True, removeRole.Error);
            Assert.That(updatedAssignment.AssignedTo, Is.EqualTo(yesterday));
        });
    }

    [Test]
    public async Task RemoveUserRoleAsync_CascadesToEnrollmentsAndCourseInstructors()
    {
        var admin = (await _service.ProvisionUserAsync(
            _schoolA.Id, new ProvisionUserRequest("admin2@example.com", "Admin", "Two", RoleNames.InstitutionAdmin))).Value!;
        var teacher = (await _service.ProvisionUserAsync(
            _schoolA.Id, new ProvisionUserRequest("teach@example.com", "Albert", "Einstein", RoleNames.Teacher))).Value!;
        var student = (await _service.ProvisionUserAsync(
            _schoolA.Id, new ProvisionUserRequest("stud2@example.com", "Marie", "Curie", RoleNames.Student))).Value!;

        var year = new AcademicYear { InstitutionId = _schoolA.Id, Name = "2026-2027", StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), IsCurrent = true };
        var course = new Course { InstitutionId = _schoolA.Id, Name = "Physics", GradeLevel = 12, DefaultUnits = 5, IsActive = true };
        _dbContext.AcademicYears.Add(year);
        _dbContext.Courses.Add(course);
        await _dbContext.SaveChangesAsync();

        var term = new Term { AcademicYearId = year.Id, Name = "Fall 2026", StartDate = new(2026, 9, 1), EndDate = new(2027, 1, 31), IsActive = true };
        _dbContext.Terms.Add(term);
        await _dbContext.SaveChangesAsync();

        var offering = new CourseOffering { InstitutionId = _schoolA.Id, CourseId = course.Id, TermId = term.Id, Name = "Physics A", GradeLevel = 12, Units = 5 };
        _dbContext.CourseOfferings.Add(offering);
        await _dbContext.SaveChangesAsync();

        var yesterday = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime).AddDays(-1);
        _dbContext.CourseInstructors.Add(new CourseInstructor
        {
            CourseOfferingId = offering.Id,
            InstructorUserId = teacher.UserId,
            InstructorRole = InstructorRole.Primary,
            ValidFrom = yesterday
        });
        _dbContext.Enrollments.Add(new Enrollment
        {
            CourseOfferingId = offering.Id,
            StudentUserId = student.UserId,
            Status = EnrollmentStatus.Active,
            EnrolledFrom = yesterday
        });
        await _dbContext.SaveChangesAsync();

        var removeTeacher = await _service.RemoveUserRoleAsync(_schoolA.Id, admin.UserId, teacher.UserId, RoleNames.Teacher);
        var removeStudent = await _service.RemoveUserRoleAsync(_schoolA.Id, admin.UserId, student.UserId, RoleNames.Student);

        var instructorRow = await _dbContext.CourseInstructors.SingleAsync(i => i.InstructorUserId == teacher.UserId);
        var enrollmentRow = await _dbContext.Enrollments.SingleAsync(e => e.StudentUserId == student.UserId);

        Assert.Multiple(() =>
        {
            Assert.That(removeTeacher.Succeeded, Is.True, removeTeacher.Error);
            Assert.That(removeStudent.Succeeded, Is.True, removeStudent.Error);
            Assert.That(instructorRow.ValidTo, Is.EqualTo(yesterday));
            Assert.That(enrollmentRow.EnrolledTo, Is.EqualTo(yesterday));
            Assert.That(enrollmentRow.Status, Is.EqualTo(EnrollmentStatus.Ended));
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
}
