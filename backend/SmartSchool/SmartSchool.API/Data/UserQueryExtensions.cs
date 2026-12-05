using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Models;

namespace SmartSchool.API.Data;

/// <summary>
/// Reusable email lookups that leverage PostgreSQL's <c>citext</c> index while staying
/// case-insensitive on the EF Core InMemory test provider.
/// </summary>
public static class UserQueryExtensions
{
    public static Task<User?> FindUserByEmailAsync(
        this ApplicationDbContext dbContext,
        string email,
        bool asNoTracking = false,
        bool includeUserInfo = false,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        IQueryable<User> query = dbContext.Users;

        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        if (includeUserInfo)
        {
            query = query.Include(user => user.UserInfo);
        }

        return dbContext.Database.IsNpgsql()
            ? query.FirstOrDefaultAsync(user => user.Email == normalizedEmail, cancellationToken)
            : query.FirstOrDefaultAsync(user => user.Email.ToLower() == normalizedEmail, cancellationToken);
    }
}
