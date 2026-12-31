using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Student;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Services.Student;

/// <inheritdoc />
public sealed class ParentPortalService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : IParentPortalService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ParentChildSummaryResponse>>> GetMyChildrenAsync(
        Guid callerUserId,
        CancellationToken cancellationToken = default)
    {
        var parentAssignments = await dbContext.RoleAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.UserId == callerUserId
                && assignment.InstitutionId != null
                && assignment.Institution != null
                && assignment.Institution.Status == InstitutionStatus.Active
                && assignment.Role.Name == RoleNames.Parent
                && assignment.Role.IsActive)
            .Select(assignment => new
            {
                InstitutionId = assignment.InstitutionId!.Value,
                assignment.Institution!.TimeZoneId,
                assignment.ValidFrom,
                assignment.ValidTo
            })
            .ToListAsync(cancellationToken);

        var todayByInstitution = new Dictionary<Guid, DateOnly>();
        foreach (var assignment in parentAssignments)
        {
            var today = RoleResolutionService.GetInstitutionToday(_timeProvider, assignment.TimeZoneId);
            if (assignment.ValidFrom <= today && (assignment.ValidTo == null || assignment.ValidTo >= today))
            {
                todayByInstitution[assignment.InstitutionId] = today;
            }
        }

        if (todayByInstitution.Count == 0)
        {
            return Result<IReadOnlyList<ParentChildSummaryResponse>>.Failure(
                "Caller does not hold an active parent role in any active institution.",
                ResultErrorKind.Forbidden);
        }

        var relations = await dbContext.ParentChildRelations
            .AsNoTracking()
            .Where(relation => relation.ParentUserId == callerUserId)
            .Select(relation => new
            {
                relation.ChildUserId,
                relation.RelationType,
                relation.ValidFrom,
                relation.ValidTo,
                FirstName = relation.ChildUser.UserInfo != null ? relation.ChildUser.UserInfo.FirstName : string.Empty,
                LastName = relation.ChildUser.UserInfo != null ? relation.ChildUser.UserInfo.LastName : string.Empty
            })
            .ToListAsync(cancellationToken);

        if (relations.Count == 0)
        {
            return Result<IReadOnlyList<ParentChildSummaryResponse>>.Success([]);
        }

        var childIds = relations.Select(relation => relation.ChildUserId).Distinct().ToList();
        var activeInstitutionIds = todayByInstitution.Keys.ToList();

        var childStudentAssignments = await dbContext.RoleAssignments
            .AsNoTracking()
            .Where(assignment =>
                childIds.Contains(assignment.UserId)
                && assignment.InstitutionId != null
                && activeInstitutionIds.Contains(assignment.InstitutionId.Value)
                && assignment.Role.Name == RoleNames.Student
                && assignment.Role.IsActive)
            .Select(assignment => new
            {
                assignment.UserId,
                InstitutionId = assignment.InstitutionId!.Value,
                assignment.ValidFrom,
                assignment.ValidTo
            })
            .ToListAsync(cancellationToken);

        var activeChildInstitutions = new HashSet<(Guid StudentId, Guid InstitutionId)>();
        foreach (var assignment in childStudentAssignments)
        {
            var today = todayByInstitution[assignment.InstitutionId];
            if (assignment.ValidFrom <= today && (assignment.ValidTo == null || assignment.ValidTo >= today))
            {
                activeChildInstitutions.Add((assignment.UserId, assignment.InstitutionId));
            }
        }

        if (activeChildInstitutions.Count == 0)
        {
            return Result<IReadOnlyList<ParentChildSummaryResponse>>.Success([]);
        }

        var homeroomRows = await dbContext.HomeroomAssignments
            .AsNoTracking()
            .Where(assignment =>
                childIds.Contains(assignment.StudentUserId)
                && activeInstitutionIds.Contains(assignment.Homeroom.AcademicYear.InstitutionId)
                && assignment.Homeroom.AcademicYear.IsCurrent)
            .Select(assignment => new
            {
                assignment.StudentUserId,
                assignment.Homeroom.AcademicYear.InstitutionId,
                assignment.Homeroom.Name,
                assignment.AssignedFrom,
                assignment.AssignedTo
            })
            .ToListAsync(cancellationToken);

        var homeroomByStudentAndInstitution = new Dictionary<(Guid StudentId, Guid InstitutionId), string>();
        foreach (var row in homeroomRows)
        {
            var today = todayByInstitution[row.InstitutionId];
            if (row.AssignedFrom <= today && (row.AssignedTo == null || row.AssignedTo >= today))
            {
                homeroomByStudentAndInstitution.TryAdd((row.StudentUserId, row.InstitutionId), row.Name);
            }
        }

        var items = new List<ParentChildSummaryResponse>();
        var seenPairs = new HashSet<(Guid StudentId, Guid InstitutionId)>();

        foreach (var relation in relations)
        {
            foreach (var (institutionId, today) in todayByInstitution)
            {
                if (relation.ValidFrom > today || (relation.ValidTo is not null && relation.ValidTo < today))
                {
                    continue;
                }

                var key = (relation.ChildUserId, institutionId);
                if (!activeChildInstitutions.Contains(key) || !seenPairs.Add(key))
                {
                    continue;
                }

                items.Add(new ParentChildSummaryResponse(
                    relation.ChildUserId,
                    relation.FirstName,
                    relation.LastName,
                    homeroomByStudentAndInstitution.GetValueOrDefault(key),
                    institutionId,
                    relation.RelationType));
            }
        }

        items.Sort((left, right) =>
        {
            var lastCmp = string.Compare(left.LastName, right.LastName, StringComparison.Ordinal);
            if (lastCmp != 0)
            {
                return lastCmp;
            }

            var firstCmp = string.Compare(left.FirstName, right.FirstName, StringComparison.Ordinal);
            if (firstCmp != 0)
            {
                return firstCmp;
            }

            var studentCmp = left.StudentId.CompareTo(right.StudentId);
            return studentCmp != 0 ? studentCmp : left.InstitutionId.CompareTo(right.InstitutionId);
        });

        return Result<IReadOnlyList<ParentChildSummaryResponse>>.Success(items);
    }
}
