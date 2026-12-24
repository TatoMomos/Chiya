using System.ComponentModel.DataAnnotations;

namespace Chiya.Api.Dtos.Common;

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record CursorPage<T>(IReadOnlyList<T> Items, string? NextCursor);

public record LocationDto([Range(-90.0, 90.0)] double Lat, [Range(-180.0, 180.0)] double Lng);

public record UserRefDto(Guid Id, string Username, string? ProfilePicture);

public record AttributionDto(string RequiredMark, string LogoUrl);
