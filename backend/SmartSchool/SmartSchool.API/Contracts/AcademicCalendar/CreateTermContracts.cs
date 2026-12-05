using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.AcademicCalendar;

public sealed record CreateTermRequest(
    [param: Required, MaxLength(100)] string Name,
    [param: Required] DateOnly? StartDate,
    [param: Required] DateOnly? EndDate,
    bool IsActive = false);

public sealed record TermResponse(
    long Id,
    long AcademicYearId,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsActive);
