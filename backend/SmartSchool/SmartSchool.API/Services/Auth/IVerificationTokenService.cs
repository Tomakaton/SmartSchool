using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Auth;

public sealed record IssuedVerificationToken(string RawToken, DateTime ExpiresAt);

/// <summary>
/// Issues single-use verification tokens (<c>MAGIC_LINK</c> and <c>PASSWORD_RESET</c>), revoking
/// any outstanding open tokens of the same type for that user and persisting only the SHA-256 hash.
/// </summary>
public interface IVerificationTokenService
{
    Task<IssuedVerificationToken> IssueAsync(
        Guid userId,
        VerificationTokenType tokenType,
        CancellationToken cancellationToken = default);
}
