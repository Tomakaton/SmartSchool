using System.Text.Json.Serialization;

namespace SmartSchool.API.Contracts.Teacher;

public sealed record RecordAssessmentScoreRequest(
    [property: JsonRequired] int RawScore);

public sealed record RecordAssessmentScoreResponse(
    Guid Id,
    Guid AssessmentId,
    Guid StudentUserId,
    int RawScore,
    DateTime RecordedAt);
