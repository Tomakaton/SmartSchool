using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;

namespace SmartSchool.API.Services.Auth;

/// <summary>
/// Handles credential verification, token issuance and rotation, and password changes.
/// Expected failures are returned as failed <see cref="Result"/> values, not exceptions.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Verifies the supplied credentials and issues a new access/refresh token pair.
    /// </summary>
    /// <returns>
    /// A failed result with a generic error when the email or password is invalid. The message is
    /// intentionally identical in both cases so callers cannot probe which emails are registered.
    /// </returns>
    Task<Result<LoginResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exchanges a valid refresh token for a new token pair, revoking the presented token and
    /// recording the replacement.
    /// </summary>
    /// <returns>A failed result when the token is unknown, already revoked, or expired.</returns>
    Task<Result<RefreshTokenResponse>> RefreshTokenAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes the presented refresh token's family, ending all sessions derived from that login.
    /// Idempotent: unknown or already-revoked tokens complete without error.
    /// </summary>
    Task LogoutAsync(
        LogoutRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes account activation using a single-use <c>MAGIC_LINK</c> token, sets the initial
    /// password, and revokes any other open verification or refresh tokens for that user.
    /// </summary>
    Task<Result> ConsumeMagicLinkAsync(
        ConsumeMagicLinkRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts password recovery for an active account by issuing a <c>PASSWORD_RESET</c> token.
    /// Always completes without revealing whether the identifier exists or is activated.
    /// </summary>
    Task ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes password recovery using a single-use <c>PASSWORD_RESET</c> token, rotates the
    /// security stamp, and revokes all active sessions and other open reset tokens.
    /// </summary>
    Task<Result> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes the user's password and revokes all of their non-revoked refresh tokens.
    /// </summary>
    /// <returns>
    /// A failed result when the user does not exist or <c>CurrentPassword</c> is incorrect.
    /// </returns>
    Task<Result> ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default);
}
