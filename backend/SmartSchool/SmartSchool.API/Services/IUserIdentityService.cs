using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;

namespace SmartSchool.API.Services;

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
}
