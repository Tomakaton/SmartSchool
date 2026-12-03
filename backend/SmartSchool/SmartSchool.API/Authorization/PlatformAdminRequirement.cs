using Microsoft.AspNetCore.Authorization;

namespace SmartSchool.API.Authorization;

/// <summary>
/// Requires the caller to hold an active platform-wide <c>PLATFORM_ADMIN</c> role assignment
/// (<c>InstitutionId == null</c>).
/// </summary>
public sealed class PlatformAdminRequirement : IAuthorizationRequirement;
