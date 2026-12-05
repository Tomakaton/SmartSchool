using SmartSchool.API.Services.Auth;

namespace SmartSchool.Tests.TestHelpers;

internal sealed class RecordingAuthEmailSender : IAuthEmailSender
{
    public List<(string Email, string Token, DateTime ExpiresAt)> SentMagicLinks { get; } = [];
    public List<(string Email, string Token, DateTime ExpiresAt)> SentPasswordResets { get; } = [];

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
        CancellationToken cancellationToken = default)
    {
        SentPasswordResets.Add((email, token, expiresAt));
        return Task.CompletedTask;
    }
}
