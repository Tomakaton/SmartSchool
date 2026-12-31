namespace SmartSchool.API.Models;

/// <summary>
/// A concrete section of a catalog <see cref="Models.Course"/> scheduled during a specific
/// <see cref="Models.Term"/> within an institution.
/// </summary>
public class CourseOffering
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid InstitutionId { get; init; }
    public Institution Institution { get; init; } = null!;

    public Guid CourseId { get; init; }
    public Course Course { get; init; } = null!;

    public long TermId { get; init; }
    public Term Term { get; init; } = null!;

    public required string Name { get; set; }
    public int GradeLevel { get; set; }
    public int Units { get; set; }

    public ICollection<CourseInstructor> Instructors { get; init; } = [];
    public ICollection<Enrollment> Enrollments { get; init; } = [];
}
