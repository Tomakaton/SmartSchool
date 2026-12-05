using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Facilities;

public sealed record UpdateBuildingRequest(
    [param: Required, MaxLength(100)] string Name,
    IReadOnlyList<UpsertRoomItemRequest>? Rooms = null);

public sealed record UpsertRoomItemRequest(
    long? Id,
    [param: Required, MaxLength(50)] string RoomNumber,
    [param: Range(1, int.MaxValue)] int Capacity);
