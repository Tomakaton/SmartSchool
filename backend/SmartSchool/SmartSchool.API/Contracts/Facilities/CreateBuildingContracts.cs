using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Facilities;

public sealed record CreateBuildingRequest(
    [param: Required, MaxLength(100)] string Name,
    IReadOnlyList<CreateRoomItemRequest>? Rooms = null);

public sealed record CreateRoomItemRequest(
    [param: Required, MaxLength(50)] string RoomNumber,
    [param: Range(1, int.MaxValue)] int Capacity);

public sealed record BuildingResponse(
    long Id,
    string Name,
    IReadOnlyList<RoomResponse> Rooms);

public sealed record RoomResponse(
    long Id,
    string RoomNumber,
    int Capacity);
