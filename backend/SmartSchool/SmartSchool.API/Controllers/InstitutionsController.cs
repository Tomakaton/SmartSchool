using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Services.Institutions;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Controllers;

/// <summary>Institution-level lookups and public onboarding registration.</summary>
[Route("api/[controller]")]
[Authorize]
public class InstitutionsController(
    IUserIdentityService userIdentityService,
    IInstitutionRegistrationService institutionRegistrationService) : ApiControllerBase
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

    /// <summary>
    /// Submits a public onboarding request for a new school or institution.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("requests")]
    public async Task<ActionResult<InstitutionRegistrationRequestResponse>> SubmitRegistrationRequest(
        SubmitInstitutionRegistrationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await institutionRegistrationService.SubmitRequestAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }
}
