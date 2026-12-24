using Chiya.Api.Exceptions;

namespace Chiya.Api.Pagination;

public static class OffsetPaging
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Validate(int? page, int? pageSize)
    {
        var resolvedPage = page ?? DefaultPage;
        var resolvedPageSize = pageSize ?? DefaultPageSize;

        if (resolvedPage < 1)
        {
            throw new ValidationApiException("page must be >= 1", new { field = "page" });
        }

        if (resolvedPageSize is < 1 or > MaxPageSize)
        {
            throw new ValidationApiException($"pageSize must be between 1 and {MaxPageSize}", new { field = "pageSize" });
        }

        return (resolvedPage, resolvedPageSize);
    }
}
