using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Models;

/// <summary>
/// Attendance/tardiness event recorded for a student during a <see cref="Models.Lesson"/>.
/// </summary>
public class LessonEvent
{
    public long Id { get; init; }

    public Guid LessonId { get; init; }
    public Lesson Lesson { get; init; } = null!;

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    public LessonEventType Type { get; set; }
    public bool IsJustified { get; set; }
}
