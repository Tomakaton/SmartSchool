using System.Text.Json.Serialization;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Offerings;

public sealed record AssignCourseInstructorRequest(
    [property: JsonRequired] Guid InstructorUserId,
    [property: JsonRequired] InstructorRole InstructorRole,
    DateOnly? ValidFrom = null,
    DateOnly? ValidTo = null);

public sealed record CourseInstructorResponse(
    long Id,
    Guid CourseOfferingId,
    Guid InstructorUserId,
    InstructorRole InstructorRole,
    DateOnly? ValidFrom,
    DateOnly? ValidTo);
