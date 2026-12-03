namespace SmartSchool.API.Models;

/// <summary>
/// A persisted single-use email token (<c>MAGIC_LINK</c> or <c>PASSWORD_RESET</c>). Only
/// <see cref="TokenHash"/> is stored; the raw token is sent to the user once and consumed or
/// revoked in place.
/// </summary>
public class VerificationToken
{
    public long Id { get; init; }

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;
    
    public required string TokenHash { get; init; }

    public VerificationTokenType TokenType { get; init; }

    public DateTime CreatedAt { get; init; }
    public DateTime ExpiresAt { get; init; }

    /// <summary>When the token was consumed, or <c>null</c> while unused.</summary>
    public DateTime? UsedAt { get; set; }

    /// <summary>When the token was invalidated before use, or <c>null</c> while open.</summary>
    public DateTime? RevokedAt { get; set; }

    /// <summary>
    /// Optimistic concurrency token backed by PostgreSQL's <c>xmin</c> system column so parallel
    /// requests cannot consume the same single-use token twice.
    /// </summary>
    public uint Version { get; private set; }
}

/// <summary>Purpose of a <see cref="VerificationToken"/>.</summary>
public enum VerificationTokenType
{
    MagicLink,
    PasswordReset
}
