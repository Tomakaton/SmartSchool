using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Institutions;

public sealed record ProvisionInstitutionCommand(
    string InstitutionName,
    string InstitutionType,
    string? Address,
    string TimeZoneId,
    string AdminEmail,
    string AdminFirstName,
    string AdminLastName,
    string? GovernmentId = null,
    DateOnly? DateOfBirth = null,
    Gender? Gender = null,
    string? PhoneNumber = null);

public sealed record ProvisionedInstitutionResult(
    Guid InstitutionId,
    string Name,
    InstitutionStatus Status,
    Guid InitialAdminUserId);

/// <summary>
/// Atomically provisions an <c>ACTIVE</c> institution, links or creates its initial
/// <c>INSTITUTION_ADMIN</c> user, and sends an activation magic link when the user is unactivated.
/// </summary>
public interface IInstitutionProvisioningService
{
    Task<Result<ProvisionedInstitutionResult>> ProvisionAsync(
        ProvisionInstitutionCommand command,
        CancellationToken cancellationToken = default);
}
