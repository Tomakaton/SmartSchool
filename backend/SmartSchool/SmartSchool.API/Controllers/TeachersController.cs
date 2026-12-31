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
public class TeachersController(
    ITeacherOfferingService teacherOfferingService,
    ITeacherAttendanceService teacherAttendanceService,
    ITeacherJustificationService teacherJustificationService,
    ITeacherGradebookService teacherGradebookService) : ApiControllerBase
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

    /// <summary>Returns the active lesson templates defined for the course offering.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpGet("course-offerings/{offeringId:guid}/lessons")]
    public async Task<ActionResult<IReadOnlyList<TeacherLessonTemplateResponse>>> GetLessonTemplates(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken)
    {
        var result = await teacherAttendanceService.GetLessonTemplatesAsync(
            institutionId,
            offeringId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Idempotently ensures a concrete lesson exists for the offering on the given date and slot.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpPost("course-offerings/{offeringId:guid}/lessons/ensure")]
    public async Task<ActionResult<EnsureLessonResponse>> EnsureLesson(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        EnsureLessonRequest request,
        CancellationToken cancellationToken)
    {
        var result = await teacherAttendanceService.EnsureLessonAsync(
            institutionId,
            offeringId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Returns attendance events recorded for a specific lesson instance.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpGet("course-offerings/{offeringId:guid}/lessons/{lessonId:guid}/events")]
    public async Task<ActionResult<IReadOnlyList<TeacherLessonEventResponse>>> GetLessonEvents(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        Guid lessonId,
        CancellationToken cancellationToken)
    {
        var result = await teacherAttendanceService.GetLessonEventsAsync(
            institutionId,
            offeringId,
            lessonId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Idempotently creates or updates attendance events for students in a lesson.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpPost("course-offerings/{offeringId:guid}/lessons/{lessonId:guid}")]
    public async Task<ActionResult> UpsertLessonEvents(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        Guid lessonId,
        UpsertLessonEventsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await teacherAttendanceService.UpsertLessonEventsAsync(
            institutionId,
            offeringId,
            lessonId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Removes a recorded lesson event, returning the student to present.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpDelete("course-offerings/{offeringId:guid}/lessons/{lessonId:guid}/events/{eventId:long}")]
    public async Task<ActionResult> DeleteLessonEvent(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        Guid lessonId,
        long eventId,
        CancellationToken cancellationToken)
    {
        var result = await teacherAttendanceService.DeleteLessonEventAsync(
            institutionId,
            offeringId,
            lessonId,
            eventId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Returns a paginated list of justification requests for a course offering.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpGet("course-offerings/{offeringId:guid}/justification-requests")]
    public async Task<ActionResult<PagedResponse<JustificationRequestSummaryResponse>>> GetJustificationRequests(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        [FromQuery] bool? wasHandled = null,
        [FromQuery] int page = PaginationDefaults.DefaultPage,
        [FromQuery] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        var result = await teacherJustificationService.GetJustificationRequestsAsync(
            institutionId,
            offeringId,
            wasHandled,
            page,
            limit,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Returns full details of a specific justification request.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpGet("course-offerings/{offeringId:guid}/justification-requests/{justificationRequestId:long}")]
    public async Task<ActionResult<JustificationRequestDetailResponse>> GetJustificationRequestDetail(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        long justificationRequestId,
        CancellationToken cancellationToken)
    {
        var result = await teacherJustificationService.GetJustificationRequestDetailAsync(
            institutionId,
            offeringId,
            justificationRequestId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Approves or rejects a student's justification request.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpPut("course-offerings/{offeringId:guid}/justification-requests/{justificationRequestId:long}")]
    public async Task<ActionResult> ReviewJustificationRequest(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        long justificationRequestId,
        ReviewJustificationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await teacherJustificationService.ReviewJustificationRequestAsync(
            institutionId,
            offeringId,
            justificationRequestId,
            callerUserId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Returns all assessments created for a course offering.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpGet("course-offerings/{offeringId:guid}/assessments")]
    public async Task<ActionResult<IReadOnlyList<AssessmentResponse>>> GetAssessments(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken)
    {
        var result = await teacherGradebookService.GetAssessmentsAsync(institutionId, offeringId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Creates a new weighted assessment for a course offering.</summary>
    [Authorize(Policy = PolicyNames.CourseLeadInstructor)]
    [HttpPost("course-offerings/{offeringId:guid}/assessments")]
    public async Task<ActionResult<AssessmentResponse>> CreateAssessment(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        CreateAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await teacherGradebookService.CreateAssessmentAsync(
            institutionId,
            offeringId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Updates an existing assessment's metadata, weight, or max score.</summary>
    [Authorize(Policy = PolicyNames.CourseLeadInstructor)]
    [HttpPut("course-offerings/{offeringId:guid}/assessments/{assessmentId:guid}")]
    public async Task<ActionResult<AssessmentResponse>> UpdateAssessment(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        Guid assessmentId,
        UpdateAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await teacherGradebookService.UpdateAssessmentAsync(
            institutionId,
            offeringId,
            assessmentId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Deletes an unpublished, ungraded assessment.</summary>
    [Authorize(Policy = PolicyNames.CourseLeadInstructor)]
    [HttpDelete("course-offerings/{offeringId:guid}/assessments/{assessmentId:guid}")]
    public async Task<ActionResult> DeleteAssessment(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        Guid assessmentId,
        CancellationToken cancellationToken)
    {
        var result = await teacherGradebookService.DeleteAssessmentAsync(
            institutionId,
            offeringId,
            assessmentId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Returns all recorded student scores for a specific assessment.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpGet("course-offerings/{offeringId:guid}/assessments/{assessmentId:guid}")]
    public async Task<ActionResult<IReadOnlyList<AssessmentStudentGradeResponse>>> GetAssessmentResults(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        Guid assessmentId,
        CancellationToken cancellationToken)
    {
        var result = await teacherGradebookService.GetAssessmentResultsAsync(
            institutionId,
            offeringId,
            assessmentId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Records or updates a student's raw score for an assessment.</summary>
    [Authorize(Policy = PolicyNames.CourseInstructor)]
    [HttpPut("course-offerings/{offeringId:guid}/students/{studentId:guid}/assessments/{assessmentId:guid}")]
    public async Task<ActionResult<RecordAssessmentScoreResponse>> RecordScore(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        Guid studentId,
        Guid assessmentId,
        RecordAssessmentScoreRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await teacherGradebookService.RecordScoreAsync(
            institutionId,
            offeringId,
            studentId,
            assessmentId,
            callerUserId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Publishes or unpublishes an assessment and recalculates versioned final outcomes.</summary>
    [Authorize(Policy = PolicyNames.CourseLeadInstructor)]
    [HttpPut("course-offerings/{offeringId:guid}/assessments/{assessmentId:guid}/publish")]
    public async Task<ActionResult> PublishAssessment(
        Guid institutionId,
        Guid teacherId,
        Guid offeringId,
        Guid assessmentId,
        PublishAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await teacherGradebookService.PublishAssessmentAsync(
            institutionId,
            offeringId,
            assessmentId,
            callerUserId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }
}
