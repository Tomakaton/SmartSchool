using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Auth;

/// <inheritdoc />
public sealed class VerificationTokenService(
    ApplicationDbContext dbContext,
    ITokenService tokenService,
    TimeProvider timeProvider) : IVerificationTokenService
{
    internal static readonly TimeSpan MagicLinkLifetime = TimeSpan.FromHours(24);
    internal static readonly TimeSpan PasswordResetLifetime = TimeSpan.FromHours(1);

    /// <inheritdoc />
    public async Task<IssuedVerificationToken> IssueAsync(
        Guid userId,
        VerificationTokenType tokenType,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var lifetime = tokenType switch
        {
            VerificationTokenType.MagicLink => MagicLinkLifetime,
            VerificationTokenType.PasswordReset => PasswordResetLifetime,
            _ => throw new ArgumentOutOfRangeException(nameof(tokenType), tokenType, null)
        };
        var expiresAt = now.Add(lifetime);

        var openTokens = await dbContext.VerificationTokens
            .Where(token =>
                token.UserId == userId
                && token.TokenType == tokenType
                && token.UsedAt == null
                && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var openToken in openTokens)
        {
            openToken.RevokedAt = now;
        }

        var rawToken = tokenService.CreateRefreshToken();
        var tokenHash = tokenService.HashRefreshToken(rawToken);

        dbContext.VerificationTokens.Add(new VerificationToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            TokenType = tokenType,
            CreatedAt = now,
            ExpiresAt = expiresAt
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        return new IssuedVerificationToken(rawToken, expiresAt);
    }
}
