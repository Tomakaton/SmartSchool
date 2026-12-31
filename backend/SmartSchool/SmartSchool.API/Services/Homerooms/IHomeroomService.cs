using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Homerooms;

namespace SmartSchool.API.Services.Homerooms;

/// <summary>
/// Manages administrative homerooms and student homeroom rosters within an institution.
/// </summary>
public interface IHomeroomService
{
    Task<IReadOnlyList<HomeroomResponse>> GetHomeroomsAsync(
        Guid institutionId,
        long? academicYearId,
        CancellationToken cancellationToken = default);

    Task<Result<HomeroomResponse>> CreateHomeroomAsync(
        Guid institutionId,
        CreateHomeroomRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateHomeroomAsync(
        Guid institutionId,
        long homeroomId,
        UpdateHomeroomRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteHomeroomAsync(
        Guid institutionId,
        long homeroomId,
        CancellationToken cancellationToken = default);

    Task<Result<HomeroomStudentAssignmentResponse>> AssignStudentAsync(
        Guid institutionId,
        long homeroomId,
        AssignHomeroomStudentRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> RemoveStudentAsync(
        Guid institutionId,
        long homeroomId,
        Guid studentId,
        CancellationToken cancellationToken = default);
}
