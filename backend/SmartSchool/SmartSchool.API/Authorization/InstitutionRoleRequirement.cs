using Microsoft.AspNetCore.Authorization;

namespace SmartSchool.API.Authorization;

/// <summary>
/// Requires the caller to hold at least one of <see cref="AllowedRoles"/> in the institution
/// identified by the <c>{institutionId}</c> route value.
/// </summary>
public sealed class InstitutionRoleRequirement(params string[] allowedRoles) : IAuthorizationRequirement
{
    public IReadOnlyCollection<string> AllowedRoles { get; } = allowedRoles;
}
