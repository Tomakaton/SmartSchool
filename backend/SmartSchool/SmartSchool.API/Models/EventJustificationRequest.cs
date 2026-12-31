namespace SmartSchool.API.Models;

/// <summary>
/// Justification request submitted by a student or parent for a recorded <see cref="Models.LessonEvent"/>.
/// </summary>
public class EventJustificationRequest
{
    public long Id { get; init; }

    public long LessonEventId { get; init; }
    public LessonEvent LessonEvent { get; init; } = null!;

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    public required string Message { get; set; }
    public DateTime SentAt { get; init; }

    public bool WasHandled { get; set; }
    public Guid? HandledByUserId { get; set; }
    public User? HandledByUser { get; set; }
    public DateTime? HandledAt { get; set; }
}
