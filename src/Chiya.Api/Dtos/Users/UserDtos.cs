namespace Chiya.Api.Dtos.Users;

public record UserStatsDto(int FollowerCount, int FollowingCount, int VisitedCount, decimal AvgRatingGiven);

public record MeProfileDto(Guid Id, string Username, string FullName, string? ProfilePicture, UserStatsDto Stats);

public record PublicProfileDto(Guid Id, string Username, string FullName, string? ProfilePicture, UserStatsDto Stats, bool IsFollowedByMe);

public record UpdateProfileRequest(string? FullName, string? ProfilePicture);
