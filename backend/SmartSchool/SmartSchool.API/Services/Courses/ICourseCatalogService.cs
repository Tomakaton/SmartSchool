using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Courses;

namespace SmartSchool.API.Services.Courses;

/// <summary>
/// Manages the curriculum course catalog scoped to a single institution.
/// </summary>
public interface ICourseCatalogService
{
    Task<IReadOnlyList<CourseResponse>> GetCoursesAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default);

    Task<Result<CourseResponse>> CreateCourseAsync(
        Guid institutionId,
        CreateCourseRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateCourseAsync(
        Guid institutionId,
        Guid courseId,
        UpdateCourseRequest request,
        CancellationToken cancellationToken = default);
}
