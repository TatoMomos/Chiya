namespace Chiya.Api.Models;

// Deliberately minimal per backend-spec §4.1 — auth-related fields (email, external login
// provider ids) live on the ASP.NET Core Identity user, not here. FollowerCount/FollowingCount
// are denormalized counters (§4.5), not arrays, so they're exempt from the no-embedded-array rule.
public class User
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? ProfilePicture { get; set; }
    public int FollowerCount { get; set; }
    public int FollowingCount { get; set; }

    public List<Review> Reviews { get; set; } = [];
    public List<FoodList> FoodLists { get; set; } = [];
}
