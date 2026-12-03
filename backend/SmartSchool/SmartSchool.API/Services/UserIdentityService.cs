using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Data;
using SmartSchool.API.Models;

namespace SmartSchool.API.Services;

/// <inheritdoc />
public sealed class UserIdentityService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : IUserIdentityService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<CurrentUserResponse>> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new CurrentUserResponse(
                user.Id,
                user.Email,
                user.UserInfo != null ? user.UserInfo.FirstName : null,
                user.UserInfo != null ? user.UserInfo.LastName : null))
            .FirstOrDefaultAsync(cancellationToken);

        if (currentUser is null)
        {
            return Result<CurrentUserResponse>.Failure(
                "User was not found.",
                ResultErrorKind.Unauthorized);
        }

        return Result<CurrentUserResponse>.Success(currentUser);
    }

    /// <inheritdoc />
    public async Task<MyInstitutionsResponse> GetMyInstitutionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var candidates = await dbContext.RoleAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.UserId == userId
                && assignment.InstitutionId != null
                && assignment.Institution != null
                && assignment.Institution.Status == InstitutionStatus.Active
                && assignment.Role.IsActive)
            .OrderBy(assignment => assignment.Institution!.Name)
            .ThenBy(assignment => assignment.Role.Name)
            .ThenBy(assignment => assignment.ValidFrom)
            .Select(assignment => new
            {
                InstitutionId = assignment.InstitutionId!.Value,
                InstitutionName = assignment.Institution!.Name,
                assignment.Institution.TimeZoneId,
                Role = assignment.Role.Name,
                assignment.ValidFrom,
                assignment.ValidTo
            })
            .ToListAsync(cancellationToken);

        var memberships = candidates
            .Where(row =>
            {
                var today = RoleResolutionService.GetInstitutionToday(_timeProvider, row.TimeZoneId);
                return row.ValidFrom <= today && (row.ValidTo == null || row.ValidTo >= today);
            })
            .Select(row => new MyInstitutionMembership(
                row.InstitutionId,
                row.InstitutionName,
                row.Role,
                row.ValidFrom,
                row.ValidTo))
            .ToList();

        return new MyInstitutionsResponse(userId, memberships);
    }
}
