using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Student;

namespace SmartSchool.API.Services.Student;

/// <summary>
/// Provides cross-institution parent discovery so parents can resolve linked children and their
/// active institution contexts.
/// </summary>
public interface IParentPortalService
{
    Task<Result<IReadOnlyList<ParentChildSummaryResponse>>> GetMyChildrenAsync(
        Guid callerUserId,
        CancellationToken cancellationToken = default);
}
