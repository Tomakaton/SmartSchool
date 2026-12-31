using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.People;

namespace SmartSchool.API.Services.People;

/// <summary>
/// Manages temporal parent-student links within an institution.
/// </summary>
public interface IStudentParentService
{
    Task<Result<StudentParentLinkResponse>> LinkParentAsync(
        Guid institutionId,
        Guid studentId,
        LinkStudentParentRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UnlinkParentAsync(
        Guid institutionId,
        Guid studentId,
        Guid parentId,
        CancellationToken cancellationToken = default);
}
