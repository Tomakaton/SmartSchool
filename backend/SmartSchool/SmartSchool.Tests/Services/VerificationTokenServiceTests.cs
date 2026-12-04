using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Options;
using SmartSchool.API.Services.Auth;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class VerificationTokenServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext _dbContext = null!;
    private ITokenService _tokenService = null!;
    private VerificationTokenService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"verification-token-tests-{Guid.NewGuid()}")
                .Options);
        _tokenService = new TokenService(Options.Create(new JwtSettings
        {
            Issuer = "SmartSchool.Tests",
            Audience = "SmartSchool.Tests.Client",
            SigningKey = "unit-test-signing-key-that-is-long-enough"
        }));
        _service = new VerificationTokenService(
            _dbContext,
            _tokenService,
            new FixedTimeProvider(FixedUtcNow));
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [TestCase(VerificationTokenType.MagicLink, 24)]
    [TestCase(VerificationTokenType.PasswordReset, 1)]
    public async Task IssueAsync_PersistsOnlyHashAndUsesExpectedLifetime(
        VerificationTokenType tokenType,
        int expectedHours)
    {
        var user = await AddUserAsync("student@example.com");

        var issued = await _service.IssueAsync(user.Id, tokenType);

        var stored = await _dbContext.VerificationTokens.SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(issued.RawToken, Is.Not.Empty);
            Assert.That(issued.ExpiresAt, Is.EqualTo(FixedUtcNow.UtcDateTime.AddHours(expectedHours)));
            Assert.That(stored.UserId, Is.EqualTo(user.Id));
            Assert.That(stored.TokenType, Is.EqualTo(tokenType));
            Assert.That(stored.TokenHash, Is.EqualTo(_tokenService.HashRefreshToken(issued.RawToken)));
            Assert.That(stored.TokenHash, Is.Not.EqualTo(issued.RawToken));
            Assert.That(stored.CreatedAt, Is.EqualTo(FixedUtcNow.UtcDateTime));
            Assert.That(stored.ExpiresAt, Is.EqualTo(issued.ExpiresAt));
            Assert.That(stored.UsedAt, Is.Null);
            Assert.That(stored.RevokedAt, Is.Null);
        });
    }

    [Test]
    public async Task IssueAsync_RevokesPriorOpenTokensOfSameTypeWithoutAffectingOtherTypesOrUsers()
    {
        var user = await AddUserAsync("student@example.com");
        var otherUser = await AddUserAsync("other@example.com");

        var firstMagicLink = await _service.IssueAsync(user.Id, VerificationTokenType.MagicLink);
        var passwordReset = await _service.IssueAsync(user.Id, VerificationTokenType.PasswordReset);
        var otherUserMagicLink = await _service.IssueAsync(otherUser.Id, VerificationTokenType.MagicLink);

        var secondMagicLink = await _service.IssueAsync(user.Id, VerificationTokenType.MagicLink);

        var firstMagicEntity = await _dbContext.VerificationTokens.SingleAsync(
            t => t.TokenHash == _tokenService.HashRefreshToken(firstMagicLink.RawToken));
        var secondMagicEntity = await _dbContext.VerificationTokens.SingleAsync(
            t => t.TokenHash == _tokenService.HashRefreshToken(secondMagicLink.RawToken));
        var resetEntity = await _dbContext.VerificationTokens.SingleAsync(
            t => t.TokenHash == _tokenService.HashRefreshToken(passwordReset.RawToken));
        var otherUserEntity = await _dbContext.VerificationTokens.SingleAsync(
            t => t.TokenHash == _tokenService.HashRefreshToken(otherUserMagicLink.RawToken));

        Assert.Multiple(() =>
        {
            Assert.That(firstMagicEntity.RevokedAt, Is.EqualTo(FixedUtcNow.UtcDateTime));
            Assert.That(secondMagicEntity.RevokedAt, Is.Null);
            Assert.That(resetEntity.RevokedAt, Is.Null);
            Assert.That(otherUserEntity.RevokedAt, Is.Null);
        });
    }

    private async Task<User> AddUserAsync(string email)
    {
        var user = new User
        {
            Email = email,
            PasswordHash = string.Empty,
            DateCreated = FixedUtcNow.UtcDateTime
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();
        return user;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
