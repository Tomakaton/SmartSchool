using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Facilities;
using SmartSchool.API.Services.Facilities;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Manages physical buildings and rooms within a single institution.
/// </summary>
[Route("api/institutions/{institutionId:guid}/buildings")]
[Authorize(Policy = PolicyNames.InstitutionManager)]
public class BuildingsController(IFacilitiesService facilitiesService) : ApiControllerBase
{
    /// <summary>Returns all buildings and their rooms for the institution.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BuildingResponse>>> GetBuildings(
        Guid institutionId,
        CancellationToken cancellationToken) =>
        Ok(await facilitiesService.GetBuildingsAsync(institutionId, cancellationToken));

    /// <summary>Creates a new building and its optional initial rooms.</summary>
    [HttpPost]
    public async Task<ActionResult<BuildingResponse>> CreateBuilding(
        Guid institutionId,
        CreateBuildingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await facilitiesService.CreateBuildingAsync(institutionId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Updates a building's name and optionally upserts rooms within it.</summary>
    [HttpPut("{buildingId:long}")]
    public async Task<ActionResult> UpdateBuilding(
        Guid institutionId,
        long buildingId,
        UpdateBuildingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await facilitiesService.UpdateBuildingAsync(
            institutionId,
            buildingId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }
}
