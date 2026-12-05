using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Admin;

/// <summary>
/// Platform-admin operations for creating institutions, reviewing onboarding registration
/// requests, and managing institution operational status.
/// </summary>
public interface IAdminInstitutionService
{
    Task<PagedResponse<AdminInstitutionSummaryResponse>> GetInstitutionsAsync(
        InstitutionStatus? status,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<Result<CreateInstitutionResponse>> CreateInstitutionAsync(
        CreateInstitutionRequest request,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<AdminRegistrationRequestSummaryResponse>> GetRegistrationRequestsAsync(
        InstitutionRegistrationRequestStatus? status,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<Result> ReviewRegistrationRequestAsync(
        Guid requestId,
        Guid reviewerUserId,
        ReviewInstitutionRegistrationRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateInstitutionStatusAsync(
        Guid institutionId,
        UpdateInstitutionStatusRequest request,
        CancellationToken cancellationToken = default);
}
