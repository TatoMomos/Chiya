using System.Net;

namespace Chiya.Api.Tests;

[Collection(ApiCollection.Name)]
public class PlaceTests(ApiFactory api)
{
    [Fact]
    public async Task Search_only_returns_places_within_the_radius()
    {
        var user = await api.CreateUserAsync();
        var key = Guid.NewGuid().ToString("N");
        var near = await (await user.SubmitPlaceAsync($"{key} near", 27.7100, 85.3200)).ReadIdAsync();
        await (await user.SubmitPlaceAsync($"{key} far", 28.2096, 83.9856)).ReadIdAsync(); // Pokhara, ~140 km away

        var result = await (await user.GetAsync($"/places/search?q={key}&lat=27.7105&lng=85.3205&radius=1000")).ReadAsync();

        var place = Assert.Single(result.GetProperty("items").EnumerateArray());
        Assert.Equal(near, place.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_similar_name_nearby_is_rejected_as_a_duplicate()
    {
        var user = await api.CreateUserAsync();
        await (await user.SubmitPlaceAsync("Himalayan Java Coffee", 27.6710, 85.4290)).ReadIdAsync();

        var response = await user.SubmitPlaceAsync("Himalayan Java Cofee", 27.6711, 85.4291);

        await response.ShouldFailAsync(HttpStatusCode.Conflict, "CONFLICT");
    }

    [Fact]
    public async Task The_same_name_far_away_is_allowed()
    {
        var user = await api.CreateUserAsync();
        await (await user.SubmitPlaceAsync("Bajeko Sekuwa", 27.6900, 85.3500)).ReadIdAsync();

        await (await user.SubmitPlaceAsync("Bajeko Sekuwa", 27.7300, 85.3000)).ReadIdAsync();
    }

    [Fact]
    public async Task A_place_is_verified_after_three_other_users_confirm_it()
    {
        var submitter = await api.CreateUserAsync();
        var placeId = await submitter.CreatePlaceAsync();

        var first = await api.CreateUserAsync();
        await (await first.PostAsync($"/places/{placeId}/confirm")).ReadAsync();
        var repeated = await (await first.PostAsync($"/places/{placeId}/confirm")).ReadAsync();
        Assert.Equal(1, repeated.GetProperty("confirmationsCount").GetInt32());

        var second = await (await (await api.CreateUserAsync()).PostAsync($"/places/{placeId}/confirm")).ReadAsync();
        Assert.Equal("pending", second.GetProperty("status").GetString());

        var third = await (await (await api.CreateUserAsync()).PostAsync($"/places/{placeId}/confirm")).ReadAsync();
        Assert.Equal("verified", third.GetProperty("status").GetString());

        var place = await (await submitter.GetAsync($"/places/{placeId}")).ReadAsync();
        Assert.Equal("verified", place.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Submitters_cannot_confirm_their_own_place()
    {
        var submitter = await api.CreateUserAsync();
        var placeId = await submitter.CreatePlaceAsync();

        await (await submitter.PostAsync($"/places/{placeId}/confirm")).ShouldFailAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Theory]
    [InlineData(91, 85)]
    [InlineData(27, 181)]
    public async Task Impossible_coordinates_are_rejected(double lat, double lng)
    {
        var user = await api.CreateUserAsync();

        await (await user.SubmitPlaceAsync("Nowhere", lat, lng)).ShouldFailAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task An_invalid_tag_filter_is_rejected()
    {
        var user = await api.CreateUserAsync();

        await (await user.GetAsync("/places/search?q=momo&tags=abc")).ShouldFailAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }
}
