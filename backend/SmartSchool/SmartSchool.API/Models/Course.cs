namespace SmartSchool.API.Models;

/// <summary>
/// A curriculum catalog entry owned by an <see cref="Institution"/>.
/// <see cref="GradeLevel"/> ranges from <c>1</c> to <c>13</c>, where <c>13</c> denotes a
/// non-grade-specific course.
/// </summary>
public class Course
{
    public const int MinGradeLevel = 1;
    public const int MaxGradeLevel = 13;
    public const int NonGradeSpecificLevel = 13;

    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid InstitutionId { get; init; }
    public Institution Institution { get; init; } = null!;

    public required string Name { get; set; }
    public int GradeLevel { get; set; }
    public int DefaultUnits { get; set; }
    public bool IsActive { get; set; } = true;
}
