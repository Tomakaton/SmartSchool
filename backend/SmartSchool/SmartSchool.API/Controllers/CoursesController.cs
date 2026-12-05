using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Courses;
using SmartSchool.API.Services.Courses;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Manages the master curriculum course catalog within a single institution.
/// </summary>
[Route("api/institutions/{institutionId:guid}/courses")]
[Authorize(Policy = PolicyNames.InstitutionManager)]
public class CoursesController(ICourseCatalogService courseCatalogService) : ApiControllerBase
{
    /// <summary>Returns all courses defined for the institution.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CourseResponse>>> GetCourses(
        Guid institutionId,
        CancellationToken cancellationToken) =>
        Ok(await courseCatalogService.GetCoursesAsync(institutionId, cancellationToken));

    /// <summary>Adds a new course to the institution's curriculum catalog.</summary>
    [HttpPost]
    public async Task<ActionResult<CourseResponse>> CreateCourse(
        Guid institutionId,
        CreateCourseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await courseCatalogService.CreateCourseAsync(institutionId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Updates course metadata within the institution.</summary>
    [HttpPut("{courseId:guid}")]
    public async Task<ActionResult> UpdateCourse(
        Guid institutionId,
        Guid courseId,
        UpdateCourseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await courseCatalogService.UpdateCourseAsync(
            institutionId,
            courseId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }
}
