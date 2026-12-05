using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Facilities;
using SmartSchool.API.Data;
using SmartSchool.API.Models;

namespace SmartSchool.API.Services.Facilities;

/// <inheritdoc />
public sealed class FacilitiesService(ApplicationDbContext dbContext) : IFacilitiesService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<BuildingResponse>> GetBuildingsAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default)
    {
        var buildings = await dbContext.Buildings
            .AsNoTracking()
            .Where(building => building.InstitutionId == institutionId)
            .OrderBy(building => building.Name)
            .ThenBy(building => building.Id)
            .Select(building => new BuildingResponse(
                building.Id,
                building.Name,
                building.Rooms
                    .OrderBy(room => room.RoomNumber)
                    .ThenBy(room => room.Id)
                    .Select(room => new RoomResponse(room.Id, room.RoomNumber, room.Capacity))
                    .ToList()))
            .ToListAsync(cancellationToken);

        return buildings;
    }

    /// <inheritdoc />
    public async Task<Result<BuildingResponse>> CreateBuildingAsync(
        Guid institutionId,
        CreateBuildingRequest request,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return Result<BuildingResponse>.Failure("Building name is required.", ResultErrorKind.Validation);
        }

        var duplicateBuilding = await dbContext.Buildings
            .AsNoTracking()
            .AnyAsync(
                building => building.InstitutionId == institutionId && building.Name == name,
                cancellationToken);
        if (duplicateBuilding)
        {
            return Result<BuildingResponse>.Failure(
                $"A building named '{name}' already exists in this institution.",
                ResultErrorKind.Conflict);
        }

        var roomsToCreate = new List<Room>();
        var seenRoomNumbers = new HashSet<string>(StringComparer.Ordinal);
        if (request.Rooms is not null)
        {
            foreach (var roomItem in request.Rooms)
            {
                var roomNumber = roomItem.RoomNumber.Trim();
                if (string.IsNullOrEmpty(roomNumber))
                {
                    return Result<BuildingResponse>.Failure("Room number is required.", ResultErrorKind.Validation);
                }

                if (roomItem.Capacity <= 0)
                {
                    return Result<BuildingResponse>.Failure(
                        "Room capacity must be greater than zero.",
                        ResultErrorKind.Validation);
                }

                if (!seenRoomNumbers.Add(roomNumber))
                {
                    return Result<BuildingResponse>.Failure(
                        $"Duplicate room number '{roomNumber}' in building request.",
                        ResultErrorKind.Conflict);
                }

                roomsToCreate.Add(new Room
                {
                    RoomNumber = roomNumber,
                    Capacity = roomItem.Capacity
                });
            }
        }

        var building = new Building
        {
            InstitutionId = institutionId,
            Name = name,
            Rooms = roomsToCreate
        };

        dbContext.Buildings.Add(building);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            dbContext.ChangeTracker.Clear();
            return Result<BuildingResponse>.Failure(
                "A building or room with that name or number already exists.",
                ResultErrorKind.Conflict);
        }

        var responseRooms = building.Rooms
            .OrderBy(room => room.RoomNumber)
            .ThenBy(room => room.Id)
            .Select(room => new RoomResponse(room.Id, room.RoomNumber, room.Capacity))
            .ToList();

        return Result<BuildingResponse>.Success(new BuildingResponse(building.Id, building.Name, responseRooms));
    }

    /// <inheritdoc />
    public async Task<Result> UpdateBuildingAsync(
        Guid institutionId,
        long buildingId,
        UpdateBuildingRequest request,
        CancellationToken cancellationToken = default)
    {
        var building = await dbContext.Buildings
            .Include(item => item.Rooms)
            .FirstOrDefaultAsync(
                item => item.Id == buildingId && item.InstitutionId == institutionId,
                cancellationToken);

        if (building is null)
        {
            return Result.Failure("Building was not found.", ResultErrorKind.NotFound);
        }

        var name = request.Name.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return Result.Failure("Building name is required.", ResultErrorKind.Validation);
        }

        var duplicateBuilding = await dbContext.Buildings
            .AsNoTracking()
            .AnyAsync(
                item => item.InstitutionId == institutionId && item.Id != buildingId && item.Name == name,
                cancellationToken);
        if (duplicateBuilding)
        {
            return Result.Failure(
                $"A building named '{name}' already exists in this institution.",
                ResultErrorKind.Conflict);
        }

        if (request.Rooms is not null)
        {
            var upsertError = ApplyRoomUpserts(building, request.Rooms);
            if (upsertError is not null)
            {
                return upsertError;
            }
        }

        building.Name = name;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            dbContext.ChangeTracker.Clear();
            return Result.Failure(
                "A building or room with that name or number already exists.",
                ResultErrorKind.Conflict);
        }

        return Result.Success();
    }

    private static Result? ApplyRoomUpserts(
        Building building,
        IReadOnlyList<UpsertRoomItemRequest> roomItems)
    {
        var existingById = building.Rooms.ToDictionary(room => room.Id);
        var seenIds = new HashSet<long>();
        var finalRoomNumbers = new Dictionary<long, string>();
        var normalizedItems = new List<(long? Id, string RoomNumber, int Capacity)>(roomItems.Count);

        foreach (var existingRoom in building.Rooms)
        {
            finalRoomNumbers[existingRoom.Id] = existingRoom.RoomNumber;
        }

        foreach (var item in roomItems)
        {
            var roomNumber = item.RoomNumber.Trim();
            if (string.IsNullOrEmpty(roomNumber))
            {
                return Result.Failure("Room number is required.", ResultErrorKind.Validation);
            }

            if (item.Capacity <= 0)
            {
                return Result.Failure("Room capacity must be greater than zero.", ResultErrorKind.Validation);
            }

            if (item.Id is { } roomId)
            {
                if (!seenIds.Add(roomId))
                {
                    return Result.Failure($"Duplicate room ID '{roomId}' in request.", ResultErrorKind.Validation);
                }

                if (!existingById.ContainsKey(roomId))
                {
                    return Result.Failure("Room was not found in this building.", ResultErrorKind.NotFound);
                }

                finalRoomNumbers[roomId] = roomNumber;
            }

            normalizedItems.Add((item.Id, roomNumber, item.Capacity));
        }

        var usedNumbers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var roomNumber in finalRoomNumbers.Values)
        {
            if (!usedNumbers.Add(roomNumber))
            {
                return Result.Failure(
                    $"Duplicate room number '{roomNumber}' in this building.",
                    ResultErrorKind.Conflict);
            }
        }

        foreach (var (id, roomNumber, _) in normalizedItems.Where(entry => entry.Id is null))
        {
            if (!usedNumbers.Add(roomNumber))
            {
                return Result.Failure(
                    $"Duplicate room number '{roomNumber}' in this building.",
                    ResultErrorKind.Conflict);
            }
        }

        foreach (var (id, roomNumber, capacity) in normalizedItems)
        {
            if (id is { } roomId)
            {
                var room = existingById[roomId];
                room.RoomNumber = roomNumber;
                room.Capacity = capacity;
            }
            else
            {
                building.Rooms.Add(new Room
                {
                    BuildingId = building.Id,
                    RoomNumber = roomNumber,
                    Capacity = capacity
                });
            }
        }

        return null;
    }
}
