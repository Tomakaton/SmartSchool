using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Users;
using SmartSchool.API.Services;

namespace SmartSchool.API.Controllers;

/// <summary>User membership and personal profile lookups shared across role surfaces.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController(IUserIdentityService userIdentityService) : ControllerBase
{
    /// <summary>
    /// Returns all active institution roles for the specified user. Allowed for the user themself
    /// or an <c>INSTITUTION_MANAGER</c>/<c>INSTITUTION_ADMIN</c> in a shared active institution.
    /// </summary>
    [HttpGet("{userId:guid}/institutions/roles")]
    public async Task<ActionResult<IReadOnlyList<UserInstitutionRoleResponse>>> GetInstitutionRoles(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(userIdClaim, out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await userIdentityService.GetUserInstitutionRolesAsync(
            callerUserId,
            userId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    private ObjectResult FailureProblem(string? detail, ResultErrorKind errorKind)
    {
        var (statusCode, title) = errorKind switch
        {
            ResultErrorKind.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized."),
            ResultErrorKind.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden."),
            ResultErrorKind.NotFound => (StatusCodes.Status404NotFound, "Not found."),
            _ => (StatusCodes.Status422UnprocessableEntity, "Unprocessable entity.")
        };

        return Problem(detail: detail, statusCode: statusCode, title: title);
    }
}
