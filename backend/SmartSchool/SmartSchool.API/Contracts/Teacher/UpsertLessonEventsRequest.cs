using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Teacher;

public sealed record UpsertLessonEventItemRequest(
    [property: JsonRequired] Guid StudentId,
    [property: JsonRequired] LessonEventType Type);

public sealed record UpsertLessonEventsRequest(
    [param: Required] IReadOnlyList<UpsertLessonEventItemRequest> Events);
