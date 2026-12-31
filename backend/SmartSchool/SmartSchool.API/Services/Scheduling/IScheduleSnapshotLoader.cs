using SmartSchool.Domain.Scheduling;

namespace SmartSchool.API.Services.Scheduling;

/// <summary>
/// Loads an institution's active lesson templates, instructor windows, and active enrollments
/// into a pure <see cref="InstitutionScheduleSnapshot"/> for conflict detection.
/// </summary>
public interface IScheduleSnapshotLoader
{
    Task<InstitutionScheduleSnapshot> LoadAsync(
        Guid institutionId,
        DateOnly today,
        CancellationToken cancellationToken = default);
}
