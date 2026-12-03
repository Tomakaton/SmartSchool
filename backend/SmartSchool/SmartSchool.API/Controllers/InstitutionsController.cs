using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Services;

namespace SmartSchool.API.Controllers;

/// <summary>Institution-level lookups shared across role surfaces.</summary>
[Route("api/[controller]")]
[Authorize]
public class InstitutionsController(IUserIdentityService userIdentityService) : ApiControllerBase
{
    /// <summary>
    /// Returns the caller's active institution memberships so a client can select an institution.
    /// </summary>
    [HttpGet("me")]
    public async Task<ActionResult<MyInstitutionsResponse>> Me(CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        return Ok(await userIdentityService.GetMyInstitutionsAsync(userId, cancellationToken));
    }
}
