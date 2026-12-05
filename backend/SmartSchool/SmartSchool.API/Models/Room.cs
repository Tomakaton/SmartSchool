namespace SmartSchool.API.Models;

/// <summary>
/// A classroom or facility within a <see cref="Building"/> with a positive seat
/// <see cref="Capacity"/>.
/// </summary>
public class Room
{
    public long Id { get; init; }

    public long BuildingId { get; init; }
    public Building Building { get; init; } = null!;

    public required string RoomNumber { get; set; }
    public int Capacity { get; set; }
}
