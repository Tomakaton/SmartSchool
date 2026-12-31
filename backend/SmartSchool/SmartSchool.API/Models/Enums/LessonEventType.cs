namespace SmartSchool.API.Models.Enums;

/// <summary>
/// Attendance/tardiness event recorded for a student in a lesson (<c>ABSENT</c>, <c>LATE</c>).
/// Absence of a row means the student was present.
/// </summary>
public enum LessonEventType
{
    Absent,
    Late
}
