using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Offerings;

namespace SmartSchool.API.Services.Offerings;

/// <summary>
/// Manages course offerings, instructor assignments, and student enrollments within an institution.
/// </summary>
public interface ICourseOfferingService
{
    Task<IReadOnlyList<CourseOfferingResponse>> GetOfferingsAsync(
        Guid institutionId,
        long? termId,
        CancellationToken cancellationToken = default);

    Task<Result<CourseOfferingResponse>> CreateOfferingAsync(
        Guid institutionId,
        CreateCourseOfferingRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<CourseInstructorResponse>>> GetInstructorsAsync(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    Task<Result<CourseInstructorResponse>> AssignInstructorAsync(
        Guid institutionId,
        Guid offeringId,
        AssignCourseInstructorRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateInstructorAsync(
        Guid institutionId,
        Guid offeringId,
        long assignmentId,
        UpdateCourseInstructorRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> RemoveInstructorAsync(
        Guid institutionId,
        Guid offeringId,
        long assignmentId,
        CancellationToken cancellationToken = default);

    Task<Result<PagedResponse<OfferingStudentResponse>>> GetEnrolledStudentsAsync(
        Guid institutionId,
        Guid offeringId,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<Result<EnrollStudentResponse>> EnrollStudentAsync(
        Guid institutionId,
        Guid offeringId,
        EnrollStudentRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UnenrollStudentAsync(
        Guid institutionId,
        Guid offeringId,
        Guid studentId,
        CancellationToken cancellationToken = default);
}
