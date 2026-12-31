using System.Text.Json.Serialization;

namespace SmartSchool.API.Contracts.Teacher;

public sealed record PublishAssessmentRequest(
    [property: JsonRequired] bool IsPublished);
