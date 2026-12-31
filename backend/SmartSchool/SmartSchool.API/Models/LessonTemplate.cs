namespace SmartSchool.API.Models;

/// <summary>
/// Weekly recurring schedule slot for a <see cref="Models.CourseOffering"/> in a specific
/// <see cref="Models.Room"/>. Uses ISO day numbering (<c>1</c> = Monday through <c>7</c> = Sunday).
/// </summary>
public class LessonTemplate
{
    public const int MinDayOfWeek = 1;
    public const int MaxDayOfWeek = 7;

    public long Id { get; init; }

    public Guid CourseOfferingId { get; set; }
    public CourseOffering CourseOffering { get; init; } = null!;

    public long RoomId { get; set; }
    public Room Room { get; init; } = null!;

    public int DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public bool IsActive { get; set; } = true;
}
