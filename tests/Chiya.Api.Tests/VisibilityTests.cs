using System.Net;

namespace Chiya.Api.Tests;

/// <summary>Private reviews are visible to their author and followers; private lists only to their owner.</summary>
[Collection(ApiCollection.Name)]
public class VisibilityTests(ApiFactory api)
{
    [Fact]
    public async Task Strangers_cannot_see_or_react_to_a_private_review()
    {
        var author = await api.CreateUserAsync();
        var stranger = await api.CreateUserAsync();
        var reviewId = await author.CreateReviewAsync(await author.CreatePlaceAsync(), isPublic: false);
        var commentId = await (await author.PostAsync($"/reviews/{reviewId}/comments", new { text = "Note" })).ReadIdAsync();

        HttpResponseMessage[] attempts =
        [
            await stranger.GetAsync($"/reviews/{reviewId}"),
            await stranger.GetAsync($"/reviews/{reviewId}/comments"),
            await stranger.PostAsync($"/reviews/{reviewId}/comments", new { text = "Hi" }),
            await stranger.LikeAsync("review", reviewId),
            await stranger.LikeAsync("comment", commentId),
        ];

        foreach (var attempt in attempts)
        {
            await attempt.ShouldFailAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        }
    }

    [Fact]
    public async Task Followers_can_see_and_react_to_a_private_review()
    {
        var author = await api.CreateUserAsync();
        var follower = await api.CreateUserAsync();
        var reviewId = await author.CreateReviewAsync(await author.CreatePlaceAsync(), isPublic: false);
        await (await follower.FollowAsync(author)).ReadAsync();

        await (await follower.GetAsync($"/reviews/{reviewId}")).ReadAsync();
        await (await follower.PostAsync($"/reviews/{reviewId}/comments", new { text = "Hi" })).ReadIdAsync();
        await (await follower.LikeAsync("review", reviewId)).ReadAsync();
    }

    [Fact]
    public async Task A_like_can_be_removed_after_losing_access()
    {
        var author = await api.CreateUserAsync();
        var follower = await api.CreateUserAsync();
        var reviewId = await author.CreateReviewAsync(await author.CreatePlaceAsync(), isPublic: false);
        await follower.FollowAsync(author);
        await (await follower.LikeAsync("review", reviewId)).ReadAsync();
        await follower.DeleteAsync($"/social/follow/{author.Id}");

        var result = await (await follower.DeleteAsync($"/likes?targetType=review&targetId={reviewId}")).ReadAsync();

        Assert.False(result.GetProperty("isLikedByMe").GetBoolean());
    }

    [Fact]
    public async Task Private_reviews_are_left_out_of_a_strangers_view_of_a_place()
    {
        var author = await api.CreateUserAsync();
        var stranger = await api.CreateUserAsync();
        var placeId = await author.CreatePlaceAsync();
        var publicId = await author.CreateReviewAsync(placeId);
        await author.CreateReviewAsync(placeId, isPublic: false);

        var page = await (await stranger.GetAsync($"/places/{placeId}/reviews")).ReadAsync();

        var visible = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(publicId, visible.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Private_lists_are_hidden_from_everyone_else()
    {
        var owner = await api.CreateUserAsync();
        var stranger = await api.CreateUserAsync();
        var listId = await owner.CreateListAsync(isPublic: false);

        await (await owner.GetAsync($"/lists/{listId}")).ReadAsync();
        await (await stranger.GetAsync($"/lists/{listId}")).ShouldFailAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await stranger.LikeAsync("list", listId)).ShouldFailAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Only_the_owner_can_edit_or_delete()
    {
        var owner = await api.CreateUserAsync();
        var other = await api.CreateUserAsync();
        var reviewId = await owner.CreateReviewAsync(await owner.CreatePlaceAsync());
        var listId = await owner.CreateListAsync(isPublic: true);
        var commentId = await (await owner.PostAsync($"/reviews/{reviewId}/comments", new { text = "Mine" })).ReadIdAsync();

        HttpResponseMessage[] attempts =
        [
            await other.PutAsync($"/reviews/{reviewId}", new { rating = 1 }),
            await other.DeleteAsync($"/reviews/{reviewId}"),
            await other.PutAsync($"/comments/{commentId}", new { text = "Changed" }),
            await other.DeleteAsync($"/comments/{commentId}"),
            await other.PutAsync($"/lists/{listId}", new { name = "Changed" }),
            await other.DeleteAsync($"/lists/{listId}"),
        ];

        foreach (var attempt in attempts)
        {
            await attempt.ShouldFailAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
        }
    }
}
