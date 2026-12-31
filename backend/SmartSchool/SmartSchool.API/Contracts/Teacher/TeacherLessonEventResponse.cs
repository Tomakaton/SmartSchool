using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Teacher;

public sealed record TeacherLessonEventResponse(
    long Id,
    Guid StudentId,
    string FirstName,
    string LastName,
    LessonEventType Type,
    bool IsJustified);
