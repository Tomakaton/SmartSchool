using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.AcademicCalendar;

public sealed record CreateAcademicYearRequest(
    [param: Required, MaxLength(100)] string Name,
    [param: Required] DateOnly? StartDate,
    [param: Required] DateOnly? EndDate,
    bool IsCurrent = false);

public sealed record AcademicYearResponse(
    long Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent);
