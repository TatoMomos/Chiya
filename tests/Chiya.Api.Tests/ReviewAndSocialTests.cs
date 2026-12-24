using System.Net;

namespace Chiya.Api.Tests;

[Collection(ApiCollection.Name)]
public class ReviewAndSocialTests(ApiFactory api)
{
    [Fact]
    public async Task Place_rating_follows_its_reviews()
    {
        var user = await api.CreateUserAsync();
        var placeId = await user.CreatePlaceAsync();
        await user.CreateReviewAsync(placeId, rating: 5);
        var second = await user.CreateReviewAsync(placeId, rating: 2);
        await AssertRatingAsync(user, placeId, 3.5m, 2);

        await (await user.PutAsync($"/reviews/{second}", new { rating = 4 })).ReadAsync();
        await AssertRatingAsync(user, placeId, 4.5m, 2);

        await user.DeleteAsync($"/reviews/{second}");
        await AssertRatingAsync(user, placeId, 5m, 1);
    }

    [Fact]
    public async Task Liking_and_unliking_twice_counts_once()
    {
        var user = await api.CreateUserAsync();
        var reviewId = await user.CreateReviewAsync(await user.CreatePlaceAsync());

        await user.LikeAsync("review", reviewId);
        var liked = await (await user.LikeAsync("review", reviewId)).ReadAsync();
        Assert.Equal(1, liked.GetProperty("totalLikes").GetInt32());

        await user.DeleteAsync($"/likes?targetType=review&targetId={reviewId}");
        var unliked = await (await user.DeleteAsync($"/likes?targetType=review&targetId={reviewId}")).ReadAsync();
        Assert.Equal(0, unliked.GetProperty("totalLikes").GetInt32());
    }

    [Fact]
    public async Task Unliking_something_that_does_not_exist_returns_not_found()
    {
        var user = await api.CreateUserAsync();

        await (await user.DeleteAsync($"/likes?targetType=review&targetId={Guid.NewGuid()}")).ShouldFailAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Following_updates_both_profiles()
    {
        var follower = await api.CreateUserAsync();
        var followed = await api.CreateUserAsync();

        await follower.FollowAsync(followed);
        await follower.FollowAsync(followed);

        var followerStats = (await (await follower.GetAsync("/users/me")).ReadAsync()).GetProperty("stats");
        var followedStats = (await (await followed.GetAsync("/users/me")).ReadAsync()).GetProperty("stats");
        Assert.Equal(1, followerStats.GetProperty("followingCount").GetInt32());
        Assert.Equal(1, followedStats.GetProperty("followerCount").GetInt32());
    }

    [Fact]
    public async Task Users_cannot_follow_themselves()
    {
        var user = await api.CreateUserAsync();

        await (await user.FollowAsync(user)).ShouldFailAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task Feed_pages_through_followed_reviews_newest_first_without_gaps_or_repeats()
    {
        var author = await api.CreateUserAsync();
        var reader = await api.CreateUserAsync();
        var placeId = await author.CreatePlaceAsync();
        var expected = new List<Guid>();
        // The last three share a date, so the paging has to fall back to the creation time.
        foreach (var date in new[] { "2026-08-01", "2026-08-02", "2026-08-03", "2026-08-03", "2026-08-03" })
        {
            expected.Insert(0, await author.CreateReviewAsync(placeId, date: date));
        }

        // A review by someone the reader doesn't follow must not appear.
        await (await api.CreateUserAsync()).CreateReviewAsync(placeId);
        await reader.FollowAsync(author);

        var actual = new List<Guid>();
        string? cursor = null;
        do
        {
            var page = await (await reader.GetAsync($"/feed?limit=2&cursor={cursor}")).ReadAsync();
            actual.AddRange(page.GetProperty("items").EnumerateArray().Select(r => r.GetProperty("id").GetGuid()));
            cursor = page.TryGetProperty("nextCursor", out var next) ? next.GetString() : null;
        } while (cursor is not null && actual.Count <= expected.Count);

        Assert.Equal(expected, actual);
    }

    private static async Task AssertRatingAsync(TestUser user, Guid placeId, decimal rating, int reviews)
    {
        var place = await (await user.GetAsync($"/places/{placeId}")).ReadAsync();
        Assert.Equal(rating, place.GetProperty("aggregateRating").GetDecimal());
        Assert.Equal(reviews, place.GetProperty("totalReviews").GetInt32());
    }
}
