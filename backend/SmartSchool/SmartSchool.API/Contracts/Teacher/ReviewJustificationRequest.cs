using System.Text.Json.Serialization;

namespace SmartSchool.API.Contracts.Teacher;

public sealed record ReviewJustificationRequest(
    [property: JsonRequired] bool IsJustified);
