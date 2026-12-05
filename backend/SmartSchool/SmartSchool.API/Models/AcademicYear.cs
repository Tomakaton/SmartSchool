namespace SmartSchool.API.Models;

/// <summary>
/// A school academic year scoped to a single <see cref="Institution"/>. At most one academic year
/// per institution may have <see cref="IsCurrent"/> set to <c>true</c>.
/// </summary>
public class AcademicYear
{
    public long Id { get; init; }

    public Guid InstitutionId { get; init; }
    public Institution Institution { get; init; } = null!;

    public required string Name { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsCurrent { get; set; }

    public ICollection<Term> Terms { get; set; } = [];
}
