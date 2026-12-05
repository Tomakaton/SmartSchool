using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Services.Admin;

/// <inheritdoc />
public sealed class AdminUserService(
    ApplicationDbContext dbContext,
    IRoleResolutionService roleResolutionService,
    TimeProvider? timeProvider = null) : IAdminUserService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    /// <inheritdoc />
    public async Task<PagedResponse<AdminUserSummaryResponse>> GetUsersAsync(
        string? query,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var usersQuery = ApplySearchFilter(dbContext.Users.AsNoTracking(), query);

        var total = await usersQuery.CountAsync(cancellationToken);
        if (!PaginationDefaults.TryGetOffset(page, limit, total, out var offset, out var normalizedLimit))
        {
            return new PagedResponse<AdminUserSummaryResponse>(total, []);
        }

        var items = await usersQuery
            .OrderByDescending(user => user.DateCreated)
            .ThenBy(user => user.Id)
            .Skip(offset)
            .Take(normalizedLimit)
            .Select(user => new AdminUserSummaryResponse(
                user.Id,
                user.Email,
                user.UserInfo != null ? user.UserInfo.FirstName : null,
                user.UserInfo != null ? user.UserInfo.LastName : null,
                user.IsActivated,
                user.DateCreated))
            .ToListAsync(cancellationToken);

        return new PagedResponse<AdminUserSummaryResponse>(total, items);
    }

    /// <inheritdoc />
    public async Task<Result<AdminUserInstitutionsResponse>> GetUserInstitutionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var userExists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(user => user.Id == userId, cancellationToken);

        if (!userExists)
        {
            return Result<AdminUserInstitutionsResponse>.Failure(
                "User was not found.",
                ResultErrorKind.NotFound);
        }

        var assignments = await dbContext.RoleAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.UserId == userId
                && assignment.InstitutionId != null
                && assignment.Institution != null)
            .OrderByDescending(assignment => assignment.ValidFrom)
            .ThenBy(assignment => assignment.Institution!.Name)
            .ThenBy(assignment => assignment.Role.Name)
            .ThenBy(assignment => assignment.Id)
            .Select(assignment => new AdminUserInstitutionAssignmentResponse(
                assignment.InstitutionId!.Value,
                assignment.Institution!.Name,
                assignment.Role.Name,
                assignment.ValidFrom,
                assignment.ValidTo))
            .ToListAsync(cancellationToken);

        return Result<AdminUserInstitutionsResponse>.Success(
            new AdminUserInstitutionsResponse(userId, assignments));
    }

    /// <inheritdoc />
    public async Task<Result> UpdatePlatformRoleAsync(
        Guid callerUserId,
        Guid targetUserId,
        UpdatePlatformRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Role is not null && !string.Equals(request.Role, RoleNames.PlatformAdmin, StringComparison.Ordinal))
        {
            return Result.Failure(
                $"Role must be '{RoleNames.PlatformAdmin}' or null.",
                ResultErrorKind.Validation);
        }

        var targetUser = await dbContext.Users
            .FirstOrDefaultAsync(user => user.Id == targetUserId, cancellationToken);

        if (targetUser is null)
        {
            return Result.Failure("User was not found.", ResultErrorKind.NotFound);
        }

        var platformAdminRole = await dbContext.Roles
            .AsNoTracking()
            .FirstOrDefaultAsync(role => role.Name == RoleNames.PlatformAdmin && role.IsActive, cancellationToken)
            ?? throw new InvalidOperationException(
                $"Seeded active role '{RoleNames.PlatformAdmin}' is missing.");

        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

        return request.Role is not null
            ? await GrantPlatformAdminAsync(targetUser, platformAdminRole.Id, today, cancellationToken)
            : await RevokePlatformAdminAsync(callerUserId, targetUser, platformAdminRole.Id, today, cancellationToken);
    }

    private async Task<Result> GrantPlatformAdminAsync(
        User targetUser,
        long platformAdminRoleId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var openAssignments = await dbContext.RoleAssignments
            .Where(assignment =>
                assignment.UserId == targetUser.Id
                && assignment.RoleId == platformAdminRoleId
                && assignment.InstitutionId == null
                && (assignment.ValidTo == null || assignment.ValidTo >= today))
            .ToListAsync(cancellationToken);

        if (openAssignments.Any(assignment => assignment.ValidFrom <= today))
        {
            return Result.Success();
        }

        foreach (var futureOpenAssignment in openAssignments.Where(assignment =>
                     assignment.ValidFrom > today && assignment.ValidTo == null))
        {
            dbContext.RoleAssignments.Remove(futureOpenAssignment);
        }

        dbContext.RoleAssignments.Add(new RoleAssignment
        {
            UserId = targetUser.Id,
            RoleId = platformAdminRoleId,
            InstitutionId = null,
            ValidFrom = today
        });

        targetUser.RotateSecurityStamp();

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
                "A concurrent update modified the user's platform role.",
                ResultErrorKind.Conflict);
        }

        roleResolutionService.EvictUserRoles(targetUser.Id, institutionId: null);
        return Result.Success();
    }

    private async Task<Result> RevokePlatformAdminAsync(
        Guid callerUserId,
        User targetUser,
        long platformAdminRoleId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (callerUserId == targetUser.Id)
        {
            return Result.Failure(
                "You cannot revoke your own platform admin role.",
                ResultErrorKind.Validation);
        }

        var openAssignments = await dbContext.RoleAssignments
            .Where(assignment =>
                assignment.UserId == targetUser.Id
                && assignment.RoleId == platformAdminRoleId
                && assignment.InstitutionId == null
                && (assignment.ValidTo == null || assignment.ValidTo >= today))
            .ToListAsync(cancellationToken);

        if (openAssignments.Count == 0)
        {
            return Result.Success();
        }

        var hasOtherActivePlatformAdmin = await dbContext.RoleAssignments
            .AsNoTracking()
            .AnyAsync(
                assignment =>
                    assignment.UserId != targetUser.Id
                    && assignment.RoleId == platformAdminRoleId
                    && assignment.InstitutionId == null
                    && assignment.ValidFrom <= today
                    && (assignment.ValidTo == null || assignment.ValidTo >= today)
                    && assignment.User.IsActivated,
                cancellationToken);

        if (!hasOtherActivePlatformAdmin)
        {
            return Result.Failure(
                "Cannot revoke the last active platform administrator.",
                ResultErrorKind.Conflict);
        }

        foreach (var assignment in openAssignments)
        {
            if (assignment.ValidFrom < today)
            {
                assignment.ValidTo = today.AddDays(-1);
            }
            else
            {
                dbContext.RoleAssignments.Remove(assignment);
            }
        }

        targetUser.RotateSecurityStamp();
        await dbContext.SaveChangesAsync(cancellationToken);
        roleResolutionService.EvictUserRoles(targetUser.Id, institutionId: null);

        return Result.Success();
    }

    private IQueryable<User> ApplySearchFilter(IQueryable<User> usersQuery, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return usersQuery;
        }

        var trimmed = query.Trim();

        if (dbContext.Database.IsNpgsql())
        {
            var pattern = $"%{EscapeLikePattern(trimmed)}%";
            return usersQuery.Where(user =>
                EF.Functions.ILike(user.Email, pattern, "\\")
                || (user.UserInfo != null
                    && (EF.Functions.ILike(user.UserInfo.FirstName, pattern, "\\")
                        || EF.Functions.ILike(user.UserInfo.LastName, pattern, "\\")
                        || (user.UserInfo.GovernmentId != null
                            && EF.Functions.ILike(user.UserInfo.GovernmentId, pattern, "\\")))));
        }

        return usersQuery.Where(user =>
            user.Email.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || (user.UserInfo != null
                && (user.UserInfo.FirstName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                    || user.UserInfo.LastName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                    || (user.UserInfo.GovernmentId != null
                        && user.UserInfo.GovernmentId.Contains(trimmed, StringComparison.OrdinalIgnoreCase)))));
    }

    public static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
