namespace SmartSchool.API.Services.Auth;

/// <summary>
/// Dispatches authentication emails (magic-link activation and password recovery). Backed by a
/// logger in development until an SMTP/outbox transport is wired.
/// </summary>
public interface IAuthEmailSender
{
    Task SendMagicLinkAsync(
        string email,
        string token,
        DateTime expiresAt,
        CancellationToken cancellationToken = default);

    Task SendPasswordResetAsync(
        string email,
        string token,
        DateTime expiresAt,
        CancellationToken cancellationToken = default);
}
