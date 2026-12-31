using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Homerooms;
using SmartSchool.API.Data;
using SmartSchool.API.Models;

namespace SmartSchool.API.Services.Homerooms;

/// <inheritdoc />
public sealed class HomeroomService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : IHomeroomService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<IReadOnlyList<HomeroomResponse>> GetHomeroomsAsync(
        Guid institutionId,
        long? academicYearId,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Homerooms
            .AsNoTracking()
            .Where(homeroom => homeroom.AcademicYear.InstitutionId == institutionId);

        if (academicYearId is { } yearId)
        {
            query = query.Where(homeroom => homeroom.AcademicYearId == yearId);
        }

        return await query
            .OrderBy(homeroom => homeroom.GradeLevel)
            .ThenBy(homeroom => homeroom.Name)
            .ThenBy(homeroom => homeroom.Id)
            .Select(homeroom => new HomeroomResponse(
                homeroom.Id,
                homeroom.Name,
                homeroom.GradeLevel,
                homeroom.AcademicYearId,
                homeroom.RoomId,
                homeroom.EducatorUserId))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<HomeroomResponse>> CreateHomeroomAsync(
        Guid institutionId,
        CreateHomeroomRequest request,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return Result<HomeroomResponse>.Failure("Homeroom name is required.", ResultErrorKind.Validation);
        }

        if (request.GradeLevel is < Course.MinGradeLevel or > Course.MaxGradeLevel)
        {
            return Result<HomeroomResponse>.Failure(
                $"Grade level must be between {Course.MinGradeLevel} and {Course.MaxGradeLevel}.",
                ResultErrorKind.Validation);
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<HomeroomResponse>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var yearExists = await dbContext.AcademicYears
            .AsNoTracking()
            .AnyAsync(
                year => year.Id == request.AcademicYearId && year.InstitutionId == institutionId,
                cancellationToken);
        if (!yearExists)
        {
            return Result<HomeroomResponse>.Failure("Academic year was not found.", ResultErrorKind.NotFound);
        }

        var referenceError = await ValidateOptionalReferencesAsync(
            institutionId,
            request.RoomId,
            request.HomeroomTeacherId,
            today.Value,
            cancellationToken);
        if (referenceError is not null)
        {
            return Result<HomeroomResponse>.Failure(referenceError.Error!, referenceError.ErrorKind);
        }

        var duplicateName = await dbContext.Homerooms
            .AsNoTracking()
            .AnyAsync(
                homeroom => homeroom.AcademicYearId == request.AcademicYearId && homeroom.Name == name,
                cancellationToken);
        if (duplicateName)
        {
            return Result<HomeroomResponse>.Failure(
                $"A homeroom named '{name}' already exists in this academic year.",
                ResultErrorKind.Conflict);
        }

        var homeroom = new Homeroom
        {
            AcademicYearId = request.AcademicYearId,
            Name = name,
            GradeLevel = request.GradeLevel,
            RoomId = request.RoomId,
            EducatorUserId = request.HomeroomTeacherId
        };

        dbContext.Homerooms.Add(homeroom);

        var saveResult = await SaveWithConflictAsync(
            $"A homeroom named '{name}' already exists in this academic year.",
            cancellationToken);
        if (!saveResult.Succeeded)
        {
            return Result<HomeroomResponse>.Failure(saveResult.Error!, saveResult.ErrorKind);
        }

        return Result<HomeroomResponse>.Success(new HomeroomResponse(
            homeroom.Id,
            homeroom.Name,
            homeroom.GradeLevel,
            homeroom.AcademicYearId,
            homeroom.RoomId,
            homeroom.EducatorUserId));
    }

    /// <inheritdoc />
    public async Task<Result> UpdateHomeroomAsync(
        Guid institutionId,
        long homeroomId,
        UpdateHomeroomRequest request,
        CancellationToken cancellationToken = default)
    {
        var homeroom = await dbContext.Homerooms
            .FirstOrDefaultAsync(
                item => item.Id == homeroomId && item.AcademicYear.InstitutionId == institutionId,
                cancellationToken);

        if (homeroom is null)
        {
            return Result.Failure("Homeroom was not found.", ResultErrorKind.NotFound);
        }

        var name = request.Name.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return Result.Failure("Homeroom name is required.", ResultErrorKind.Validation);
        }

        var targetGradeLevel = request.GradeLevel ?? homeroom.GradeLevel;
        if (targetGradeLevel is < Course.MinGradeLevel or > Course.MaxGradeLevel)
        {
            return Result.Failure(
                $"Grade level must be between {Course.MinGradeLevel} and {Course.MaxGradeLevel}.",
                ResultErrorKind.Validation);
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var referenceError = await ValidateOptionalReferencesAsync(
            institutionId,
            request.RoomId,
            request.HomeroomTeacherId,
            today.Value,
            cancellationToken);
        if (referenceError is not null)
        {
            return referenceError;
        }

        var duplicateName = await dbContext.Homerooms
            .AsNoTracking()
            .AnyAsync(
                item => item.AcademicYearId == homeroom.AcademicYearId
                    && item.Id != homeroomId
                    && item.Name == name,
                cancellationToken);
        if (duplicateName)
        {
            return Result.Failure(
                $"A homeroom named '{name}' already exists in this academic year.",
                ResultErrorKind.Conflict);
        }

        homeroom.Name = name;
        homeroom.GradeLevel = targetGradeLevel;
        homeroom.RoomId = request.RoomId;
        homeroom.EducatorUserId = request.HomeroomTeacherId;

        return await SaveWithConflictAsync(
            $"A homeroom named '{name}' already exists in this academic year.",
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result> DeleteHomeroomAsync(
        Guid institutionId,
        long homeroomId,
        CancellationToken cancellationToken = default)
    {
        var homeroom = await dbContext.Homerooms
            .FirstOrDefaultAsync(
                item => item.Id == homeroomId && item.AcademicYear.InstitutionId == institutionId,
                cancellationToken);

        if (homeroom is null)
        {
            return Result.Failure("Homeroom was not found.", ResultErrorKind.NotFound);
        }

        if (homeroom.EducatorUserId is not null)
        {
            return Result.Failure(
                "Cannot delete a homeroom while a homeroom teacher is assigned.",
                ResultErrorKind.Conflict);
        }

        var hasAssignments = await dbContext.HomeroomAssignments
            .AsNoTracking()
            .AnyAsync(assignment => assignment.HomeroomId == homeroomId, cancellationToken);
        if (hasAssignments)
        {
            return Result.Failure(
                "Cannot delete a homeroom that has student assignments.",
                ResultErrorKind.Conflict);
        }

        dbContext.Homerooms.Remove(homeroom);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<HomeroomStudentAssignmentResponse>> AssignStudentAsync(
        Guid institutionId,
        long homeroomId,
        AssignHomeroomStudentRequest request,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<HomeroomStudentAssignmentResponse>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var homeroom = await dbContext.Homerooms
            .AsNoTracking()
            .Where(item => item.Id == homeroomId && item.AcademicYear.InstitutionId == institutionId)
            .Select(item => new { item.Id, item.AcademicYearId })
            .FirstOrDefaultAsync(cancellationToken);

        if (homeroom is null)
        {
            return Result<HomeroomStudentAssignmentResponse>.Failure("Homeroom was not found.", ResultErrorKind.NotFound);
        }

        if (!await HasActiveRoleAsync(institutionId, request.StudentId, RoleNames.Student, today.Value, cancellationToken))
        {
            return Result<HomeroomStudentAssignmentResponse>.Failure(
                "Student was not found in this institution.",
                ResultErrorKind.NotFound);
        }

        var hasActiveAssignmentInYear = await dbContext.HomeroomAssignments
            .AsNoTracking()
            .AnyAsync(
                assignment =>
                    assignment.StudentUserId == request.StudentId
                    && assignment.Homeroom.AcademicYearId == homeroom.AcademicYearId
                    && assignment.AssignedFrom <= today.Value
                    && (assignment.AssignedTo == null || assignment.AssignedTo >= today.Value),
                cancellationToken);

        if (hasActiveAssignmentInYear)
        {
            return Result<HomeroomStudentAssignmentResponse>.Failure(
                "Student already has an active homeroom assignment in this academic year.",
                ResultErrorKind.Conflict);
        }

        var futureOpenInSameHomeroom = await dbContext.HomeroomAssignments
            .Where(assignment =>
                assignment.HomeroomId == homeroomId
                && assignment.StudentUserId == request.StudentId
                && assignment.AssignedFrom > today.Value
                && assignment.AssignedTo == null)
            .ToListAsync(cancellationToken);
        dbContext.HomeroomAssignments.RemoveRange(futureOpenInSameHomeroom);

        var newAssignment = new HomeroomAssignment
        {
            HomeroomId = homeroomId,
            StudentUserId = request.StudentId,
            AssignedFrom = today.Value
        };
        dbContext.HomeroomAssignments.Add(newAssignment);

        var saveResult = await SaveWithConflictAsync(
            "Student already has an active homeroom assignment in this homeroom.",
            cancellationToken);
        if (!saveResult.Succeeded)
        {
            return Result<HomeroomStudentAssignmentResponse>.Failure(saveResult.Error!, saveResult.ErrorKind);
        }

        return Result<HomeroomStudentAssignmentResponse>.Success(
            new HomeroomStudentAssignmentResponse(homeroomId, request.StudentId, newAssignment.AssignedFrom));
    }

    /// <inheritdoc />
    public async Task<Result> RemoveStudentAsync(
        Guid institutionId,
        long homeroomId,
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var homeroomExists = await dbContext.Homerooms
            .AsNoTracking()
            .AnyAsync(
                item => item.Id == homeroomId && item.AcademicYear.InstitutionId == institutionId,
                cancellationToken);
        if (!homeroomExists)
        {
            return Result.Failure("Homeroom was not found.", ResultErrorKind.NotFound);
        }

        var openAssignments = await dbContext.HomeroomAssignments
            .Where(assignment =>
                assignment.HomeroomId == homeroomId
                && assignment.StudentUserId == studentId
                && (assignment.AssignedTo == null || assignment.AssignedTo >= today.Value))
            .ToListAsync(cancellationToken);

        if (!openAssignments.Any(assignment => assignment.AssignedFrom <= today.Value))
        {
            return Result.Failure(
                "Student does not have an active assignment in this homeroom.",
                ResultErrorKind.NotFound);
        }

        foreach (var assignment in openAssignments)
        {
            if (assignment.AssignedFrom < today.Value)
            {
                assignment.AssignedTo = today.Value.AddDays(-1);
            }
            else
            {
                dbContext.HomeroomAssignments.Remove(assignment);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result?> ValidateOptionalReferencesAsync(
        Guid institutionId,
        long? roomId,
        Guid? teacherId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (roomId is { } targetRoomId)
        {
            var roomExists = await dbContext.Rooms
                .AsNoTracking()
                .AnyAsync(
                    room => room.Id == targetRoomId && room.Building.InstitutionId == institutionId,
                    cancellationToken);
            if (!roomExists)
            {
                return Result.Failure("Room was not found in this institution.", ResultErrorKind.NotFound);
            }
        }

        if (teacherId is { } targetTeacherId
            && !await HasActiveRoleAsync(institutionId, targetTeacherId, RoleNames.Teacher, today, cancellationToken))
        {
            return Result.Failure("Homeroom teacher was not found in this institution.", ResultErrorKind.NotFound);
        }

        return null;
    }

    private Task<bool> HasActiveRoleAsync(
        Guid institutionId,
        Guid userId,
        string roleName,
        DateOnly today,
        CancellationToken cancellationToken) =>
        dbContext.RoleAssignments
            .AsNoTracking()
            .AnyAsync(
                assignment =>
                    assignment.InstitutionId == institutionId
                    && assignment.UserId == userId
                    && assignment.Role.Name == roleName
                    && assignment.Role.IsActive
                    && assignment.ValidFrom <= today
                    && (assignment.ValidTo == null || assignment.ValidTo >= today),
                cancellationToken);

    private async Task<Result> SaveWithConflictAsync(string conflictMessage, CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            dbContext.ChangeTracker.Clear();
            return Result.Failure(conflictMessage, ResultErrorKind.Conflict);
        }
    }
}
