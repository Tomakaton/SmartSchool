using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Offerings;
using SmartSchool.API.Services.Offerings;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Manages course offerings, instructor assignments, and student enrollments within a single institution.
/// </summary>
[Route("api/institutions/{institutionId:guid}/course-offerings")]
[Authorize(Policy = PolicyNames.InstitutionManager)]
public class CourseOfferingsController(ICourseOfferingService courseOfferingService) : ApiControllerBase
{
    /// <summary>Returns course offerings and their active instructor assignments, optionally filtered by term.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CourseOfferingResponse>>> GetOfferings(
        Guid institutionId,
        [FromQuery] long? termId = null,
        CancellationToken cancellationToken = default) =>
        Ok(await courseOfferingService.GetOfferingsAsync(institutionId, termId, cancellationToken));

    /// <summary>Creates a new course offering tied to a catalog course and term.</summary>
    [HttpPost]
    public async Task<ActionResult<CourseOfferingResponse>> CreateOffering(
        Guid institutionId,
        CreateCourseOfferingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await courseOfferingService.CreateOfferingAsync(institutionId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Returns all active or scheduled instructors assigned to a course offering.</summary>
    [HttpGet("{offeringId:guid}/instructors")]
    public async Task<ActionResult<IReadOnlyList<CourseInstructorResponse>>> GetInstructors(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken)
    {
        var result = await courseOfferingService.GetInstructorsAsync(institutionId, offeringId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Assigns an instructor to a course offering with optional effective date boundaries.</summary>
    [HttpPost("{offeringId:guid}/instructors")]
    public async Task<ActionResult<CourseInstructorResponse>> AssignInstructor(
        Guid institutionId,
        Guid offeringId,
        AssignCourseInstructorRequest request,
        CancellationToken cancellationToken)
    {
        var result = await courseOfferingService.AssignInstructorAsync(
            institutionId,
            offeringId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind, result.Conflicts);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Updates an instructor assignment's role or effective date window.</summary>
    [HttpPut("{offeringId:guid}/instructors/{assignmentId:long}")]
    public async Task<ActionResult> UpdateInstructor(
        Guid institutionId,
        Guid offeringId,
        long assignmentId,
        UpdateCourseInstructorRequest request,
        CancellationToken cancellationToken)
    {
        var result = await courseOfferingService.UpdateInstructorAsync(
            institutionId,
            offeringId,
            assignmentId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind, result.Conflicts);
        }

        return NoContent();
    }

    /// <summary>Ends an instructor assignment on a course offering.</summary>
    [HttpDelete("{offeringId:guid}/instructors/{assignmentId:long}")]
    public async Task<ActionResult> RemoveInstructor(
        Guid institutionId,
        Guid offeringId,
        long assignmentId,
        CancellationToken cancellationToken)
    {
        var result = await courseOfferingService.RemoveInstructorAsync(
            institutionId,
            offeringId,
            assignmentId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Returns a paginated list of students actively enrolled in a course offering.</summary>
    [HttpGet("{offeringId:guid}/students")]
    public async Task<ActionResult<PagedResponse<OfferingStudentResponse>>> GetEnrolledStudents(
        Guid institutionId,
        Guid offeringId,
        [FromQuery] int page = PaginationDefaults.DefaultPage,
        [FromQuery] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        var result = await courseOfferingService.GetEnrolledStudentsAsync(
            institutionId,
            offeringId,
            page,
            limit,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Enrolls an active student in a course offering.</summary>
    [HttpPost("{offeringId:guid}/students")]
    public async Task<ActionResult<EnrollStudentResponse>> EnrollStudent(
        Guid institutionId,
        Guid offeringId,
        EnrollStudentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await courseOfferingService.EnrollStudentAsync(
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

    /// <summary>Unenrolls a student from a course offering by ending their active enrollment.</summary>
    [HttpDelete("{offeringId:guid}/students/{studentId:guid}")]
    public async Task<ActionResult> UnenrollStudent(
        Guid institutionId,
        Guid offeringId,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        var result = await courseOfferingService.UnenrollStudentAsync(
            institutionId,
            offeringId,
            studentId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }
}
