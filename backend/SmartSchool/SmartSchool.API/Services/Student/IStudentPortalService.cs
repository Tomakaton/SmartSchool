using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Student;

namespace SmartSchool.API.Services.Student;

/// <summary>
/// Provides student- and parent-scoped read/justify operations within an active institution.
/// Out-of-scope student IDs always return <see cref="ResultErrorKind.NotFound"/> to prevent probing.
/// </summary>
public interface IStudentPortalService
{
    Task<Result<IReadOnlyList<StudentParentInfoResponse>>> GetParentsInfoAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        CancellationToken cancellationToken = default);

    Task<Result<PagedResponse<StudentLessonEventResponse>>> GetLessonEventsAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<Result<SubmitJustificationResponse>> SubmitJustificationAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        long eventId,
        SubmitJustificationRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<PagedResponse<StudentGradeResponse>>> GetGradesAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<StudentFinalOutcomeResponse>>> GetFinalOutcomesAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<StudentScheduleItemResponse>>> GetScheduleAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        CancellationToken cancellationToken = default);
}
