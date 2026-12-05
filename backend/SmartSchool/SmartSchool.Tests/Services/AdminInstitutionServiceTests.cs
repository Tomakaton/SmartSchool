using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Options;
using SmartSchool.API.Services.Admin;
using SmartSchool.API.Services.Auth;
using SmartSchool.API.Services.Institutions;
using SmartSchool.API.Services.Users;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class AdminInstitutionServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static readonly JwtSettings Settings = new()
    {
        Issuer = "SmartSchool.Tests",
        Audience = "SmartSchool.Tests.Client",
        SigningKey = "unit-test-signing-key-that-is-long-enough",
        AccessTokenExpiryMinutes = 15,
        RefreshTokenExpiryDays = 7
    };

    private ApplicationDbContext _dbContext = null!;
    private IMemoryCache _cache = null!;
    private FixedTimeProvider _timeProvider = null!;
    private ITokenService _tokenService = null!;
    private VerificationTokenService _verificationTokenService = null!;
    private RoleResolutionService _roleResolutionService = null!;
    private RecordingAuthEmailSender _emailSender = null!;
    private InstitutionProvisioningService _provisioningService = null!;
    private AdminInstitutionService _service = null!;
    private Role _institutionAdminRole = null!;
    private User _reviewerUser = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"admin-institution-tests-{Guid.NewGuid()}")
                .Options);
        _cache = new MemoryCache(new MemoryCacheOptions());
        _timeProvider = new FixedTimeProvider(FixedUtcNow);
        _tokenService = new TokenService(Options.Create(Settings));
        _verificationTokenService = new VerificationTokenService(
            _dbContext,
            _tokenService,
            _timeProvider);
        _roleResolutionService = new RoleResolutionService(_dbContext, _cache, _timeProvider);
        _emailSender = new RecordingAuthEmailSender();
        _provisioningService = new InstitutionProvisioningService(
            _dbContext,
            _verificationTokenService,
            _emailSender,
            _roleResolutionService,
            _timeProvider);
        _service = new AdminInstitutionService(
            _dbContext,
            _provisioningService,
            _roleResolutionService,
            _timeProvider);

        _institutionAdminRole = new Role
        {
            Id = 1,
            Name = RoleNames.InstitutionAdmin,
            IsActive = true
        };
        _reviewerUser = new User
        {
            Email = "platform-admin@smartschool.local",
            PasswordHash = "hash",
            IsActivated = true
        };
        _dbContext.Roles.Add(_institutionAdminRole);
        _dbContext.Users.Add(_reviewerUser);
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _cache.Dispose();
        _dbContext.Dispose();
    }

    [Test]
    public async Task GetInstitutionsAsync_FiltersByStatusAndPaginates()
    {
        _dbContext.Institutions.AddRange(
            CreateInstitution("Oldest Active", InstitutionStatus.Active, FixedUtcNow.UtcDateTime.AddDays(-3)),
            CreateInstitution("Suspended School", InstitutionStatus.Suspended, FixedUtcNow.UtcDateTime.AddDays(-2)),
            CreateInstitution("Middle Active", InstitutionStatus.Active, FixedUtcNow.UtcDateTime.AddDays(-1)),
            CreateInstitution("Newest Active", InstitutionStatus.Active, FixedUtcNow.UtcDateTime));
        await _dbContext.SaveChangesAsync();

        var filteredPage1 = await _service.GetInstitutionsAsync(InstitutionStatus.Active, page: 1, limit: 2);
        var filteredPage2 = await _service.GetInstitutionsAsync(InstitutionStatus.Active, page: 2, limit: 2);
        var unfiltered = await _service.GetInstitutionsAsync(status: null, page: 0, limit: 500);

        Assert.Multiple(() =>
        {
            Assert.That(filteredPage1.Total, Is.EqualTo(3));
            Assert.That(filteredPage1.Items.Select(i => i.Name), Is.EqualTo(new[] { "Newest Active", "Middle Active" }));
            Assert.That(filteredPage2.Total, Is.EqualTo(3));
            Assert.That(filteredPage2.Items.Select(i => i.Name), Is.EqualTo(new[] { "Oldest Active" }));
            Assert.That(unfiltered.Total, Is.EqualTo(4));
            Assert.That(unfiltered.Items, Has.Count.EqualTo(4));
        });
    }

    [Test]
    public async Task GetInstitutionsAsync_WithIntMaxValuePage_DoesNotOverflowAndReturnsEmptyItems()
    {
        _dbContext.Institutions.Add(CreateInstitution("Central High", InstitutionStatus.Active, FixedUtcNow.UtcDateTime));
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetInstitutionsAsync(null, page: int.MaxValue, limit: 20);

        Assert.Multiple(() =>
        {
            Assert.That(result.Total, Is.EqualTo(1));
            Assert.That(result.Items, Is.Empty);
        });
    }

    [Test]
    public async Task GetRegistrationRequestsAsync_WithUndefinedStatusEnum_ReturnsEmptyWithoutThrowing()
    {
        _dbContext.InstitutionRegistrationRequests.Add(CreateRegistrationRequest(
            "Haifa Science",
            InstitutionRegistrationRequestStatus.Pending,
            FixedUtcNow.UtcDateTime));
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetRegistrationRequestsAsync(
            (InstitutionRegistrationRequestStatus)99,
            page: 1,
            limit: 20);

        Assert.Multiple(() =>
        {
            Assert.That(result.Total, Is.Zero);
            Assert.That(result.Items, Is.Empty);
        });
    }

    [Test]
    public async Task CreateInstitutionAsync_ProvisionsInstitutionAndReturnsCreatedSummary()
    {
        var result = await _service.CreateInstitutionAsync(new CreateInstitutionRequest(
            "Tel Aviv Academy",
            "HIGH_SCHOOL",
            "123 Rothschild Blvd, Tel Aviv",
            "Asia/Jerusalem",
            "principal@taacademy.edu",
            "Sarah",
            "Cohen"));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.Name, Is.EqualTo("Tel Aviv Academy"));
            Assert.That(result.Value.Status, Is.EqualTo(InstitutionStatus.Active));
            Assert.That(result.Value.InitialAdminUserId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(_emailSender.SentMagicLinks, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task GetRegistrationRequestsAsync_FiltersByStatusAndPaginates()
    {
        _dbContext.InstitutionRegistrationRequests.AddRange(
            CreateRegistrationRequest("Pending One", InstitutionRegistrationRequestStatus.Pending, FixedUtcNow.UtcDateTime.AddHours(-2)),
            CreateRegistrationRequest("Approved One", InstitutionRegistrationRequestStatus.Approved, FixedUtcNow.UtcDateTime.AddHours(-1)),
            CreateRegistrationRequest("Pending Two", InstitutionRegistrationRequestStatus.Pending, FixedUtcNow.UtcDateTime));
        await _dbContext.SaveChangesAsync();

        var pending = await _service.GetRegistrationRequestsAsync(
            InstitutionRegistrationRequestStatus.Pending,
            page: 1,
            limit: 1);

        Assert.Multiple(() =>
        {
            Assert.That(pending.Total, Is.EqualTo(2));
            Assert.That(pending.Items, Has.Count.EqualTo(1));
            Assert.That(pending.Items[0].InstitutionName, Is.EqualTo("Pending Two"));
        });
    }

    [Test]
    public async Task ReviewRegistrationRequestAsync_WhenMissing_ReturnsNotFound()
    {
        var result = await _service.ReviewRegistrationRequestAsync(
            Guid.NewGuid(),
            _reviewerUser.Id,
            new ReviewInstitutionRegistrationRequest(RegistrationRequestDecision.Approved));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [TestCase(InstitutionRegistrationRequestStatus.Approved)]
    [TestCase(InstitutionRegistrationRequestStatus.Rejected)]
    public async Task ReviewRegistrationRequestAsync_WhenAlreadyReviewed_ReturnsConflict(
        InstitutionRegistrationRequestStatus existingStatus)
    {
        var existingRequest = CreateRegistrationRequest(
            "Haifa Science",
            existingStatus,
            FixedUtcNow.UtcDateTime.AddDays(-1));
        _dbContext.InstitutionRegistrationRequests.Add(existingRequest);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ReviewRegistrationRequestAsync(
            existingRequest.Id,
            _reviewerUser.Id,
            new ReviewInstitutionRegistrationRequest(RegistrationRequestDecision.Approved));

        var institutionCount = await _dbContext.Institutions.CountAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(institutionCount, Is.Zero);
            Assert.That(_emailSender.SentMagicLinks, Is.Empty);
        });
    }

    [Test]
    public async Task ReviewRegistrationRequestAsync_RejectWithoutReason_ReturnsValidationAndLeavesPending()
    {
        var request = CreateRegistrationRequest(
            "Haifa Science",
            InstitutionRegistrationRequestStatus.Pending,
            FixedUtcNow.UtcDateTime.AddHours(-2));
        _dbContext.InstitutionRegistrationRequests.Add(request);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ReviewRegistrationRequestAsync(
            request.Id,
            _reviewerUser.Id,
            new ReviewInstitutionRegistrationRequest(RegistrationRequestDecision.Rejected, "   "));

        var stored = await _dbContext.InstitutionRegistrationRequests.SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(stored.Status, Is.EqualTo(InstitutionRegistrationRequestStatus.Pending));
            Assert.That(stored.ReviewedAt, Is.Null);
        });
    }

    [Test]
    public async Task ReviewRegistrationRequestAsync_ApproveWithRejectionReason_ReturnsValidationAndLeavesPending()
    {
        var request = CreateRegistrationRequest(
            "Haifa Science",
            InstitutionRegistrationRequestStatus.Pending,
            FixedUtcNow.UtcDateTime.AddHours(-2));
        _dbContext.InstitutionRegistrationRequests.Add(request);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ReviewRegistrationRequestAsync(
            request.Id,
            _reviewerUser.Id,
            new ReviewInstitutionRegistrationRequest(
                RegistrationRequestDecision.Approved,
                "Should not have a rejection reason"));

        var stored = await _dbContext.InstitutionRegistrationRequests.SingleAsync();
        var institutionCount = await _dbContext.Institutions.CountAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(stored.Status, Is.EqualTo(InstitutionRegistrationRequestStatus.Pending));
            Assert.That(institutionCount, Is.Zero);
        });
    }

    [Test]
    public async Task ReviewRegistrationRequestAsync_WhenReviewerDoesNotExist_ReturnsUnauthorizedAndLeavesPending()
    {
        var request = CreateRegistrationRequest(
            "Haifa Science",
            InstitutionRegistrationRequestStatus.Pending,
            FixedUtcNow.UtcDateTime.AddHours(-2));
        _dbContext.InstitutionRegistrationRequests.Add(request);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ReviewRegistrationRequestAsync(
            request.Id,
            Guid.NewGuid(),
            new ReviewInstitutionRegistrationRequest(RegistrationRequestDecision.Approved));

        var stored = await _dbContext.InstitutionRegistrationRequests.SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Unauthorized));
            Assert.That(stored.Status, Is.EqualTo(InstitutionRegistrationRequestStatus.Pending));
        });
    }

    [Test]
    public async Task ReviewRegistrationRequestAsync_WithNullDecision_ReturnsValidation()
    {
        var request = CreateRegistrationRequest(
            "Haifa Science",
            InstitutionRegistrationRequestStatus.Pending,
            FixedUtcNow.UtcDateTime.AddHours(-2));
        _dbContext.InstitutionRegistrationRequests.Add(request);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ReviewRegistrationRequestAsync(
            request.Id,
            _reviewerUser.Id,
            new ReviewInstitutionRegistrationRequest(Decision: null));

        var stored = await _dbContext.InstitutionRegistrationRequests.SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(stored.Status, Is.EqualTo(InstitutionRegistrationRequestStatus.Pending));
        });
    }

    [Test]
    public async Task UpdateInstitutionStatusAsync_WithNullStatus_ReturnsValidation()
    {
        var institution = CreateInstitution("Central High", InstitutionStatus.Active, FixedUtcNow.UtcDateTime);
        _dbContext.Institutions.Add(institution);
        await _dbContext.SaveChangesAsync();

        var result = await _service.UpdateInstitutionStatusAsync(
            institution.Id,
            new UpdateInstitutionStatusRequest(Status: null));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task ReviewRegistrationRequestAsync_RejectWithReason_UpdatesRequestWithoutProvisioning()
    {
        var reviewer = new User
        {
            Email = "admin@smartschool.local",
            PasswordHash = "hash",
            IsActivated = true
        };
        var request = CreateRegistrationRequest(
            "Haifa Science",
            InstitutionRegistrationRequestStatus.Pending,
            FixedUtcNow.UtcDateTime.AddHours(-2));
        _dbContext.AddRange(reviewer, request);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ReviewRegistrationRequestAsync(
            request.Id,
            reviewer.Id,
            new ReviewInstitutionRegistrationRequest(
                RegistrationRequestDecision.Rejected,
                "  Missing accreditation number.  "));

        _dbContext.ChangeTracker.Clear();
        var stored = await _dbContext.InstitutionRegistrationRequests.SingleAsync();
        var institutionCount = await _dbContext.Institutions.CountAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(stored.Status, Is.EqualTo(InstitutionRegistrationRequestStatus.Rejected));
            Assert.That(stored.ReviewedAt, Is.EqualTo(FixedUtcNow.UtcDateTime));
            Assert.That(stored.ReviewedByUserId, Is.EqualTo(reviewer.Id));
            Assert.That(stored.RejectionReason, Is.EqualTo("Missing accreditation number."));
            Assert.That(institutionCount, Is.Zero);
            Assert.That(_emailSender.SentMagicLinks, Is.Empty);
        });
    }

    [Test]
    public async Task ReviewRegistrationRequestAsync_Approve_ProvisionsInstitutionAdminWithPiiAndMagicLink()
    {
        var reviewer = new User
        {
            Email = "admin@smartschool.local",
            PasswordHash = "hash",
            IsActivated = true
        };
        var request = CreateRegistrationRequest(
            "Haifa Science School",
            InstitutionRegistrationRequestStatus.Pending,
            FixedUtcNow.UtcDateTime.AddHours(-4));
        request.Address = "10 Technion Way";
        request.GovernmentId = "987654321";
        request.DateOfBirth = new DateOnly(1979, 9, 12);
        request.Gender = Gender.Male;
        request.PhoneNumber = "+972509876543";
        _dbContext.AddRange(reviewer, request);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ReviewRegistrationRequestAsync(
            request.Id,
            reviewer.Id,
            new ReviewInstitutionRegistrationRequest(RegistrationRequestDecision.Approved));

        _dbContext.ChangeTracker.Clear();
        var storedRequest = await _dbContext.InstitutionRegistrationRequests.SingleAsync();
        var institution = await _dbContext.Institutions.SingleAsync();
        var adminUser = await _dbContext.Users
            .Include(u => u.UserInfo)
            .SingleAsync(u => u.Email == request.ContactEmail);

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(storedRequest.Status, Is.EqualTo(InstitutionRegistrationRequestStatus.Approved));
            Assert.That(storedRequest.ReviewedAt, Is.EqualTo(FixedUtcNow.UtcDateTime));
            Assert.That(storedRequest.ReviewedByUserId, Is.EqualTo(reviewer.Id));
            Assert.That(storedRequest.RejectionReason, Is.Null);

            Assert.That(institution.Name, Is.EqualTo("Haifa Science School"));
            Assert.That(institution.Address, Is.EqualTo("10 Technion Way"));
            Assert.That(institution.Status, Is.EqualTo(InstitutionStatus.Active));

            Assert.That(adminUser.IsActivated, Is.False);
            Assert.That(adminUser.UserInfo, Is.Not.Null);
            Assert.That(adminUser.UserInfo!.GovernmentId, Is.EqualTo("987654321"));
            Assert.That(adminUser.UserInfo.DateOfBirth, Is.EqualTo(new DateOnly(1979, 9, 12)));
            Assert.That(adminUser.UserInfo.Gender, Is.EqualTo(Gender.Male));
            Assert.That(adminUser.UserInfo.PhoneNumber, Is.EqualTo("+972509876543"));

            Assert.That(_emailSender.SentMagicLinks, Has.Count.EqualTo(1));
            Assert.That(_emailSender.SentMagicLinks[0].Email, Is.EqualTo(request.ContactEmail));
        });
    }

    [Test]
    public async Task UpdateInstitutionStatusAsync_WhenMissing_ReturnsNotFound()
    {
        var result = await _service.UpdateInstitutionStatusAsync(
            Guid.NewGuid(),
            new UpdateInstitutionStatusRequest(InstitutionStatus.Suspended));

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
        });
    }

    [Test]
    public async Task UpdateInstitutionStatusAsync_SuspendingEvictsRoleCacheImmediatelyWithoutRotatingSecurityStamp()
    {
        var institution = CreateInstitution("Central High", InstitutionStatus.Active, FixedUtcNow.UtcDateTime);
        var adminUser = new User
        {
            Email = "manager@centralhigh.edu",
            PasswordHash = "hash",
            IsActivated = true
        };
        var originalStamp = adminUser.SecurityStamp;

        _dbContext.AddRange(
            institution,
            adminUser,
            new RoleAssignment
            {
                UserId = adminUser.Id,
                RoleId = _institutionAdminRole.Id,
                InstitutionId = institution.Id,
                ValidFrom = new DateOnly(2026, 9, 1)
            });
        await _dbContext.SaveChangesAsync();

        var rolesBeforeSuspend = await _roleResolutionService.GetActiveInstitutionRolesAsync(
            adminUser.Id,
            institution.Id);

        var suspendResult = await _service.UpdateInstitutionStatusAsync(
            institution.Id,
            new UpdateInstitutionStatusRequest(InstitutionStatus.Suspended));

        var rolesAfterSuspend = await _roleResolutionService.GetActiveInstitutionRolesAsync(
            adminUser.Id,
            institution.Id);

        var reactivateResult = await _service.UpdateInstitutionStatusAsync(
            institution.Id,
            new UpdateInstitutionStatusRequest(InstitutionStatus.Active));

        var rolesAfterReactivate = await _roleResolutionService.GetActiveInstitutionRolesAsync(
            adminUser.Id,
            institution.Id);

        var storedUser = await _dbContext.Users.SingleAsync(u => u.Id == adminUser.Id);
        var storedInstitution = await _dbContext.Institutions.SingleAsync(i => i.Id == institution.Id);

        Assert.Multiple(() =>
        {
            Assert.That(rolesBeforeSuspend, Is.EquivalentTo(new[] { RoleNames.InstitutionAdmin }));
            Assert.That(suspendResult.Succeeded, Is.True, suspendResult.Error);
            Assert.That(rolesAfterSuspend, Is.Empty);
            Assert.That(reactivateResult.Succeeded, Is.True, reactivateResult.Error);
            Assert.That(rolesAfterReactivate, Is.EquivalentTo(new[] { RoleNames.InstitutionAdmin }));
            Assert.That(storedInstitution.Status, Is.EqualTo(InstitutionStatus.Active));
            Assert.That(storedUser.SecurityStamp, Is.EqualTo(originalStamp));
        });
    }

    private static Institution CreateInstitution(string name, InstitutionStatus status, DateTime createdAt) => new()
    {
        Name = name,
        Type = "HIGH_SCHOOL",
        TimeZoneId = "Asia/Jerusalem",
        Status = status,
        DateCreated = createdAt
    };

    private static InstitutionRegistrationRequest CreateRegistrationRequest(
        string institutionName,
        InstitutionRegistrationRequestStatus status,
        DateTime submittedAt) => new()
    {
        InstitutionName = institutionName,
        InstitutionType = "HIGH_SCHOOL",
        TimeZoneId = "Asia/Jerusalem",
        ContactEmail = "principal@haifascience.edu",
        ContactFirstName = "David",
        ContactLastName = "Levi",
        Status = status,
        SubmittedAt = submittedAt
    };

    private sealed class RecordingAuthEmailSender : IAuthEmailSender
    {
        public List<(string Email, string Token, DateTime ExpiresAt)> SentMagicLinks { get; } = [];

        public Task SendMagicLinkAsync(
            string email,
            string token,
            DateTime expiresAt,
            CancellationToken cancellationToken = default)
        {
            SentMagicLinks.Add((email, token, expiresAt));
            return Task.CompletedTask;
        }

        public Task SendPasswordResetAsync(
            string email,
            string token,
            DateTime expiresAt,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
