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
}
