using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Contracts.Users;

namespace SmartSchool.API.Services.Users;

/// <summary>
/// Read-only identity and membership lookups shared across role surfaces.
/// </summary>
public interface IUserIdentityService
{
    /// <summary>
    /// Returns basic identity details for the authenticated user, including profile names when
    /// present.
    /// </summary>
    Task<Result<CurrentUserResponse>> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the caller's currently valid role memberships across <c>ACTIVE</c> institutions.
    /// </summary>
    Task<MyInstitutionsResponse> GetMyInstitutionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all active institution roles for <paramref name="targetUserId"/> when the caller
    /// is the target user or holds <c>INSTITUTION_MANAGER</c>/<c>INSTITUTION_ADMIN</c> in an
    /// active institution the target user belongs to.
    /// </summary>
    Task<Result<IReadOnlyList<UserInstitutionRoleResponse>>> GetUserInstitutionRolesAsync(
        Guid callerUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns personal profile details for <paramref name="targetUserId"/> when the caller is
    /// the target user or holds <c>INSTITUTION_MANAGER</c>/<c>INSTITUTION_ADMIN</c> in an active
    /// institution the target user belongs to; returns <c>NotFound</c> otherwise so user IDs
    /// cannot be probed.
    /// </summary>
    Task<Result<UserInfoResponse>> GetUserInfoAsync(
        Guid callerUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default);
}
