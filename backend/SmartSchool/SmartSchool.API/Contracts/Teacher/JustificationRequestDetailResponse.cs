namespace SmartSchool.API.Contracts.Teacher;

public sealed record JustificationRequestDetailResponse(
    long Id,
    string Message,
    DateTime SentAt,
    bool WasHandled,
    Guid StudentId,
    long LessonEventId);
