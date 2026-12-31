using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.People;
using SmartSchool.API.Data;
using SmartSchool.API.Models;

namespace SmartSchool.API.Services.People;

/// <inheritdoc />
public sealed class StudentParentService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : IStudentParentService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<StudentParentLinkResponse>> LinkParentAsync(
        Guid institutionId,
        Guid studentId,
        LinkStudentParentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (studentId == request.ParentId)
        {
            return Result<StudentParentLinkResponse>.Failure(
                "A user cannot be linked as their own parent.",
                ResultErrorKind.Validation);
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<StudentParentLinkResponse>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        if (!await HasActiveRoleAsync(institutionId, studentId, RoleNames.Student, today.Value, cancellationToken))
        {
            return Result<StudentParentLinkResponse>.Failure(
                "Student was not found in this institution.",
                ResultErrorKind.NotFound);
        }

        if (!await HasActiveRoleAsync(institutionId, request.ParentId, RoleNames.Parent, today.Value, cancellationToken))
        {
            return Result<StudentParentLinkResponse>.Failure(
                "Parent was not found in this institution.",
                ResultErrorKind.NotFound);
        }

        var openRelations = await dbContext.ParentChildRelations
            .Where(relation =>
                relation.ParentUserId == request.ParentId
                && relation.ChildUserId == studentId
                && (relation.ValidTo == null || relation.ValidTo >= today.Value))
            .ToListAsync(cancellationToken);

        if (openRelations.Any(relation => relation.ValidFrom <= today.Value))
        {
            return Result<StudentParentLinkResponse>.Failure(
                "An active relationship already exists between this parent and student.",
                ResultErrorKind.Conflict);
        }

        foreach (var futureOpen in openRelations.Where(relation =>
                     relation.ValidFrom > today.Value && relation.ValidTo == null))
        {
            dbContext.ParentChildRelations.Remove(futureOpen);
        }

        dbContext.ParentChildRelations.Add(new ParentChildRelation
        {
            ParentUserId = request.ParentId,
            ChildUserId = studentId,
            RelationType = request.RelationshipType,
            ValidFrom = today.Value
        });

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
            return Result<StudentParentLinkResponse>.Failure(
                "An active relationship already exists between this parent and student.",
                ResultErrorKind.Conflict);
        }

        return Result<StudentParentLinkResponse>.Success(
            new StudentParentLinkResponse(studentId, request.ParentId, request.RelationshipType));
    }

    /// <inheritdoc />
    public async Task<Result> UnlinkParentAsync(
        Guid institutionId,
        Guid studentId,
        Guid parentId,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        if (!await HasActiveRoleAsync(institutionId, studentId, RoleNames.Student, today.Value, cancellationToken))
        {
            return Result.Failure("Student was not found in this institution.", ResultErrorKind.NotFound);
        }

        var openRelations = await dbContext.ParentChildRelations
            .Where(relation =>
                relation.ParentUserId == parentId
                && relation.ChildUserId == studentId
                && (relation.ValidTo == null || relation.ValidTo >= today.Value))
            .ToListAsync(cancellationToken);

        if (!openRelations.Any(relation => relation.ValidFrom <= today.Value))
        {
            return Result.Failure(
                "No active parent-student relationship was found.",
                ResultErrorKind.NotFound);
        }

        foreach (var relation in openRelations)
        {
            if (relation.ValidFrom < today.Value)
            {
                relation.ValidTo = today.Value.AddDays(-1);
            }
            else
            {
                dbContext.ParentChildRelations.Remove(relation);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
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
}
