using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Homerooms;
using SmartSchool.API.Services.Homerooms;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Manages administrative homerooms and their student rosters within a single institution.
/// </summary>
[Route("api/institutions/{institutionId:guid}/homerooms")]
[Authorize(Policy = PolicyNames.InstitutionManager)]
public class HomeroomsController(IHomeroomService homeroomService) : ApiControllerBase
{
    /// <summary>Returns homerooms defined for the institution, optionally filtered by academic year.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<HomeroomResponse>>> GetHomerooms(
        Guid institutionId,
        [FromQuery] long? academicYearId = null,
        CancellationToken cancellationToken = default) =>
        Ok(await homeroomService.GetHomeroomsAsync(institutionId, academicYearId, cancellationToken));

    /// <summary>Creates a new homeroom within an academic year.</summary>
    [HttpPost]
    public async Task<ActionResult<HomeroomResponse>> CreateHomeroom(
        Guid institutionId,
        CreateHomeroomRequest request,
        CancellationToken cancellationToken)
    {
        var result = await homeroomService.CreateHomeroomAsync(institutionId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Updates a homeroom's name, room, or assigned homeroom teacher.</summary>
    [HttpPut("{homeroomId:long}")]
    public async Task<ActionResult> UpdateHomeroom(
        Guid institutionId,
        long homeroomId,
        UpdateHomeroomRequest request,
        CancellationToken cancellationToken)
    {
        var result = await homeroomService.UpdateHomeroomAsync(institutionId, homeroomId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Deletes an empty homeroom with no teacher or student assignments.</summary>
    [HttpDelete("{homeroomId:long}")]
    public async Task<ActionResult> DeleteHomeroom(
        Guid institutionId,
        long homeroomId,
        CancellationToken cancellationToken)
    {
        var result = await homeroomService.DeleteHomeroomAsync(institutionId, homeroomId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Assigns an active student to a homeroom.</summary>
    [HttpPost("{homeroomId:long}/students")]
    public async Task<ActionResult<HomeroomStudentAssignmentResponse>> AssignStudent(
        Guid institutionId,
        long homeroomId,
        AssignHomeroomStudentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await homeroomService.AssignStudentAsync(institutionId, homeroomId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Removes a student from a homeroom by ending their active assignment.</summary>
    [HttpDelete("{homeroomId:long}/students/{studentId:guid}")]
    public async Task<ActionResult> RemoveStudent(
        Guid institutionId,
        long homeroomId,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        var result = await homeroomService.RemoveStudentAsync(institutionId, homeroomId, studentId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }
}
