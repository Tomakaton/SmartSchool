using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;

namespace SmartSchool.API.Services.Teacher;

/// <summary>
/// Provides course offering listings and student roster lookups for teachers.
/// </summary>
public interface ITeacherOfferingService
{
    Task<Result<IReadOnlyList<TeacherCourseOfferingResponse>>> GetAssignedOfferingsAsync(
        Guid institutionId,
        Guid teacherId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<TeacherOfferingStudentResponse>>> GetOfferingStudentsAsync(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken = default);
}
