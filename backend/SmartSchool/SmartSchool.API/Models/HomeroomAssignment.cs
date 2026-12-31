namespace SmartSchool.API.Models;

/// <summary>
/// Temporal assignment of a student to a <see cref="Models.Homeroom"/>.
/// </summary>
public class HomeroomAssignment
{
    public long Id { get; init; }

    public long HomeroomId { get; init; }
    public Homeroom Homeroom { get; init; } = null!;

    public Guid StudentUserId { get; init; }
    public User StudentUser { get; init; } = null!;

    public DateOnly AssignedFrom { get; init; }
    public DateOnly? AssignedTo { get; set; }
}
