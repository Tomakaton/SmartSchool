using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Facilities;

namespace SmartSchool.API.Services.Facilities;

/// <summary>
/// Manages physical buildings and rooms scoped to a single institution.
/// </summary>
public interface IFacilitiesService
{
    Task<IReadOnlyList<BuildingResponse>> GetBuildingsAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default);

    Task<Result<BuildingResponse>> CreateBuildingAsync(
        Guid institutionId,
        CreateBuildingRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateBuildingAsync(
        Guid institutionId,
        long buildingId,
        UpdateBuildingRequest request,
        CancellationToken cancellationToken = default);
}
