using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;

namespace SmartSchool.API.Services.Teacher;

/// <summary>
/// Manages lesson templates lookup, lazy lesson creation, and attendance event recording
/// for teachers on assigned course offerings.
/// </summary>
public interface ITeacherAttendanceService
{
    Task<Result<IReadOnlyList<TeacherLessonTemplateResponse>>> GetLessonTemplatesAsync(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    Task<Result<EnsureLessonResponse>> EnsureLessonAsync(
        Guid institutionId,
        Guid offeringId,
        EnsureLessonRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<TeacherLessonEventResponse>>> GetLessonEventsAsync(
        Guid institutionId,
        Guid offeringId,
        Guid lessonId,
        CancellationToken cancellationToken = default);

    Task<Result> UpsertLessonEventsAsync(
        Guid institutionId,
        Guid offeringId,
        Guid lessonId,
        UpsertLessonEventsRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteLessonEventAsync(
        Guid institutionId,
        Guid offeringId,
        Guid lessonId,
        long eventId,
        CancellationToken cancellationToken = default);
}
