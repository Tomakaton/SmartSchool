using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Contracts.Users;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Users;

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
        var memberships = await GetActiveInstitutionMembershipsAsync(userId, cancellationToken);
        return new MyInstitutionsResponse(userId, memberships);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<UserInstitutionRoleResponse>>> GetUserInstitutionRolesAsync(
        Guid callerUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        var targetMemberships = await GetActiveInstitutionMembershipsAsync(targetUserId, cancellationToken);

        if (callerUserId != targetUserId
            && !await HasSharedManagedInstitutionAsync(callerUserId, targetMemberships, cancellationToken))
        {
            return Result<IReadOnlyList<UserInstitutionRoleResponse>>.Failure(
                "Insufficient permissions to view this user's roles.",
                ResultErrorKind.Forbidden);
        }

        IReadOnlyList<UserInstitutionRoleResponse> roles = targetMemberships
            .Select(membership => new UserInstitutionRoleResponse(
                membership.Role,
                membership.InstitutionName,
                membership.InstitutionId))
            .ToList();

        return Result<IReadOnlyList<UserInstitutionRoleResponse>>.Success(roles);
    }

    /// <inheritdoc />
    public async Task<Result<UserInfoResponse>> GetUserInfoAsync(
        Guid callerUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        if (callerUserId != targetUserId)
        {
            var targetMemberships = await GetActiveInstitutionMembershipsAsync(targetUserId, cancellationToken);

            if (!await HasSharedManagedInstitutionAsync(callerUserId, targetMemberships, cancellationToken))
            {
                return Result<UserInfoResponse>.Failure(
                    "User profile was not found.",
                    ResultErrorKind.NotFound);
            }
        }

        var profile = await dbContext.UserInfos
            .AsNoTracking()
            .Where(info => info.UserId == targetUserId)
            .Select(info => new UserInfoResponse(
                info.FirstName,
                info.LastName,
                info.GovernmentId,
                info.DateOfBirth,
                info.Gender,
                info.PhoneNumber))
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            return Result<UserInfoResponse>.Failure(
                "User profile was not found.",
                ResultErrorKind.NotFound);
        }

        return Result<UserInfoResponse>.Success(profile);
    }

    private async Task<bool> HasSharedManagedInstitutionAsync(
        Guid callerUserId,
        IReadOnlyList<MyInstitutionMembership> targetMemberships,
        CancellationToken cancellationToken)
    {
        var callerMemberships = await GetActiveInstitutionMembershipsAsync(callerUserId, cancellationToken);
        var managedInstitutionIds = callerMemberships
            .Where(membership => membership.Role is RoleNames.InstitutionManager or RoleNames.InstitutionAdmin)
            .Select(membership => membership.InstitutionId)
            .ToHashSet();

        return targetMemberships.Any(membership => managedInstitutionIds.Contains(membership.InstitutionId));
    }

    private async Task<IReadOnlyList<MyInstitutionMembership>> GetActiveInstitutionMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken)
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

        return candidates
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
    }
}
