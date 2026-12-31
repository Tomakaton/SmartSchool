using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;

namespace SmartSchool.API.Services.Teacher;

/// <summary>
/// Manages assessments, student score recording, publication, and versioned final-outcome
/// recalculation for a course offering.
/// </summary>
public interface ITeacherGradebookService
{
    Task<Result<IReadOnlyList<AssessmentResponse>>> GetAssessmentsAsync(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    Task<Result<AssessmentResponse>> CreateAssessmentAsync(
        Guid institutionId,
        Guid offeringId,
        CreateAssessmentRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<AssessmentResponse>> UpdateAssessmentAsync(
        Guid institutionId,
        Guid offeringId,
        Guid assessmentId,
        UpdateAssessmentRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteAssessmentAsync(
        Guid institutionId,
        Guid offeringId,
        Guid assessmentId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<AssessmentStudentGradeResponse>>> GetAssessmentResultsAsync(
        Guid institutionId,
        Guid offeringId,
        Guid assessmentId,
        CancellationToken cancellationToken = default);

    Task<Result<RecordAssessmentScoreResponse>> RecordScoreAsync(
        Guid institutionId,
        Guid offeringId,
        Guid studentId,
        Guid assessmentId,
        Guid recorderUserId,
        RecordAssessmentScoreRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> PublishAssessmentAsync(
        Guid institutionId,
        Guid offeringId,
        Guid assessmentId,
        Guid publisherUserId,
        PublishAssessmentRequest request,
        CancellationToken cancellationToken = default);
}
