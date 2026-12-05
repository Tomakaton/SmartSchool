namespace SmartSchool.API.Contracts.Common;

public static class PaginationDefaults
{
    public const int DefaultPage = 1;
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;

    public static (int Page, int Limit) Normalize(int page, int limit) => (
        page < DefaultPage ? DefaultPage : page,
        limit < 1 ? DefaultLimit : Math.Min(limit, MaxLimit));

    public static bool TryGetOffset(
        int page,
        int limit,
        int totalCount,
        out int offset,
        out int normalizedLimit)
    {
        var (normalizedPage, clampedLimit) = Normalize(page, limit);
        normalizedLimit = clampedLimit;

        if (totalCount <= 0)
        {
            offset = 0;
            return false;
        }

        var rawOffset = (long)(normalizedPage - 1) * clampedLimit;
        if (rawOffset >= totalCount)
        {
            offset = 0;
            return false;
        }

        offset = (int)rawOffset;
        return true;
    }
}
