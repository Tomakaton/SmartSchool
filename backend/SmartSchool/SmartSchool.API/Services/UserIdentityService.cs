using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;

namespace SmartSchool.API.Services;

/// <inheritdoc />
public sealed class UserIdentityService(ApplicationDbContext dbContext) : IUserIdentityService
{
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
}
