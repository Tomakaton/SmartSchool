using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.AcademicCalendar;
using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Courses;
using SmartSchool.API.Contracts.Facilities;
using SmartSchool.API.Contracts.Homerooms;
using SmartSchool.API.Contracts.Offerings;
using SmartSchool.API.Contracts.People;
using SmartSchool.API.Contracts.Scheduling;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Options;
using SmartSchool.API.Services.AcademicCalendar;
using SmartSchool.API.Services.Auth;
using SmartSchool.API.Services.Courses;
using SmartSchool.API.Services.Facilities;
using SmartSchool.API.Services.Homerooms;
using SmartSchool.API.Services.Offerings;
using SmartSchool.API.Services.People;
using SmartSchool.API.Services.Scheduling;
using SmartSchool.API.Services.Users;
using SmartSchool.Domain.Scheduling;
using SmartSchool.Tests.TestHelpers;

namespace SmartSchool.Tests.Workflows;

/// <summary>
/// End-to-end Phase 3 (M3) vertical-slice acceptance test covering user provisioning (single + batch),
/// magic-link activation, parent-student links, homeroom rosters, course offerings, instructor/student
/// assignments, schedule conflict detection (all 3 types + instructor conflict + room capacity guard),
/// and role-removal temporal cascades while preserving sibling roles.
/// </summary>
[TestFixture]
public class Phase3PeopleAndSchedulingFlowTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private ServiceProvider _serviceProvider = null!;
    private RecordingAuthEmailSender _emailSender = null!;

    [SetUp]
    public void SetUp()
    {
        var dbName = $"phase3-e2e-flow-{Guid.NewGuid()}";
        _emailSender = new RecordingAuthEmailSender();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));
        services.AddSingleton<IAuthEmailSender>(_emailSender);
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(dbName));

        services.AddSingleton(Options.Create(new JwtSettings
        {
            Issuer = "SmartSchool.Tests",
            Audience = "SmartSchool.Tests.Client",
            SigningKey = "unit-test-signing-key-that-is-at-least-32-bytes-long",
            AccessTokenExpiryMinutes = 15,
            RefreshTokenExpiryDays = 30
        }));

        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IVerificationTokenService, VerificationTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IRoleResolutionService, RoleResolutionService>();
        services.AddScoped<IAcademicCalendarService, AcademicCalendarService>();
        services.AddScoped<IFacilitiesService, FacilitiesService>();
        services.AddScoped<ICourseCatalogService, CourseCatalogService>();
        services.AddScoped<IInstitutionUserService, InstitutionUserService>();
        services.AddScoped<IStudentParentService, StudentParentService>();
        services.AddScoped<IHomeroomService, HomeroomService>();
        services.AddScoped<ICourseOfferingService, CourseOfferingService>();
        services.AddScoped<IScheduleSnapshotLoader, ScheduleSnapshotLoader>();
        services.AddScoped<ILessonTemplateService, LessonTemplateService>();
        services.AddScoped<IAuthorizationHandler, InstitutionRoleHandler>();
        services.AddScoped<IAuthorizationHandler, CourseInstructorHandler>();
        services.AddAuthorizationBuilder().AddSmartSchoolAuthorizationPolicies();

        _serviceProvider = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown() => _serviceProvider.Dispose();

    [Test]
    public async Task FullPhase3Workflow_ProvisionScheduleDetectConflictsAndCascadeRoleRemoval()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var calendar = scope.ServiceProvider.GetRequiredService<IAcademicCalendarService>();
        var facilities = scope.ServiceProvider.GetRequiredService<IFacilitiesService>();
        var courses = scope.ServiceProvider.GetRequiredService<ICourseCatalogService>();
        var people = scope.ServiceProvider.GetRequiredService<IInstitutionUserService>();
        var parents = scope.ServiceProvider.GetRequiredService<IStudentParentService>();
        var homerooms = scope.ServiceProvider.GetRequiredService<IHomeroomService>();
        var offerings = scope.ServiceProvider.GetRequiredService<ICourseOfferingService>();
        var templates = scope.ServiceProvider.GetRequiredService<ILessonTemplateService>();
        var roleResolution = scope.ServiceProvider.GetRequiredService<IRoleResolutionService>();

        // 1. Seed roles + institution + setup entities.
        foreach (var roleName in RoleNames.All)
        {
            db.Roles.Add(new Role { Name = roleName, IsActive = true });
        }

        var school = new Institution
        {
            Name = "Central High School",
            Type = "HIGH_SCHOOL",
            TimeZoneId = "UTC",
            Status = InstitutionStatus.Active,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        db.Institutions.Add(school);
        await db.SaveChangesAsync();

        var year = (await calendar.CreateAcademicYearAsync(
            school.Id, new CreateAcademicYearRequest("2026-2027", new(2026, 9, 1), new(2027, 6, 30), IsCurrent: true))).Value!;
        var term = (await calendar.CreateTermAsync(
            school.Id, year.Id, new CreateTermRequest("Fall 2026", new(2026, 9, 1), new(2027, 1, 31), IsActive: true))).Value!;
        var building = (await facilities.CreateBuildingAsync(
            school.Id, new CreateBuildingRequest("Main Building", [new CreateRoomItemRequest("101", 30), new CreateRoomItemRequest("102", 30)]))).Value!;
        var room101 = building.Rooms.Single(r => r.RoomNumber == "101");
        var room102 = building.Rooms.Single(r => r.RoomNumber == "102");
        var mathCourse = (await courses.CreateCourseAsync(
            school.Id, new CreateCourseRequest("Mathematics", 12, 5))).Value!;
        var physicsCourse = (await courses.CreateCourseAsync(
            school.Id, new CreateCourseRequest("Physics", 12, 5))).Value!;

        // 2. Provision admin, teacher (also parent), students, and parent (single + batch).
        var admin = (await people.ProvisionUserAsync(
            school.Id, new ProvisionUserRequest("admin@school.edu", "Ada", "Admin", RoleNames.InstitutionAdmin))).Value!;
        var teacher = (await people.ProvisionUserAsync(
            school.Id, new ProvisionUserRequest("albert@school.edu", "Albert", "Einstein", RoleNames.Teacher, "GOV-T1"))).Value!;
        await people.ProvisionUserAsync(
            school.Id, new ProvisionUserRequest("albert@school.edu", "Albert", "Einstein", RoleNames.Parent));

        var batchResult = await people.ProvisionUsersBatchAsync(
            school.Id,
            new BatchProvisionUsersRequest(
            [
                new ProvisionUserRequest("student1@school.edu", "John", "Doe", RoleNames.Student, "GOV-S1"),
                new ProvisionUserRequest("student2@school.edu", "Jane", "Roe", RoleNames.Student, "GOV-S2"),
                new ProvisionUserRequest("parent1@school.edu", "Mary", "Doe", RoleNames.Parent)
            ]));

        var lookupStudent1 = (await people.LookupUserAsync(school.Id, "GOV-S1")).Value!;
        var lookupStudent2 = (await people.LookupUserAsync(school.Id, "student2@school.edu")).Value!;
        var lookupParent1 = (await people.LookupUserAsync(school.Id, "parent1@school.edu")).Value!;

        // Send magic links + activate teacher via magic link.
        var sendTeacherLink = await people.SendMagicLinkAsync(school.Id, teacher.UserId);
        var teacherToken = _emailSender.SentMagicLinks.Single(m => m.Email == "albert@school.edu").Token;
        var consumeResult = await auth.ConsumeMagicLinkAsync(new ConsumeMagicLinkRequest(teacherToken, "StrongPassword123!"));

        var batchLinks = await people.SendBatchMagicLinksAsync(
            school.Id,
            new BatchMagicLinkRequest([lookupStudent1.UserId!.Value, lookupStudent2.UserId!.Value, teacher.UserId]));

        // 3. Link parent to student1.
        var parentLink = await parents.LinkParentAsync(
            school.Id,
            lookupStudent1.UserId.Value,
            new LinkStudentParentRequest(lookupParent1.UserId!.Value, ParentRelationshipType.Mother));

        // 4. Create homeroom, assign student1, verify directory reflects homeroom.
        var homeroom = (await homerooms.CreateHomeroomAsync(
            school.Id,
            new CreateHomeroomRequest("12-A", 12, year.Id, room101.Id, teacher.UserId))).Value!;
        await homerooms.AssignStudentAsync(
            school.Id, homeroom.Id, new AssignHomeroomStudentRequest(lookupStudent1.UserId.Value));
        var studentsDir = await people.GetStudentsAsync(school.Id, 1, 20);

        // 5. Create two offerings, assign teacher to both, enroll both students in both.
        var mathOffering = (await offerings.CreateOfferingAsync(
            school.Id, new CreateCourseOfferingRequest(mathCourse.Id, term.Id, "Math - A", 12, 5))).Value!;
        var physicsOffering = (await offerings.CreateOfferingAsync(
            school.Id, new CreateCourseOfferingRequest(physicsCourse.Id, term.Id, "Physics - A", 12, 5))).Value!;

        await offerings.AssignInstructorAsync(
            school.Id, mathOffering.Id, new AssignCourseInstructorRequest(teacher.UserId, InstructorRole.Primary));
        await offerings.AssignInstructorAsync(
            school.Id, physicsOffering.Id, new AssignCourseInstructorRequest(teacher.UserId, InstructorRole.Primary));

        await offerings.EnrollStudentAsync(school.Id, mathOffering.Id, new EnrollStudentRequest(lookupStudent1.UserId.Value));
        await offerings.EnrollStudentAsync(school.Id, mathOffering.Id, new EnrollStudentRequest(lookupStudent2.UserId.Value));
        await offerings.EnrollStudentAsync(school.Id, physicsOffering.Id, new EnrollStudentRequest(lookupStudent1.UserId.Value));
        await offerings.EnrollStudentAsync(school.Id, physicsOffering.Id, new EnrollStudentRequest(lookupStudent2.UserId.Value));

        // 6. Schedule Math in Room 101 Mon 08:00-09:30, then attempt conflicting Physics slot -> all 3 conflicts!
        var mathSlot = await templates.CreateLessonTemplateAsync(
            school.Id, new CreateLessonTemplateRequest(mathOffering.Id, room101.Id, 1, new(8, 0), new(9, 30)));
        var tripleConflict = await templates.CreateLessonTemplateAsync(
            school.Id, new CreateLessonTemplateRequest(physicsOffering.Id, room101.Id, 1, new(8, 30), new(10, 0)));

        // 7. Room capacity reduction below active class size (2) -> 409 Conflict.
        var capacityReductionConflict = await facilities.UpdateBuildingAsync(
            school.Id,
            building.Id,
            new UpdateBuildingRequest("Main Building", [new UpsertRoomItemRequest(room101.Id, "101", 1)]));

        // Schedule a third offering at overlapping time in room102, then try assigning teacher -> 409 Instructor conflict!
        var thirdOffering = (await offerings.CreateOfferingAsync(
            school.Id, new CreateCourseOfferingRequest(physicsCourse.Id, term.Id, "Physics - B", 12, 5))).Value!;
        var thirdSlot = await templates.CreateLessonTemplateAsync(
            school.Id, new CreateLessonTemplateRequest(thirdOffering.Id, room102.Id, 1, new(8, 30), new(10, 0)));
        var instructorConflict = await offerings.AssignInstructorAsync(
            school.Id, thirdOffering.Id, new AssignCourseInstructorRequest(teacher.UserId, InstructorRole.Primary));

        // 8. Remove TEACHER from albert (should keep PARENT) and STUDENT from student1 -> verify cascades.
        var removeTeacher = await people.RemoveUserRoleAsync(school.Id, admin.UserId, teacher.UserId, RoleNames.Teacher);
        var removeStudent1 = await people.RemoveUserRoleAsync(school.Id, admin.UserId, lookupStudent1.UserId.Value, RoleNames.Student);

        var albertRemainingRoles = await roleResolution.GetActiveInstitutionRolesAsync(teacher.UserId, school.Id);
        var remainingHomeroomAssignments = await db.HomeroomAssignments
            .CountAsync(a => a.StudentUserId == lookupStudent1.UserId.Value && a.AssignedTo == null);
        var remainingStudent1Enrollments = await db.Enrollments
            .CountAsync(e => e.StudentUserId == lookupStudent1.UserId.Value && e.Status == EnrollmentStatus.Active && e.EnrolledTo == null);
        var remainingAlbertInstructors = await db.CourseInstructors
            .CountAsync(i => i.InstructorUserId == teacher.UserId && i.ValidTo == null);

        Assert.Multiple(() =>
        {
            Assert.That(batchResult.Value!.Created, Is.EqualTo(3));
            Assert.That(sendTeacherLink.Succeeded, Is.True, sendTeacherLink.Error);
            Assert.That(consumeResult.Succeeded, Is.True, consumeResult.Error);
            Assert.That(batchLinks.Value!.SentCount, Is.EqualTo(2));
            Assert.That(batchLinks.Value.FailedCount, Is.EqualTo(1));
            Assert.That(parentLink.Succeeded, Is.True, parentLink.Error);
            Assert.That(studentsDir.Items.Single(s => s.Id == lookupStudent1.UserId.Value).Homeroom, Is.EqualTo("12-A"));
            Assert.That(mathSlot.Succeeded, Is.True, mathSlot.Error);
            Assert.That(tripleConflict.Succeeded, Is.False);
            Assert.That(tripleConflict.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(tripleConflict.Conflicts!.Select(c => c.Type), Is.EquivalentTo(new[]
            {
                ScheduleConflictType.RoomDoubleBooking,
                ScheduleConflictType.InstructorDoubleBooking,
                ScheduleConflictType.StudentDoubleBooking
            }));
            Assert.That(capacityReductionConflict.Succeeded, Is.False);
            Assert.That(capacityReductionConflict.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(thirdSlot.Succeeded, Is.True, thirdSlot.Error);
            Assert.That(instructorConflict.Succeeded, Is.False);
            Assert.That(instructorConflict.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(instructorConflict.Conflicts![0].Type, Is.EqualTo(ScheduleConflictType.InstructorDoubleBooking));
            Assert.That(removeTeacher.Succeeded, Is.True, removeTeacher.Error);
            Assert.That(removeStudent1.Succeeded, Is.True, removeStudent1.Error);
            Assert.That(albertRemainingRoles, Is.EquivalentTo(new[] { RoleNames.Parent }));
            Assert.That(remainingHomeroomAssignments, Is.EqualTo(0));
            Assert.That(remainingStudent1Enrollments, Is.EqualTo(0));
            Assert.That(remainingAlbertInstructors, Is.EqualTo(0));
        });
    }
}
