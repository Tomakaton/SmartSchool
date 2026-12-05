namespace SmartSchool.API.Services.Auth;

/// <inheritdoc />
public sealed class LoggingAuthEmailSender(
    ILogger<LoggingAuthEmailSender> logger,
    IHostEnvironment environment) : IAuthEmailSender
{
    public Task SendMagicLinkAsync(
        string email,
        string token,
        DateTime expiresAt,
        CancellationToken cancellationToken = default) =>
        LogTokenDispatch("magic-link", email, token, expiresAt);

    public Task SendPasswordResetAsync(
        string email,
        string token,
        DateTime expiresAt,
        CancellationToken cancellationToken = default) =>
        LogTokenDispatch("password-reset", email, token, expiresAt);

    private Task LogTokenDispatch(
        string tokenKind,
        string email,
        string token,
        DateTime expiresAt)
    {
        if (environment.IsDevelopment())
        {
            logger.LogInformation(
                "Development {TokenKind} token for {Email} (expires {ExpiresAt:O}): {Token}",
                tokenKind,
                email,
                expiresAt,
                token);
        }
        else
        {
            logger.LogWarning(
                "Email delivery is not configured; {TokenKind} token for {Email} (expires {ExpiresAt:O}) was not dispatched.",
                tokenKind,
                email,
                expiresAt);
        }

        return Task.CompletedTask;
    }
}
