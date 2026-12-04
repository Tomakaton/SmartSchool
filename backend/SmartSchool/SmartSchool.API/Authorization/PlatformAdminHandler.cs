using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using SmartSchool.API.Models;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Authorization;

/// <summary>
/// Resolves platform-wide <c>PLATFORM_ADMIN</c> assignments from <see cref="IRoleResolutionService"/>.
/// </summary>
public sealed class PlatformAdminHandler(
    IRoleResolutionService roleResolutionService) : AuthorizationHandler<PlatformAdminRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PlatformAdminRequirement requirement)
    {
        var sub = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(sub, out var userId))
        {
            return;
        }

        var cancellationToken = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        var platformRoles = await roleResolutionService.GetActivePlatformRolesAsync(userId, cancellationToken);

        if (platformRoles.Contains(RoleNames.PlatformAdmin))
        {
            context.Succeed(requirement);
        }
    }
}
