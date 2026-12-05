using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Users;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Controllers;

/// <summary>User membership and personal profile lookups shared across role surfaces.</summary>
[Route("api/[controller]")]
[Authorize]
public class UsersController(IUserIdentityService userIdentityService) : ApiControllerBase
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
        if (!TryGetCurrentUserId(out var callerUserId))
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

    /// <summary>
    /// Returns personal profile details for the specified user. Allowed for the user themself or
    /// an <c>INSTITUTION_MANAGER</c>/<c>INSTITUTION_ADMIN</c> in a shared active institution;
    /// returns 404 otherwise.
    /// </summary>
    [HttpGet("{userId:guid}/info")]
    public async Task<ActionResult<UserInfoResponse>> GetUserInfo(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await userIdentityService.GetUserInfoAsync(
            callerUserId,
            userId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }
}
