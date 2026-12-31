namespace SmartSchool.API.Models;

/// <summary>
/// Immutable versioned snapshot of a student's calculated weighted final score for a
/// <see cref="Models.CourseOffering"/>. Each recalculation appends a new version row.
/// </summary>
public class FinalOutcome
{
    public long Id { get; init; }

    public Guid StudentUserId { get; init; }
    public User StudentUser { get; init; } = null!;

    public Guid CourseOfferingId { get; init; }
    public CourseOffering CourseOffering { get; init; } = null!;

    public int FinalScore { get; init; }
    public int Version { get; init; }
    public DateTime CalculatedAt { get; init; }
    public bool IsFinal { get; init; }
}
