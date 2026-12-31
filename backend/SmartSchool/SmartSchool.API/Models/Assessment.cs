using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Models;

/// <summary>
/// A weighted graded item within a <see cref="Models.CourseOffering"/>.
/// </summary>
public class Assessment
{
    public const int MinWeight = 1;
    public const int MaxWeight = 100;
    public const int RequiredTotalWeight = 100;

    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid CourseOfferingId { get; init; }
    public CourseOffering CourseOffering { get; init; } = null!;

    public required string Name { get; set; }
    public AssessmentType Type { get; set; }
    public int Weight { get; set; }
    public int MaxScore { get; set; }
    public bool IsExternal { get; set; }

    public bool IsPublished { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedByUserId { get; set; }
    public User? PublishedByUser { get; set; }

    public ICollection<AssessmentResult> Results { get; init; } = [];
}
