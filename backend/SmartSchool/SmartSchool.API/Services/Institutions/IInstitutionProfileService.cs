using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;

namespace SmartSchool.API.Services.Institutions;

/// <summary>Read-only lookup for an institution's profile and settings.</summary>
public interface IInstitutionProfileService
{
    Task<Result<InstitutionProfileResponse>> GetProfileAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default);
}
