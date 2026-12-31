namespace SmartSchool.API.Contracts.Teacher;

public sealed record TeacherLessonTemplateResponse(
    long Id,
    int DayOfTheWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    long RoomId);
