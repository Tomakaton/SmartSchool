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
        CancellationToken cancellationToken = default)
    {
        if (environment.IsDevelopment())
        {
            logger.LogInformation(
                "Development magic-link token for {Email} (expires {ExpiresAt:O}): {Token}",
                email,
                expiresAt,
                token);
        }
        else
        {
            logger.LogWarning(
                "Email delivery is not configured; magic-link token for {Email} (expires {ExpiresAt:O}) was not dispatched.",
                email,
                expiresAt);
        }

        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(
        string email,
        string token,
        DateTime expiresAt,
        CancellationToken cancellationToken = default)
    {
        if (environment.IsDevelopment())
        {
            logger.LogInformation(
                "Development password-reset token for {Email} (expires {ExpiresAt:O}): {Token}",
                email,
                expiresAt,
                token);
        }
        else
        {
            logger.LogWarning(
                "Email delivery is not configured; password-reset token for {Email} (expires {ExpiresAt:O}) was not dispatched.",
                email,
                expiresAt);
        }

        return Task.CompletedTask;
    }
}
