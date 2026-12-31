using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SmartSchool.API.Models;

namespace SmartSchool.API.Contracts.Scheduling;

public sealed record UpdateLessonTemplateRequest(
    [property: JsonRequired] Guid CourseOfferingId,
    [param: Range(1, long.MaxValue)] long RoomId,
    [param: Range(LessonTemplate.MinDayOfWeek, LessonTemplate.MaxDayOfWeek)] int DayOfTheWeek,
    [property: JsonRequired] TimeOnly StartTime,
    [property: JsonRequired] TimeOnly EndTime);
