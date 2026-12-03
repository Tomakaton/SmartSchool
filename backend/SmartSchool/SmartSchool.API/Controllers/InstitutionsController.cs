using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Services;

namespace SmartSchool.API.Controllers;

/// <summary>Institution-level lookups shared across role surfaces.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class InstitutionsController(IUserIdentityService userIdentityService) : ControllerBase
{
    /// <summary>
    /// Returns the caller's active institution memberships so a client can select an institution.
    /// </summary>
    [HttpGet("me")]
    public async Task<ActionResult<MyInstitutionsResponse>> Me(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            return Problem(
                detail: "Invalid access token.",
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Unauthorized.");
        }

        return Ok(await userIdentityService.GetMyInstitutionsAsync(userId, cancellationToken));
    }
}
