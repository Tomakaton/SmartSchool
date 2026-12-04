namespace SmartSchool.API.Services.Users;

/// <summary>
/// Resolves a user's currently valid roles from <c>RoleAssignments</c> (and <c>Institution.Status</c>
/// for tenant-scoped queries), backed by a short-lived <c>IMemoryCache</c> with explicit eviction
/// on role or institution-status mutations.
/// </summary>
public interface IRoleResolutionService
{
    /// <summary>
    /// Returns the active role names held by <paramref name="userId"/> in
    /// <paramref name="institutionId"/> today, or an empty set if the institution does not exist
    /// or is not <c>ACTIVE</c>.
    /// </summary>
    Task<IReadOnlySet<string>> GetActiveInstitutionRolesAsync(
        Guid userId,
        Guid institutionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the active platform-wide role names (<c>InstitutionId == null</c>) held by
    /// <paramref name="userId"/> today.
    /// </summary>
    Task<IReadOnlySet<string>> GetActivePlatformRolesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Evicts cached roles for a single user's institution (or platform when
    /// <paramref name="institutionId"/> is <c>null</c>) after a role-assignment write.
    /// </summary>
    void EvictUserRoles(Guid userId, Guid? institutionId);

    /// <summary>
    /// Evicts all cached role entries for an entire institution, for example when its status
    /// changes to <c>SUSPENDED</c> or <c>ARCHIVED</c>.
    /// </summary>
    void EvictInstitution(Guid institutionId);
}
