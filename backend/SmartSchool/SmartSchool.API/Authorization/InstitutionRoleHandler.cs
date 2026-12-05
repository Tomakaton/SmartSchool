using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Authorization;

/// <summary>
/// Resolves tenant-scoped roles from <see cref="IRoleResolutionService"/> using the
/// <c>{institutionId}</c> route parameter and never from token claims.
/// </summary>
public sealed class InstitutionRoleHandler(
    IRoleResolutionService roleResolutionService) : AuthorizationHandler<InstitutionRoleRequirement>
{
    private const string InstitutionIdRouteKey = "institutionId";

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        InstitutionRoleRequirement requirement)
    {
        if (context.Resource is not HttpContext httpContext)
        {
            return;
        }

        var sub = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(sub, out var userId))
        {
            return;
        }

        var routeValue = httpContext.GetRouteValue(InstitutionIdRouteKey)?.ToString();
        if (!Guid.TryParse(routeValue, out var institutionId))
        {
            return;
        }

        var activeRoles = await roleResolutionService.GetActiveInstitutionRolesAsync(
            userId,
            institutionId,
            httpContext.RequestAborted);

        if (requirement.AllowedRoles.Any(activeRoles.Contains))
        {
            context.Succeed(requirement);
        }
    }
}
