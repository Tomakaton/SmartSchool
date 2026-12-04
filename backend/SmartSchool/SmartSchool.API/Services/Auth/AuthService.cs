using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Options;

namespace SmartSchool.API.Services.Auth;

/// <summary>
/// Verifies credentials, issues and rotates token pairs, activates provisioned accounts, and
/// handles password changes and recovery.
/// All expected failures are returned as <see cref="Result"/> values rather than exceptions.
/// </summary>
public class AuthService(
    ApplicationDbContext dbContext,
    ITokenService tokenService,
    IVerificationTokenService verificationTokenService,
    IAuthEmailSender emailSender,
    IPasswordHasher<User> passwordHasher,
    IOptions<JwtSettings> jwtSettings,
    TimeProvider? timeProvider = null) : IAuthService
{
    private readonly JwtSettings _jwtSettings = jwtSettings.Value;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<LoginResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await FindUserByEmailAsync(
            request.Identifier,
            asNoTracking: false,
            cancellationToken);

        if (user is null)
        {
            return Result<LoginResponse>.Failure(
                "Invalid email or password.",
                ResultErrorKind.Unauthorized);
        }

        // Provisioned accounts that have not consumed a magic link yet have an empty PasswordHash;
        // surface 403 immediately so the client can direct them to their activation email. Accounts
        // that do hold a password hash verify the password first so wrong-password probes still get 401.
        if (!user.IsActivated && string.IsNullOrEmpty(user.PasswordHash))
        {
            return Result<LoginResponse>.Failure(
                "Account has not been activated.",
                ResultErrorKind.Forbidden);
        }

        var verificationResult = passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            request.Password);

        switch (verificationResult)
        {
            case PasswordVerificationResult.Failed:
                return Result<LoginResponse>.Failure(
                    "Invalid email or password.",
                    ResultErrorKind.Unauthorized);
            case PasswordVerificationResult.SuccessRehashNeeded:
                if (user.IsActivated)
                {
                    user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
                }
                break;
            case PasswordVerificationResult.Success:
                break;
            default:
                return Result<LoginResponse>.Failure(
                    "Invalid login attempt.",
                    ResultErrorKind.Unauthorized);
        }

        if (!user.IsActivated)
        {
            return Result<LoginResponse>.Failure(
                "Account has not been activated.",
                ResultErrorKind.Forbidden);
        }

        var accessToken = tokenService.CreateAccessToken(user);
        var refreshToken = CreateRefreshToken(user);

        dbContext.RefreshTokens.Add(refreshToken.Entity);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<LoginResponse>.Success(new LoginResponse(
            accessToken.Value,
            accessToken.ExpiresAt,
            refreshToken.Token,
            refreshToken.Entity.ExpiresAt));
    }

    /// <inheritdoc />
    public async Task<Result<RefreshTokenResponse>> RefreshTokenAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken);

        var storedToken = await dbContext.RefreshTokens
            .Include(refreshToken => refreshToken.User)
            .FirstOrDefaultAsync(
                refreshToken => refreshToken.TokenHash == tokenHash,
                cancellationToken);

        if (storedToken is null)
        {
            return Result<RefreshTokenResponse>.Failure(
                "Invalid or expired refresh token.",
                ResultErrorKind.Unauthorized);
        }

        // Reuse detection: presenting a token that was already rotated means either the token was
        // stolen or an old copy was replayed. Revoke every active token in this family immediately.
        if (storedToken.ReplacedByTokenId is not null)
        {
            await RevokeFamilyAsync(storedToken.FamilyId, cancellationToken);

            return Result<RefreshTokenResponse>.Failure(
                "Invalid or expired refresh token.",
                ResultErrorKind.Unauthorized);
        }

        if (storedToken.RevokedAt is not null
            || storedToken.ExpiresAt <= DateTime.UtcNow
            || !storedToken.User.IsActivated)
        {
            return Result<RefreshTokenResponse>.Failure(
                "Invalid or expired refresh token.",
                ResultErrorKind.Unauthorized);
        }

        var user = storedToken.User;
        var accessToken = tokenService.CreateAccessToken(user);
        var refreshToken = CreateRefreshToken(user, storedToken.FamilyId);

        // Single-use rotation: revoke the token that was presented and link it to its replacement.
        storedToken.RevokedAt = DateTime.UtcNow;
        storedToken.ReplacedByToken = refreshToken.Entity;

        dbContext.RefreshTokens.Add(refreshToken.Entity);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A concurrent request already rotated or revoked this token; fail closed.
            return Result<RefreshTokenResponse>.Failure(
                "Invalid or expired refresh token.",
                ResultErrorKind.Unauthorized);
        }

        return Result<RefreshTokenResponse>.Success(new RefreshTokenResponse(
            accessToken.Value,
            accessToken.ExpiresAt,
            refreshToken.Token,
            refreshToken.Entity.ExpiresAt));
    }

    /// <inheritdoc />
    public async Task LogoutAsync(
        LogoutRequest request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken);

        var familyId = await dbContext.RefreshTokens
            .AsNoTracking()
            .Where(refreshToken => refreshToken.TokenHash == tokenHash)
            .Select(refreshToken => (Guid?)refreshToken.FamilyId)
            .FirstOrDefaultAsync(cancellationToken);

        if (familyId is null)
        {
            return;
        }

        await RevokeFamilyAsync(familyId.Value, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result> ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);

        if (user is null)
        {
            return Result.Failure("User was not found.", ResultErrorKind.Unauthorized);
        }

        var verificationResult = passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            request.CurrentPassword);

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return Result.Failure("Current password is incorrect.", ResultErrorKind.Unauthorized);
        }

        if (request.NewPassword == request.CurrentPassword)
        {
            return Result.Failure(
                "New password must be different from the current password.",
                ResultErrorKind.Validation);
        }

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        user.RotateSecurityStamp();

        await RevokeActiveRefreshTokensAsync(userId, _timeProvider.GetUtcNow().UtcDateTime, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> ConsumeMagicLinkAsync(
        ConsumeMagicLinkRequest request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = tokenService.HashRefreshToken(request.Token);
        var verificationToken = await dbContext.VerificationTokens
            .Include(token => token.User)
            .FirstOrDefaultAsync(
                token => token.TokenHash == tokenHash && token.TokenType == VerificationTokenType.MagicLink,
                cancellationToken);
        
        

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        if (verificationToken is null
            || verificationToken.UsedAt is not null
            || verificationToken.RevokedAt is not null
            || verificationToken.ExpiresAt <= now
            || verificationToken.User.IsActivated)
        {
            return Result.Failure(
                "Invalid or expired verification token.",
                ResultErrorKind.BadRequest);
        }

        var user = verificationToken.User;
        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        user.IsActivated = true;
        user.RotateSecurityStamp();
        verificationToken.UsedAt = now;

        await RevokeOtherVerificationTokensAsync(
            user.Id,
            verificationToken.Id,
            tokenTypeFilter: null,
            now,
            cancellationToken);
        await RevokeActiveRefreshTokensAsync(user.Id, now, cancellationToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(
                "Invalid or expired verification token.",
                ResultErrorKind.BadRequest);
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await FindUserByEmailAsync(
            request.Identifier,
            asNoTracking: true,
            cancellationToken);

        if (user is null || !user.IsActivated)
        {
            return;
        }

        var issued = await verificationTokenService.IssueAsync(
            user.Id,
            VerificationTokenType.PasswordReset,
            cancellationToken);

        await emailSender.SendPasswordResetAsync(
            user.Email,
            issued.RawToken,
            issued.ExpiresAt,
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = tokenService.HashRefreshToken(request.Token);
        var verificationToken = await dbContext.VerificationTokens
            .Include(token => token.User)
            .FirstOrDefaultAsync(
                token => token.TokenHash == tokenHash && token.TokenType == VerificationTokenType.PasswordReset,
                cancellationToken);

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        if (verificationToken is null
            || verificationToken.UsedAt is not null
            || verificationToken.RevokedAt is not null
            || verificationToken.ExpiresAt <= now
            || !verificationToken.User.IsActivated)
        {
            return Result.Failure(
                "Invalid or expired verification token.",
                ResultErrorKind.BadRequest);
        }

        var user = verificationToken.User;
        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        user.RotateSecurityStamp();
        verificationToken.UsedAt = now;

        await RevokeOtherVerificationTokensAsync(
            user.Id,
            verificationToken.Id,
            VerificationTokenType.PasswordReset,
            now,
            cancellationToken);
        await RevokeActiveRefreshTokensAsync(user.Id, now, cancellationToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(
                "Invalid or expired verification token.",
                ResultErrorKind.BadRequest);
        }

        return Result.Success();
    }

    private Task<User?> FindUserByEmailAsync(
        string identifier,
        bool asNoTracking,
        CancellationToken cancellationToken)
    {
        var email = identifier.Trim().ToLowerInvariant();
        var query = asNoTracking ? dbContext.Users.AsNoTracking() : dbContext.Users.AsQueryable();

        // PostgreSQL stores Email as citext, so direct equality uses IX_Users_Email case-insensitively.
        // EF InMemory does not support citext, so unit tests fall back to ToLower().
        return dbContext.Database.IsNpgsql()
            ? query.FirstOrDefaultAsync(user => user.Email == email, cancellationToken)
            : query.FirstOrDefaultAsync(user => user.Email.ToLower() == email, cancellationToken);
    }

    private async Task RevokeActiveRefreshTokensAsync(
        Guid userId,
        DateTime revokedAt,
        CancellationToken cancellationToken)
    {
        // Revoke every token that has not been revoked yet. This includes expired tokens because
        // the filter only checks RevokedAt.
        var activeRefreshTokens = await dbContext.RefreshTokens
            .Where(refreshToken => refreshToken.UserId == userId && refreshToken.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var refreshToken in activeRefreshTokens)
        {
            refreshToken.RevokedAt = revokedAt;
        }
    }

    private async Task RevokeOtherVerificationTokensAsync(
        Guid userId,
        long consumedTokenId,
        VerificationTokenType? tokenTypeFilter,
        DateTime revokedAt,
        CancellationToken cancellationToken)
    {
        var openTokens = await dbContext.VerificationTokens
            .Where(token =>
                token.UserId == userId
                && token.Id != consumedTokenId
                && token.UsedAt == null
                && token.RevokedAt == null
                && (tokenTypeFilter == null || token.TokenType == tokenTypeFilter))
            .ToListAsync(cancellationToken);

        foreach (var openToken in openTokens)
        {
            openToken.RevokedAt = revokedAt;
        }
    }

    private async Task RevokeFamilyAsync(Guid familyId, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var activeFamilyTokens = await dbContext.RefreshTokens
                .Where(refreshToken => refreshToken.FamilyId == familyId && refreshToken.RevokedAt == null)
                .ToListAsync(cancellationToken);

            if (activeFamilyTokens.Count == 0)
            {
                return;
            }

            var revokedAt = DateTime.UtcNow;

            foreach (var familyToken in activeFamilyTokens)
            {
                familyToken.RevokedAt = revokedAt;
            }

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt == 0)
            {
                // A concurrent refresh/logout modified one of these tokens; detach and re-query once
                // so any newly rotated replacement in the same family is also revoked.
                foreach (var familyToken in activeFamilyTokens)
                {
                    dbContext.Entry(familyToken).State = EntityState.Detached;
                }
            }
        }
    }

    private IssuedRefreshToken CreateRefreshToken(User user, Guid? familyId = null)
    {
        var token = tokenService.CreateRefreshToken();

        var entity = new RefreshToken
        {
            UserId = user.Id,
            FamilyId = familyId ?? Guid.NewGuid(),
            TokenHash = tokenService.HashRefreshToken(token),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays)
        };

        return new IssuedRefreshToken(entity, token);
    }

    private sealed record IssuedRefreshToken(RefreshToken Entity, string Token);
}
