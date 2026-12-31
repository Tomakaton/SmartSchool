using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SmartSchool.API.Models;

namespace SmartSchool.API.Contracts.Teacher;

public sealed record EnsureLessonRequest(
    [param: Range(LessonTemplate.MinDayOfWeek, LessonTemplate.MaxDayOfWeek)] int DayOfTheWeek,
    [property: JsonRequired] TimeOnly StartTime,
    [property: JsonRequired] TimeOnly EndTime,
    [property: JsonRequired] DateOnly Date);

public sealed record EnsureLessonResponse(
    Guid Id,
    int DayOfTheWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    DateOnly Date);
