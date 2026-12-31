namespace SmartSchool.API.Contracts.Student;

public sealed record StudentScheduleItemResponse(
    long Id,
    int DayOfTheWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string Room,
    string CourseName,
    string InstructorName);
