using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;

namespace SmartSchool.API.Services.Teacher;

/// <summary>
/// Manages teacher review of student/parent lesson-event justification requests.
/// </summary>
public interface ITeacherJustificationService
{
    Task<Result<PagedResponse<JustificationRequestSummaryResponse>>> GetJustificationRequestsAsync(
        Guid institutionId,
        Guid offeringId,
        bool? wasHandled,
        int page,
        int limit,
        CancellationToken cancellationToken = default);

    Task<Result<JustificationRequestDetailResponse>> GetJustificationRequestDetailAsync(
        Guid institutionId,
        Guid offeringId,
        long justificationRequestId,
        CancellationToken cancellationToken = default);

    Task<Result> ReviewJustificationRequestAsync(
        Guid institutionId,
        Guid offeringId,
        long justificationRequestId,
        Guid reviewerUserId,
        ReviewJustificationRequest request,
        CancellationToken cancellationToken = default);
}
