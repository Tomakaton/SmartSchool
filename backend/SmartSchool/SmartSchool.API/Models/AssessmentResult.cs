namespace SmartSchool.API.Models;

/// <summary>
/// A student's recorded raw score for a specific <see cref="Models.Assessment"/>.
/// </summary>
public class AssessmentResult
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid AssessmentId { get; init; }
    public Assessment Assessment { get; init; } = null!;

    public Guid StudentUserId { get; init; }
    public User StudentUser { get; init; } = null!;

    public int RawScore { get; set; }
    public DateTime RecordedAt { get; set; }
    public Guid RecordedByUserId { get; set; }
    public User RecordedByUser { get; init; } = null!;
}
