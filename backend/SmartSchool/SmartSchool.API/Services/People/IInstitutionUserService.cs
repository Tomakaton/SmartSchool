using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.People;

namespace SmartSchool.API.Services.People;

/// <summary>
/// Manages global user lookups, single and batch user provisioning, profile updates,
/// role removals, invitations, and directory listings within a single institution.
/// </summary>
public interface IInstitutionUserService
{
    Task<Result<UserLookupResponse>> LookupUserAsync(
        Guid institutionId,
        string? identifier,
        CancellationToken cancellationToken = default);

    Task<Result<ProvisionUserResponse>> ProvisionUserAsync(
        Guid institutionId,
        ProvisionUserRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<BatchProvisionUsersResponse>> ProvisionUsersBatchAsync(
        Guid institutionId,
        BatchProvisionUsersRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateUserProfileAsync(
        Guid institutionId,
        Guid userId,
        UpdateInstitutionUserRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> RemoveUserRoleAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid targetUserId,
        string roleName,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<InstitutionStudentSummaryResponse>> GetStudentsAsync(
        Guid institutionId,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<InstitutionPersonSummaryResponse>> GetTeachersAsync(
        Guid institutionId,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<InstitutionPersonSummaryResponse>> GetParentsAsync(
        Guid institutionId,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<Result> SendMagicLinkAsync(
        Guid institutionId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<Result<BatchMagicLinkResponse>> SendBatchMagicLinksAsync(
        Guid institutionId,
        BatchMagicLinkRequest request,
        CancellationToken cancellationToken = default);
}
