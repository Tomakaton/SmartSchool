namespace SmartSchool.API.Models;

/// <summary>
/// A physical building owned by an <see cref="Institution"/>, containing one or more
/// <see cref="Room"/> records.
/// </summary>
public class Building
{
    public long Id { get; init; }

    public Guid InstitutionId { get; init; }
    public Institution Institution { get; init; } = null!;

    public required string Name { get; set; }

    public ICollection<Room> Rooms { get; set; } = [];
}
