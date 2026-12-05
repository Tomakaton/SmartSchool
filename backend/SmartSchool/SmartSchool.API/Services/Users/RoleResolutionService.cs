using System.Collections.Frozen;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Users;

/// <inheritdoc />
public sealed class RoleResolutionService(
    ApplicationDbContext dbContext,
    IMemoryCache cache,
    TimeProvider timeProvider) : IRoleResolutionService
{
    internal static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(45);
    
    public async Task<IReadOnlySet<string>> GetActiveInstitutionRolesAsync(
        Guid userId,
        Guid institutionId,
        CancellationToken cancellationToken = default)
    {
        var key = InstitutionRolesKey(userId, institutionId);
        if (cache.TryGetValue(key, out IReadOnlySet<string>? cached) && cached is not null)
        {
            return cached;
        }

        var institution = await dbContext.Institutions
            .AsNoTracking()
            .Where(i => i.Id == institutionId)
            .Select(i => new { i.Status, i.TimeZoneId })
            .FirstOrDefaultAsync(cancellationToken);

        IReadOnlySet<string> roles;
        if (institution is null || institution.Status != InstitutionStatus.Active)
        {
            roles = FrozenSet<string>.Empty;
        }
        else
        {
            var today = GetInstitutionToday(timeProvider, institution.TimeZoneId);
            var roleNames = await dbContext.RoleAssignments
                .AsNoTracking()
                .Where(assignment =>
                    assignment.UserId == userId
                    && assignment.InstitutionId == institutionId
                    && assignment.Role.IsActive
                    && assignment.ValidFrom <= today
                    && (assignment.ValidTo == null || assignment.ValidTo >= today))
                .Select(assignment => assignment.Role.Name)
                .ToListAsync(cancellationToken);

            roles = roleNames.ToFrozenSet(StringComparer.Ordinal);
        }

        var evictionToken = GetOrCreateInstitutionEvictionToken(institutionId);
        var entryOptions = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheDuration
        };
        entryOptions.AddExpirationToken(evictionToken);

        cache.Set(key, roles, entryOptions);
        return roles;
    }
    
    public async Task<IReadOnlySet<string>> GetActivePlatformRolesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var key = PlatformRolesKey(userId);
        if (cache.TryGetValue(key, out IReadOnlySet<string>? cached) && cached is not null)
        {
            return cached;
        }

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var roleNames = await dbContext.RoleAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.UserId == userId
                && assignment.InstitutionId == null
                && assignment.Role.IsActive
                && assignment.ValidFrom <= today
                && (assignment.ValidTo == null || assignment.ValidTo >= today))
            .Select(assignment => assignment.Role.Name)
            .ToListAsync(cancellationToken);

        var roles = roleNames.ToFrozenSet(StringComparer.Ordinal);
        cache.Set(key, roles, CacheDuration);
        return roles;
    }
    
    public void EvictUserRoles(Guid userId, Guid? institutionId)
    {
        var key = institutionId is { } id
            ? InstitutionRolesKey(userId, id)
            : PlatformRolesKey(userId);

        cache.Remove(key);
    }
    
    public void EvictInstitution(Guid institutionId)
    {
        var tokenKey = InstitutionEvictionTokenKey(institutionId);
        if (cache.TryGetValue(tokenKey, out CancellationTokenSource? cts) && cts is not null)
        {
            cache.Remove(tokenKey);
            cts.Cancel();
            cts.Dispose();
        }
    }

    private IChangeToken GetOrCreateInstitutionEvictionToken(Guid institutionId)
    {
        var tokenKey = InstitutionEvictionTokenKey(institutionId);
        var cts = cache.GetOrCreate(tokenKey, entry =>
        {
            entry.Priority = CacheItemPriority.NeverRemove;
            return new CancellationTokenSource();
        })!;

        return new CancellationChangeToken(cts.Token);
    }

    internal static DateOnly GetInstitutionToday(TimeProvider timeProvider, string timeZoneId)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (!string.IsNullOrWhiteSpace(timeZoneId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var timeZone))
        {
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, timeZone));
        }

        return DateOnly.FromDateTime(utcNow);
    }

    private static string InstitutionRolesKey(Guid userId, Guid institutionId) =>
        $"roles:{userId:N}:{institutionId:N}";

    private static string PlatformRolesKey(Guid userId) =>
        $"roles:{userId:N}:platform";

    private static string InstitutionEvictionTokenKey(Guid institutionId) =>
        $"institution-evict:{institutionId:N}";
}
