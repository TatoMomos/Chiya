using Chiya.Api.Exceptions;

namespace Chiya.Api.Pagination;

public static class CursorPaging
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;

    public static int ValidateLimit(int? limit)
    {
        var resolved = limit ?? DefaultLimit;
        if (resolved is < 1 or > MaxLimit)
        {
            throw new ValidationApiException($"limit must be between 1 and {MaxLimit}", new { field = "limit" });
        }

        return resolved;
    }
}
