using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Scheduling;
using SmartSchool.API.Services.Scheduling;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Manages recurring weekly lesson templates and schedule conflict checks within an institution.
/// </summary>
[Route("api/institutions/{institutionId:guid}/lesson-templates")]
[Authorize(Policy = PolicyNames.InstitutionManager)]
public class LessonTemplatesController(ILessonTemplateService lessonTemplateService) : ApiControllerBase
{
    /// <summary>Returns all active lesson templates for the institution.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LessonTemplateResponse>>> GetLessonTemplates(
        Guid institutionId,
        CancellationToken cancellationToken) =>
        Ok(await lessonTemplateService.GetLessonTemplatesAsync(institutionId, cancellationToken));

    /// <summary>Creates a new lesson template after checking room capacity and schedule conflicts.</summary>
    [HttpPost]
    public async Task<ActionResult<LessonTemplateResponse>> CreateLessonTemplate(
        Guid institutionId,
        CreateLessonTemplateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await lessonTemplateService.CreateLessonTemplateAsync(institutionId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind, result.Conflicts);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Updates an existing lesson template after checking room capacity and schedule conflicts.</summary>
    [HttpPut("{templateId:long}")]
    public async Task<ActionResult> UpdateLessonTemplate(
        Guid institutionId,
        long templateId,
        UpdateLessonTemplateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await lessonTemplateService.UpdateLessonTemplateAsync(
            institutionId,
            templateId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind, result.Conflicts);
        }

        return NoContent();
    }

    /// <summary>Retires a lesson template so future lessons are no longer generated.</summary>
    [HttpDelete("{templateId:long}")]
    public async Task<ActionResult> DeleteLessonTemplate(
        Guid institutionId,
        long templateId,
        CancellationToken cancellationToken)
    {
        var result = await lessonTemplateService.DeleteLessonTemplateAsync(institutionId, templateId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }
}
