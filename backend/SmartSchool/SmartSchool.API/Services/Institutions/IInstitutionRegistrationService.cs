using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;

namespace SmartSchool.API.Services.Institutions;

/// <summary>
/// Handles public institution onboarding registration submissions.
/// </summary>
public interface IInstitutionRegistrationService
{
    /// <summary>
    /// Validates and persists a new institution registration request in <c>PENDING</c> status.
    /// </summary>
    Task<Result<InstitutionRegistrationRequestResponse>> SubmitRequestAsync(
        SubmitInstitutionRegistrationRequest request,
        CancellationToken cancellationToken = default);
}
