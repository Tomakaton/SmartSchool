using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Student;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Student;

/// <inheritdoc />
public sealed class StudentPortalService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : IStudentPortalService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<StudentParentInfoResponse>>> GetParentsInfoAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var (today, accessError) = await ResolveAndAuthorizeAccessAsync(
            institutionId,
            callerUserId,
            studentId,
            allowParent: false,
            cancellationToken);
        if (accessError is not null)
        {
            return Result<IReadOnlyList<StudentParentInfoResponse>>.Failure(accessError.Error!, accessError.ErrorKind);
        }

        IReadOnlyList<StudentParentInfoResponse> parents = await dbContext.ParentChildRelations
            .AsNoTracking()
            .Where(relation =>
                relation.ChildUserId == studentId
                && relation.ValidFrom <= today
                && (relation.ValidTo == null || relation.ValidTo >= today)
                && relation.ParentUser.RoleAssignments.Any(assignment =>
                    assignment.InstitutionId == institutionId
                    && assignment.Role.Name == RoleNames.Parent
                    && assignment.Role.IsActive
                    && assignment.ValidFrom <= today
                    && (assignment.ValidTo == null || assignment.ValidTo >= today)))
            .OrderBy(relation => relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.LastName : string.Empty)
            .ThenBy(relation => relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.FirstName : string.Empty)
            .ThenBy(relation => relation.ParentUserId)
            .Select(relation => new StudentParentInfoResponse(
                relation.ParentUserId,
                relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.FirstName : string.Empty,
                relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.LastName : string.Empty,
                relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.GovernmentId : null,
                relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.PhoneNumber : null))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<StudentParentInfoResponse>>.Success(parents);
    }

    private async Task<(DateOnly Today, Result? Error)> ResolveAndAuthorizeAccessAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        bool allowParent,
        CancellationToken cancellationToken)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return (default, Result.Failure("Student was not found.", ResultErrorKind.NotFound));
        }

        var targetIsActiveStudent = await HasActiveRoleAsync(
            institutionId,
            studentId,
            RoleNames.Student,
            today.Value,
            cancellationToken);

        if (!targetIsActiveStudent)
        {
            return (default, Result.Failure("Student was not found.", ResultErrorKind.NotFound));
        }

        if (callerUserId == studentId)
        {
            return (today.Value, null);
        }

        if (allowParent)
        {
            var callerIsActiveParent = await HasActiveRoleAsync(
                institutionId,
                callerUserId,
                RoleNames.Parent,
                today.Value,
                cancellationToken);

            if (callerIsActiveParent)
            {
                var hasActiveLink = await dbContext.ParentChildRelations
                    .AsNoTracking()
                    .AnyAsync(
                        relation =>
                            relation.ParentUserId == callerUserId
                            && relation.ChildUserId == studentId
                            && relation.ValidFrom <= today.Value
                            && (relation.ValidTo == null || relation.ValidTo >= today.Value),
                        cancellationToken);

                if (hasActiveLink)
                {
                    return (today.Value, null);
                }
            }
        }

        return (default, Result.Failure("Student was not found.", ResultErrorKind.NotFound));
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

    private Task<long?> GetCurrentTermIdAsync(
        Guid institutionId,
        CancellationToken cancellationToken) =>
        dbContext.Terms
            .AsNoTracking()
            .Where(term =>
                term.IsActive
                && term.AcademicYear.InstitutionId == institutionId
                && term.AcademicYear.IsCurrent)
            .OrderByDescending(term => term.StartDate)
            .ThenByDescending(term => term.Id)
            .Select(term => (long?)term.Id)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<Dictionary<Guid, string>> LoadPrimaryInstructorNamesByOfferingAsync(
        IReadOnlyCollection<Guid> offeringIds,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (offeringIds.Count == 0)
        {
            return [];
        }

        var rows = await dbContext.CourseInstructors
            .AsNoTracking()
            .Where(assignment => offeringIds.Contains(assignment.CourseOfferingId))
            .Select(assignment => new
            {
                assignment.Id,
                assignment.CourseOfferingId,
                assignment.InstructorRole,
                assignment.ValidFrom,
                assignment.ValidTo,
                FirstName = assignment.InstructorUser.UserInfo != null ? assignment.InstructorUser.UserInfo.FirstName : null,
                LastName = assignment.InstructorUser.UserInfo != null ? assignment.InstructorUser.UserInfo.LastName : null,
                assignment.InstructorUser.Email
            })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(row => row.CourseOfferingId)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    var selected = group
                        .OrderByDescending(row =>
                            (row.ValidFrom == null || row.ValidFrom <= today)
                            && (row.ValidTo == null || row.ValidTo >= today))
                        .ThenBy(row => row.InstructorRole switch
                        {
                            InstructorRole.Primary => 0,
                            InstructorRole.Substitute => 1,
                            InstructorRole.CoTeacher => 2,
                            InstructorRole.TeacherAssistant => 3,
                            _ => 4
                        })
                        .ThenBy(row => row.Id)
                        .First();

                    var fullName = $"{selected.FirstName} {selected.LastName}".Trim();
                    return string.IsNullOrEmpty(fullName) ? selected.Email : fullName;
                });
    }
}
