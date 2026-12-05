using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.AcademicCalendar;

public sealed record UpdateAcademicYearRequest(
    [param: Required, MaxLength(100)] string Name,
    [param: Required] DateOnly? StartDate,
    [param: Required] DateOnly? EndDate,
    bool IsCurrent = false);
