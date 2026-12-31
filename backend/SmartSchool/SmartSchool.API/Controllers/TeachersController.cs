using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;
using SmartSchool.API.Services.Teacher;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Classroom operations for teachers: assigned offerings, student rosters, attendance,
/// gradebook assessments, and justification review.
/// </summary>
[Route("api/institutions/{institutionId:guid}/teachers/{teacherId:guid}")]
[Authorize(Policy = PolicyNames.Teacher)]
public class TeachersController(ITeacherOfferingService teacherOfferingService) : ApiControllerBase
{
    /// <summary>Returns the active course offerings assigned to the teacher within the institution.</summary>
    [HttpGet("course-offerings")]
    public async Task<ActionResult<IReadOnlyList<TeacherCourseOfferingResponse>>> GetCourseOfferings(
        Guid institutionId,
        Guid teacherId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        if (callerUserId != teacherId)
        {
            return FailureProblem("Teachers may only access their own course offerings.", ResultErrorKind.Forbidden);
        }

        var result = await teacherOfferingService.GetAssignedOfferingsAsync(
            institutionId,
            teacherId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Returns the active student roster for an assigned course offering.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpGet("course-offerings/{offeringId:guid}/students")]
    public async Task<ActionResult<IReadOnlyList<TeacherOfferingStudentResponse>>> GetOfferingStudents(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken)
    {
        var result = await teacherOfferingService.GetOfferingStudentsAsync(
            institutionId,
            offeringId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }
}
