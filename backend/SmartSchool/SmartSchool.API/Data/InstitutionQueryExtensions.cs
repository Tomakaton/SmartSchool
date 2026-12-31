using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Data;

/// <summary>
/// Reusable institution-scoped queries and date helpers.
/// </summary>
public static class InstitutionQueryExtensions
{
    /// <summary>
    /// Resolves today's calendar date in the institution's configured time zone, or <c>null</c> if
    /// the institution does not exist.
    /// </summary>
    public static async Task<DateOnly?> GetInstitutionTodayAsync(
        this ApplicationDbContext dbContext,
        Guid institutionId,
        TimeProvider timeProvider,
        CancellationToken cancellationToken = default)
    {
        var timeZoneId = await dbContext.Institutions
            .AsNoTracking()
            .Where(institution => institution.Id == institutionId)
            .Select(institution => institution.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken);

        return timeZoneId is null
            ? null
            : RoleResolutionService.GetInstitutionToday(timeProvider, timeZoneId);
    }
}
