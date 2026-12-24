namespace Chiya.Api.Dtos.Social;

public record FollowResponseDto(Guid FollowerId, Guid FollowingId, bool IsFollowing);

public record UserSummaryDto(Guid Id, string Username, string? ProfilePicture, bool IsFollowedByMe);
