using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;

namespace SmartSchool.API.Services.Admin;

/// <inheritdoc />
public sealed class AdminUserService(ApplicationDbContext dbContext) : IAdminUserService
{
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
