using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Student;
using SmartSchool.API.Services.Student;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Student and parent read-and-justify portal endpoints within an institution.
/// </summary>
[Route("api/institutions/{institutionId:guid}/students/{studentId:guid}")]
[Authorize]
public class StudentsController(IStudentPortalService studentPortalService) : ApiControllerBase
{
    /// <summary>Returns contact and identification details for parents/guardians linked to the student.</summary>
    [Authorize(Policy = PolicyNames.Student)]
    [HttpGet("parents/info")]
    public async Task<ActionResult<IReadOnlyList<StudentParentInfoResponse>>> GetParentsInfo(
        Guid institutionId,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await studentPortalService.GetParentsInfoAsync(
            institutionId,
            callerUserId,
            studentId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }
}
