using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Student;

public sealed record StudentLessonEventLessonResponse(
    Guid Id,
    string CourseName,
    string InstructorName,
    DateOnly Date,
    TimeOnly StartTime);

public sealed record StudentLessonEventResponse(
    long Id,
    LessonEventType Type,
    bool IsJustified,
    StudentLessonEventLessonResponse Lesson);
