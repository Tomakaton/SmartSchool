using System.Text.Json.Serialization;

namespace SmartSchool.API.Contracts.Homerooms;

public sealed record AssignHomeroomStudentRequest(
    [property: JsonRequired] Guid StudentId);

public sealed record HomeroomStudentAssignmentResponse(
    long HomeroomId,
    Guid StudentId,
    DateOnly AssignedFrom);
