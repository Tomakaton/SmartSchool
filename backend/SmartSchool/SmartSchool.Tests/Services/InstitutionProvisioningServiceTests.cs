using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Options;
using SmartSchool.API.Services.Auth;
using SmartSchool.API.Services.Institutions;
using SmartSchool.API.Services.Users;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class InstitutionProvisioningServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 4, 23, 0, 0, TimeSpan.Zero); // 2026-12-05 01:00 in Asia/Jerusalem (UTC+2)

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
    private ITokenService _tokenService = null!;
    private VerificationTokenService _verificationTokenService = null!;
    private RoleResolutionService _roleResolutionService = null!;
    private RecordingAuthEmailSender _emailSender = null!;
    private FixedTimeProvider _timeProvider = null!;
    private InstitutionProvisioningService _service = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"institution-provisioning-tests-{Guid.NewGuid()}")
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
        _service = new InstitutionProvisioningService(
            _dbContext,
            _verificationTokenService,
            _emailSender,
            _roleResolutionService,
            _timeProvider);

        _dbContext.Roles.Add(new Role
        {
            Id = 1,
            Name = RoleNames.InstitutionAdmin,
            IsActive = true
        });
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _cache.Dispose();
        _dbContext.Dispose();
    }

    [Test]
    public async Task ProvisionAsync_NewAdmin_CreatesActiveInstitutionUnactivatedAdminRoleAndMagicLink()
    {
        var command = new ProvisionInstitutionCommand(
            "  Tel Aviv Academy  ",
            "  HIGH_SCHOOL  ",
            "  123 Rothschild Blvd, Tel Aviv  ",
            "Asia/Jerusalem",
            "  Principal@TAAcademy.EDU  ",
            "  Sarah  ",
            "  Cohen  ",
            "  123456789  ",
            new DateOnly(1982, 3, 15),
            Gender.Female,
            "  +972501234567  ");

        var result = await _service.ProvisionAsync(command);

        var institution = await _dbContext.Institutions.SingleAsync();
        var user = await _dbContext.Users.Include(u => u.UserInfo).SingleAsync();
        var assignment = await _dbContext.RoleAssignments.Include(a => a.Role).SingleAsync();
        var token = await _dbContext.VerificationTokens.SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.InstitutionId, Is.EqualTo(institution.Id));
            Assert.That(result.Value.Name, Is.EqualTo("Tel Aviv Academy"));
            Assert.That(result.Value.Status, Is.EqualTo(InstitutionStatus.Active));
            Assert.That(result.Value.InitialAdminUserId, Is.EqualTo(user.Id));

            Assert.That(institution.Type, Is.EqualTo("HIGH_SCHOOL"));
            Assert.That(institution.Address, Is.EqualTo("123 Rothschild Blvd, Tel Aviv"));
            Assert.That(institution.TimeZoneId, Is.EqualTo("Asia/Jerusalem"));
            Assert.That(institution.DateCreated, Is.EqualTo(FixedUtcNow.UtcDateTime));

            Assert.That(user.Email, Is.EqualTo("principal@taacademy.edu"));
            Assert.That(user.IsActivated, Is.False);
            Assert.That(user.PasswordHash, Is.Empty);
            Assert.That(user.UserInfo, Is.Not.Null);
            Assert.That(user.UserInfo!.FirstName, Is.EqualTo("Sarah"));
            Assert.That(user.UserInfo.LastName, Is.EqualTo("Cohen"));
            Assert.That(user.UserInfo.GovernmentId, Is.EqualTo("123456789"));
            Assert.That(user.UserInfo.DateOfBirth, Is.EqualTo(new DateOnly(1982, 3, 15)));
            Assert.That(user.UserInfo.Gender, Is.EqualTo(Gender.Female));
            Assert.That(user.UserInfo.PhoneNumber, Is.EqualTo("+972501234567"));

            Assert.That(assignment.UserId, Is.EqualTo(user.Id));
            Assert.That(assignment.InstitutionId, Is.EqualTo(institution.Id));
            Assert.That(assignment.Role.Name, Is.EqualTo(RoleNames.InstitutionAdmin));
            Assert.That(assignment.ValidFrom, Is.EqualTo(new DateOnly(2026, 12, 5)));
            Assert.That(assignment.ValidTo, Is.Null);

            Assert.That(token.UserId, Is.EqualTo(user.Id));
            Assert.That(token.TokenType, Is.EqualTo(VerificationTokenType.MagicLink));
            Assert.That(token.ExpiresAt, Is.EqualTo(FixedUtcNow.UtcDateTime.AddHours(24)));

            Assert.That(_emailSender.SentMagicLinks, Has.Count.EqualTo(1));
            Assert.That(_emailSender.SentMagicLinks[0].Email, Is.EqualTo("principal@taacademy.edu"));
            Assert.That(_emailSender.SentMagicLinks[0].ExpiresAt, Is.EqualTo(token.ExpiresAt));
            Assert.That(
                _tokenService.HashRefreshToken(_emailSender.SentMagicLinks[0].Token),
                Is.EqualTo(token.TokenHash));
        });
    }

    [Test]
    public async Task ProvisionAsync_ExistingActivatedAdmin_LinksWithoutOverwritingPasswordOrSendingMagicLink()
    {
        var existingUser = new User
        {
            Email = "existing@taacademy.edu",
            PasswordHash = "existing-argon-or-pbkdf2-hash",
            IsActivated = true,
            DateCreated = FixedUtcNow.UtcDateTime.AddDays(-10)
        };
        var existingProfile = new UserInfo
        {
            UserId = existingUser.Id,
            User = existingUser,
            FirstName = "Original",
            LastName = "Admin"
        };
        _dbContext.AddRange(existingUser, existingProfile);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ProvisionAsync(new ProvisionInstitutionCommand(
            "Second School",
            "HIGH_SCHOOL",
            null,
            "UTC",
            "EXISTING@TAACADEMY.EDU",
            "IgnoredFirst",
            "IgnoredLast"));

        var userCount = await _dbContext.Users.CountAsync();
        var tokenCount = await _dbContext.VerificationTokens.CountAsync();
        var assignment = await _dbContext.RoleAssignments.SingleAsync();
        var storedUser = await _dbContext.Users.Include(u => u.UserInfo).SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.InitialAdminUserId, Is.EqualTo(existingUser.Id));
            Assert.That(userCount, Is.EqualTo(1));
            Assert.That(tokenCount, Is.EqualTo(0));
            Assert.That(_emailSender.SentMagicLinks, Is.Empty);

            Assert.That(storedUser.PasswordHash, Is.EqualTo("existing-argon-or-pbkdf2-hash"));
            Assert.That(storedUser.IsActivated, Is.True);
            Assert.That(storedUser.UserInfo!.FirstName, Is.EqualTo("Original"));
            Assert.That(storedUser.UserInfo.LastName, Is.EqualTo("Admin"));

            Assert.That(assignment.UserId, Is.EqualTo(existingUser.Id));
            Assert.That(assignment.InstitutionId, Is.EqualTo(result.Value.InstitutionId));
            Assert.That(assignment.ValidFrom, Is.EqualTo(new DateOnly(2026, 12, 4)));
        });
    }

    [Test]
    public async Task ProvisionAsync_ExistingUnactivatedUserWithoutProfile_AddsProfileAndReissuesMagicLink()
    {
        var existingUser = new User
        {
            Email = "pending@taacademy.edu",
            PasswordHash = string.Empty,
            IsActivated = false,
            DateCreated = FixedUtcNow.UtcDateTime.AddDays(-2)
        };
        var olderToken = new VerificationToken
        {
            UserId = existingUser.Id,
            User = existingUser,
            TokenHash = "old-hash",
            TokenType = VerificationTokenType.MagicLink,
            CreatedAt = FixedUtcNow.UtcDateTime.AddHours(-12),
            ExpiresAt = FixedUtcNow.UtcDateTime.AddHours(12)
        };
        _dbContext.AddRange(existingUser, olderToken);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ProvisionAsync(new ProvisionInstitutionCommand(
            "Third School",
            "HIGH_SCHOOL",
            null,
            "UTC",
            "pending@taacademy.edu",
            "Noa",
            "Mizrahi"));

        var reloadedOldToken = await _dbContext.VerificationTokens
            .SingleAsync(t => t.Id == olderToken.Id);
        var openTokens = await _dbContext.VerificationTokens
            .Where(t => t.RevokedAt == null && t.UsedAt == null)
            .ToListAsync();
        var profile = await _dbContext.UserInfos.SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(result.Value!.InitialAdminUserId, Is.EqualTo(existingUser.Id));
            Assert.That(reloadedOldToken.RevokedAt, Is.EqualTo(FixedUtcNow.UtcDateTime));
            Assert.That(openTokens, Has.Count.EqualTo(1));
            Assert.That(_emailSender.SentMagicLinks, Has.Count.EqualTo(1));
            Assert.That(profile.FirstName, Is.EqualTo("Noa"));
            Assert.That(profile.LastName, Is.EqualTo("Mizrahi"));
        });
    }

    [TestCase("Mars/Olympus")]
    [TestCase("   ")]
    public async Task ProvisionAsync_WithInvalidTimeZone_ReturnsValidationAndCreatesNothing(string timeZoneId)
    {
        var result = await _service.ProvisionAsync(new ProvisionInstitutionCommand(
            "Tel Aviv Academy",
            "HIGH_SCHOOL",
            null,
            timeZoneId,
            "principal@taacademy.edu",
            "Sarah",
            "Cohen"));

        var institutionCount = await _dbContext.Institutions.CountAsync();
        var userCount = await _dbContext.Users.CountAsync();
        var assignmentCount = await _dbContext.RoleAssignments.CountAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
            Assert.That(institutionCount, Is.Zero);
            Assert.That(userCount, Is.Zero);
            Assert.That(assignmentCount, Is.Zero);
            Assert.That(_emailSender.SentMagicLinks, Is.Empty);
        });
    }

    [Test]
    public void ProvisionAsync_WhenInstitutionAdminRoleMissing_ThrowsInvalidOperationException()
    {
        _dbContext.Roles.RemoveRange(_dbContext.Roles);
        _dbContext.SaveChanges();

        Assert.ThrowsAsync<InvalidOperationException>(() => _service.ProvisionAsync(
            new ProvisionInstitutionCommand(
                "Tel Aviv Academy",
                "HIGH_SCHOOL",
                null,
                "UTC",
                "principal@taacademy.edu",
                "Sarah",
                "Cohen")));
    }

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
