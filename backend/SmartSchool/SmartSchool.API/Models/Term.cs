namespace SmartSchool.API.Models;

/// <summary>
/// A grading/scheduling term (e.g., Fall Semester) within an <see cref="AcademicYear"/>. At most
/// one term per academic year may have <see cref="IsActive"/> set to <c>true</c>.
/// </summary>
public class Term
{
    public long Id { get; init; }

    public long AcademicYearId { get; init; }
    public AcademicYear AcademicYear { get; init; } = null!;

    public required string Name { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsActive { get; set; }
}
