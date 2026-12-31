using System.Text.Json.Serialization;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Offerings;

public sealed record UpdateCourseInstructorRequest(
    [property: JsonRequired] InstructorRole InstructorRole,
    DateOnly? ValidFrom = null,
    DateOnly? ValidTo = null);
