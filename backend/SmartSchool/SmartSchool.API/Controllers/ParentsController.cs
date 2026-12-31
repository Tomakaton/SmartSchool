using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Student;
using SmartSchool.API.Services.Student;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Cross-institution parent discovery endpoints.
/// </summary>
[Route("api/parents")]
[Authorize]
public class ParentsController(IParentPortalService parentPortalService) : ApiControllerBase
{
    /// <summary>
    /// Returns the children linked to the calling parent across active institutions so a client
    /// can resolve both institution and student IDs.
    /// </summary>
    [HttpGet("me/children")]
    public async Task<ActionResult<IReadOnlyList<ParentChildSummaryResponse>>> GetMyChildren(
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await parentPortalService.GetMyChildrenAsync(callerUserId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }
}
