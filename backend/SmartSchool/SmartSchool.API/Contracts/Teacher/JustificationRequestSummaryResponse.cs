namespace SmartSchool.API.Contracts.Teacher;

public sealed record JustificationRequestSummaryResponse(
    long Id,
    bool WasHandled,
    long LessonEventId,
    Guid StudentId);
