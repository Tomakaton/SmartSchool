using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Scheduling;

namespace SmartSchool.API.Services.Scheduling;

/// <summary>
/// Manages weekly lesson templates with room-capacity and schedule-conflict validation.
/// </summary>
public interface ILessonTemplateService
{
    Task<IReadOnlyList<LessonTemplateResponse>> GetLessonTemplatesAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default);

    Task<Result<LessonTemplateResponse>> CreateLessonTemplateAsync(
        Guid institutionId,
        CreateLessonTemplateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateLessonTemplateAsync(
        Guid institutionId,
        long templateId,
        UpdateLessonTemplateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteLessonTemplateAsync(
        Guid institutionId,
        long templateId,
        CancellationToken cancellationToken = default);
}
