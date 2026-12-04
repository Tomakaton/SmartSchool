namespace SmartSchool.API.Models;

/// <summary>
/// External signup request for onboarding a new school. Reviewed by a platform admin; approval
/// provisions the <see cref="Institution"/> and sends a magic link to the contact user rather
/// than storing a pre-verification password.
/// </summary>
public class InstitutionRegistrationRequest
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public required string InstitutionName { get; set; }
    public required string InstitutionType { get; set; }
    public string? Address { get; set; }
    public required string TimeZoneId { get; set; }

    public required string ContactEmail { get; set; }
    public required string ContactFirstName { get; set; }
    public required string ContactLastName { get; set; }

    public string? GovernmentId { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? PhoneNumber { get; set; }

    public InstitutionRegistrationRequestStatus Status { get; set; } =
        InstitutionRegistrationRequestStatus.Pending;

    public DateTime SubmittedAt { get; init; }
    public DateTime? ReviewedAt { get; set; }

    public Guid? ReviewedByUserId { get; set; }
    public User? ReviewedByUser { get; set; }

    public string? RejectionReason { get; set; }

    /// <summary>
    /// Optimistic concurrency token backed by PostgreSQL's <c>xmin</c> system column so two
    /// admins cannot review the same request concurrently.
    /// </summary>
    public uint Version { get; private set; }
}

/// <summary>Review state of an <see cref="InstitutionRegistrationRequest"/>.</summary>
public enum InstitutionRegistrationRequestStatus
{
    Pending,
    Approved,
    Rejected
}
