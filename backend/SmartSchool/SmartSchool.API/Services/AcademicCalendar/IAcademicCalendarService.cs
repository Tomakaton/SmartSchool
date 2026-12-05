using SmartSchool.API.Contracts.AcademicCalendar;
using SmartSchool.API.Contracts.Common;

namespace SmartSchool.API.Services.AcademicCalendar;

/// <summary>
/// Manages academic years and terms scoped to a single institution.
/// </summary>
public interface IAcademicCalendarService
{
    Task<IReadOnlyList<AcademicYearResponse>> GetAcademicYearsAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default);

    Task<Result<AcademicYearResponse>> CreateAcademicYearAsync(
        Guid institutionId,
        CreateAcademicYearRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateAcademicYearAsync(
        Guid institutionId,
        long academicYearId,
        UpdateAcademicYearRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<TermResponse>>> GetTermsAsync(
        Guid institutionId,
        long academicYearId,
        CancellationToken cancellationToken = default);

    Task<Result<TermResponse>> CreateTermAsync(
        Guid institutionId,
        long academicYearId,
        CreateTermRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateTermAsync(
        Guid institutionId,
        long academicYearId,
        long termId,
        UpdateTermRequest request,
        CancellationToken cancellationToken = default);
}
