using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Facilities;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Facilities;

/// <inheritdoc />
public sealed class FacilitiesService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : IFacilitiesService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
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

        var roomsResult = BuildNewRooms(request.Rooms);
        if (!roomsResult.Succeeded)
        {
            return Result<BuildingResponse>.Failure(roomsResult.Error!, roomsResult.ErrorKind);
        }

        var building = new Building
        {
            InstitutionId = institutionId,
            Name = name,
            Rooms = roomsResult.Value!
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

        RoomUpsertPlan? upsertPlan = null;
        if (request.Rooms is not null)
        {
            var planResult = BuildRoomUpsertPlan(building, request.Rooms);
            if (!planResult.Succeeded)
            {
                return Result.Failure(planResult.Error!, planResult.ErrorKind);
            }

            upsertPlan = planResult.Value!;

            var capacityError = await ValidateRoomCapacityReductionsAsync(
                institutionId,
                upsertPlan.Updates,
                cancellationToken);
            if (capacityError is not null)
            {
                return capacityError;
            }
        }

        building.Name = name;

        try
        {
            if (upsertPlan is { RequiresStagedRename: true })
            {
                await SaveStagedRoomUpsertsAsync(building, upsertPlan, cancellationToken);
            }
            else
            {
                if (upsertPlan is not null)
                {
                    ApplyRoomUpsertPlan(building, upsertPlan);
                }

                await dbContext.SaveChangesAsync(cancellationToken);
            }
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

    private async Task<Result?> ValidateRoomCapacityReductionsAsync(
        Guid institutionId,
        IReadOnlyList<(Room Room, string RoomNumber, int Capacity)> roomUpdates,
        CancellationToken cancellationToken)
    {
        var reducedRooms = roomUpdates
            .Where(update => update.Capacity < update.Room.Capacity)
            .ToList();

        if (reducedRooms.Count == 0)
        {
            return null;
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return null;
        }

        var reducedRoomIds = reducedRooms.Select(update => update.Room.Id).ToList();
        var activeTemplateOfferings = await dbContext.LessonTemplates
            .AsNoTracking()
            .Where(template => template.IsActive && reducedRoomIds.Contains(template.RoomId))
            .Select(template => new { template.RoomId, template.CourseOfferingId })
            .Distinct()
            .ToListAsync(cancellationToken);

        if (activeTemplateOfferings.Count == 0)
        {
            return null;
        }

        var offeringIds = activeTemplateOfferings.Select(item => item.CourseOfferingId).Distinct().ToList();
        var enrollmentCounts = await dbContext.Enrollments
            .AsNoTracking()
            .Where(enrollment =>
                offeringIds.Contains(enrollment.CourseOfferingId)
                && enrollment.Status == EnrollmentStatus.Active
                && enrollment.EnrolledFrom <= today.Value
                && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value))
            .GroupBy(enrollment => enrollment.CourseOfferingId)
            .Select(group => new { CourseOfferingId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.CourseOfferingId, item => item.Count, cancellationToken);

        foreach (var (room, roomNumber, newCapacity) in reducedRooms)
        {
            var maxScheduledClassSize = activeTemplateOfferings
                .Where(item => item.RoomId == room.Id)
                .Select(item => enrollmentCounts.GetValueOrDefault(item.CourseOfferingId))
                .DefaultIfEmpty(0)
                .Max();

            if (newCapacity < maxScheduledClassSize)
            {
                return Result.Failure(
                    $"Cannot reduce room '{roomNumber}' capacity to {newCapacity} because a scheduled class has {maxScheduledClassSize} enrolled students.",
                    ResultErrorKind.Conflict);
            }
        }

        return null;
    }

    private async Task SaveStagedRoomUpsertsAsync(
        Building building,
        RoomUpsertPlan plan,
        CancellationToken cancellationToken)
    {
        var transaction = dbContext.Database.IsRelational()
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        await using (transaction)
        {
            foreach (var update in plan.Updates.Where(item =>
                         !string.Equals(item.Room.RoomNumber, item.RoomNumber, StringComparison.Ordinal)))
            {
                update.Room.RoomNumber = $"__tmp_{Guid.NewGuid():N}";
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            ApplyRoomUpsertPlan(building, plan);
            await dbContext.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
    }

    private static void ApplyRoomUpsertPlan(Building building, RoomUpsertPlan plan)
    {
        foreach (var (room, roomNumber, capacity) in plan.Updates)
        {
            room.RoomNumber = roomNumber;
            room.Capacity = capacity;
        }

        foreach (var (roomNumber, capacity) in plan.Inserts)
        {
            building.Rooms.Add(new Room
            {
                BuildingId = building.Id,
                RoomNumber = roomNumber,
                Capacity = capacity
            });
        }
    }

    private static Result<RoomUpsertPlan> BuildRoomUpsertPlan(
        Building building,
        IReadOnlyList<UpsertRoomItemRequest> roomItems)
    {
        var existingById = building.Rooms.ToDictionary(room => room.Id);
        var seenIds = new HashSet<long>();
        var finalRoomNumbers = new Dictionary<long, string>();
        var updates = new List<(Room Room, string RoomNumber, int Capacity)>();
        var inserts = new List<(string RoomNumber, int Capacity)>();

        foreach (var existingRoom in building.Rooms)
        {
            finalRoomNumbers[existingRoom.Id] = existingRoom.RoomNumber;
        }

        foreach (var item in roomItems)
        {
            var fieldError = ValidateRoomFields(item.RoomNumber, item.Capacity, out var roomNumber);
            if (fieldError is not null)
            {
                return Result<RoomUpsertPlan>.Failure(fieldError.Error!, fieldError.ErrorKind);
            }

            if (item.Id is { } roomId)
            {
                if (!seenIds.Add(roomId))
                {
                    return Result<RoomUpsertPlan>.Failure(
                        $"Duplicate room ID '{roomId}' in request.",
                        ResultErrorKind.Validation);
                }

                if (!existingById.TryGetValue(roomId, out var existingRoom))
                {
                    return Result<RoomUpsertPlan>.Failure(
                        "Room was not found in this building.",
                        ResultErrorKind.NotFound);
                }

                finalRoomNumbers[roomId] = roomNumber;
                updates.Add((existingRoom, roomNumber, item.Capacity));
            }
            else
            {
                inserts.Add((roomNumber, item.Capacity));
            }
        }

        var usedNumbers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var roomNumber in finalRoomNumbers.Values)
        {
            if (!usedNumbers.Add(roomNumber))
            {
                return Result<RoomUpsertPlan>.Failure(
                    $"Duplicate room number '{roomNumber}' in this building.",
                    ResultErrorKind.Conflict);
            }
        }

        foreach (var (roomNumber, _) in inserts)
        {
            if (!usedNumbers.Add(roomNumber))
            {
                return Result<RoomUpsertPlan>.Failure(
                    $"Duplicate room number '{roomNumber}' in this building.",
                    ResultErrorKind.Conflict);
            }
        }

        var vacatedNumbers = updates
            .Where(item => !string.Equals(item.Room.RoomNumber, item.RoomNumber, StringComparison.Ordinal))
            .Select(item => item.Room.RoomNumber)
            .ToHashSet(StringComparer.Ordinal);

        var requiresStagedRename = vacatedNumbers.Count > 0
            && (updates.Any(item =>
                    !string.Equals(item.Room.RoomNumber, item.RoomNumber, StringComparison.Ordinal)
                    && vacatedNumbers.Contains(item.RoomNumber))
                || inserts.Any(item => vacatedNumbers.Contains(item.RoomNumber)));

        return Result<RoomUpsertPlan>.Success(new RoomUpsertPlan(updates, inserts, requiresStagedRename));
    }

    private static Result<List<Room>> BuildNewRooms(IReadOnlyList<CreateRoomItemRequest>? roomItems)
    {
        var roomsToCreate = new List<Room>();
        if (roomItems is null)
        {
            return Result<List<Room>>.Success(roomsToCreate);
        }

        var seenRoomNumbers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var roomItem in roomItems)
        {
            var fieldError = ValidateRoomFields(roomItem.RoomNumber, roomItem.Capacity, out var roomNumber);
            if (fieldError is not null)
            {
                return Result<List<Room>>.Failure(fieldError.Error!, fieldError.ErrorKind);
            }

            if (!seenRoomNumbers.Add(roomNumber))
            {
                return Result<List<Room>>.Failure(
                    $"Duplicate room number '{roomNumber}' in building request.",
                    ResultErrorKind.Conflict);
            }

            roomsToCreate.Add(new Room
            {
                RoomNumber = roomNumber,
                Capacity = roomItem.Capacity
            });
        }

        return Result<List<Room>>.Success(roomsToCreate);
    }

    private static Result? ValidateRoomFields(string rawRoomNumber, int capacity, out string roomNumber)
    {
        roomNumber = rawRoomNumber.Trim();
        if (string.IsNullOrEmpty(roomNumber))
        {
            return Result.Failure("Room number is required.", ResultErrorKind.Validation);
        }

        if (capacity <= 0)
        {
            return Result.Failure("Room capacity must be greater than zero.", ResultErrorKind.Validation);
        }

        return null;
    }

    private sealed record RoomUpsertPlan(
        IReadOnlyList<(Room Room, string RoomNumber, int Capacity)> Updates,
        IReadOnlyList<(string RoomNumber, int Capacity)> Inserts,
        bool RequiresStagedRename);
}
