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

    /// <summary>Returns paginated lesson events for the student in the institution's current semester.</summary>
    [Authorize(Policy = PolicyNames.StudentOrParent)]
    [HttpGet("lessons/events")]
    public async Task<ActionResult<PagedResponse<StudentLessonEventResponse>>> GetLessonEvents(
        Guid institutionId,
        Guid studentId,
        [FromQuery] int page = PaginationDefaults.DefaultPage,
        [FromQuery] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await studentPortalService.GetLessonEventsAsync(
            institutionId,
            callerUserId,
            studentId,
            page,
            limit,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Submits a justification request for a specific lesson event.</summary>
    [Authorize(Policy = PolicyNames.Student)]
    [HttpPost("lessons/events/{eventId:long}/justify")]
    public async Task<ActionResult<SubmitJustificationResponse>> SubmitJustification(
        Guid institutionId,
        Guid studentId,
        long eventId,
        SubmitJustificationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await studentPortalService.SubmitJustificationAsync(
            institutionId,
            callerUserId,
            studentId,
            eventId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Returns paginated published assessment grades for the student.</summary>
    [Authorize(Policy = PolicyNames.StudentOrParent)]
    [HttpGet("grades")]
    public async Task<ActionResult<PagedResponse<StudentGradeResponse>>> GetGrades(
        Guid institutionId,
        Guid studentId,
        [FromQuery] int page = PaginationDefaults.DefaultPage,
        [FromQuery] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await studentPortalService.GetGradesAsync(
            institutionId,
            callerUserId,
            studentId,
            page,
            limit,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Returns calculated final outcomes (including superseded versions) for the student.</summary>
    [Authorize(Policy = PolicyNames.StudentOrParent)]
    [HttpGet("final-outcomes")]
    public async Task<ActionResult<IReadOnlyList<StudentFinalOutcomeResponse>>> GetFinalOutcomes(
        Guid institutionId,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await studentPortalService.GetFinalOutcomesAsync(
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

    /// <summary>Returns the student's weekly schedule in the institution's current active semester.</summary>
    [Authorize(Policy = PolicyNames.StudentOrParent)]
    [HttpGet("schedule")]
    public async Task<ActionResult<IReadOnlyList<StudentScheduleItemResponse>>> GetSchedule(
        Guid institutionId,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await studentPortalService.GetScheduleAsync(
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
