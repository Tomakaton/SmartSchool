using System.Text.Json.Serialization;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Offerings;

public sealed record EnrollStudentRequest(
    [property: JsonRequired] Guid StudentId);

public sealed record EnrollStudentResponse(
    Guid CourseOfferingId,
    Guid StudentId,
    EnrollmentStatus Status,
    DateOnly EnrolledFrom);
