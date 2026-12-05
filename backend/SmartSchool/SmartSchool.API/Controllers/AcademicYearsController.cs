using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.AcademicCalendar;
using SmartSchool.API.Services.AcademicCalendar;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Manages academic years and their terms within a single institution.
/// </summary>
[Route("api/institutions/{institutionId:guid}/academic-years")]
[Authorize(Policy = PolicyNames.InstitutionManager)]
public class AcademicYearsController(IAcademicCalendarService academicCalendarService) : ApiControllerBase
{
    /// <summary>Returns all academic years defined for the institution.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AcademicYearResponse>>> GetAcademicYears(
        Guid institutionId,
        CancellationToken cancellationToken) =>
        Ok(await academicCalendarService.GetAcademicYearsAsync(institutionId, cancellationToken));

    /// <summary>Creates a new academic year for the institution.</summary>
    [HttpPost]
    public async Task<ActionResult<AcademicYearResponse>> CreateAcademicYear(
        Guid institutionId,
        CreateAcademicYearRequest request,
        CancellationToken cancellationToken)
    {
        var result = await academicCalendarService.CreateAcademicYearAsync(institutionId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Updates an academic year's name, date boundaries, or current flag.</summary>
    [HttpPut("{academicYearId:long}")]
    public async Task<ActionResult> UpdateAcademicYear(
        Guid institutionId,
        long academicYearId,
        UpdateAcademicYearRequest request,
        CancellationToken cancellationToken)
    {
        var result = await academicCalendarService.UpdateAcademicYearAsync(
            institutionId,
            academicYearId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }
}
