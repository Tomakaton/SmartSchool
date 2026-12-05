using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;

namespace SmartSchool.API.Services.Admin;

/// <summary>
/// Platform-admin global user lookup and cross-tenant membership inspection.
/// </summary>
public interface IAdminUserService
{
    Task<PagedResponse<AdminUserSummaryResponse>> GetUsersAsync(
        string? query,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<Result<AdminUserInstitutionsResponse>> GetUserInstitutionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<Result> UpdatePlatformRoleAsync(
        Guid callerUserId,
        Guid targetUserId,
        UpdatePlatformRoleRequest request,
        CancellationToken cancellationToken = default);
}
