using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Chiya.Api.Tests;

public record TestUser(HttpClient Client, Guid Id, string RefreshToken)
{
    public Task<HttpResponseMessage> GetAsync(string path) => Client.GetAsync($"/v1{path}");

    public Task<HttpResponseMessage> PostAsync(string path, object? body = null) => Client.PostAsJsonAsync($"/v1{path}", body ?? new { });

    public Task<HttpResponseMessage> PutAsync(string path, object body) => Client.PutAsJsonAsync($"/v1{path}", body);

    public Task<HttpResponseMessage> DeleteAsync(string path) => Client.DeleteAsync($"/v1{path}");

    public Task<HttpResponseMessage> FollowAsync(TestUser other) => PostAsync($"/social/follow/{other.Id}");

    public Task<HttpResponseMessage> LikeAsync(string targetType, Guid targetId) => PostAsync("/likes", new { targetType, targetId });

    public Task<HttpResponseMessage> SubmitPlaceAsync(string name, double lat, double lng) =>
        PostAsync("/places", new { name, category = "restaurant", location = new { lat, lng } });

    public async Task<Guid> CreatePlaceAsync() =>
        await (await SubmitPlaceAsync($"Place {Guid.NewGuid():N}", 27.7172, 85.3240)).ReadIdAsync();

    public async Task<Guid> CreateReviewAsync(Guid placeId, decimal rating = 4, bool isPublic = true, string date = "2026-08-01") =>
        await (await PostAsync("/reviews", new { placeId, rating, date, reviewMessage = "Good momo", sharePublicly = isPublic })).ReadIdAsync();

    public async Task<Guid> CreateListAsync(bool isPublic) =>
        await (await PostAsync("/lists", new { name = "Best momo", isPublic })).ReadIdAsync();
}

public static class ResponseExtensions
{
    /// <summary>Checks the status code and returns the JSON body.</summary>
    public static async Task<JsonElement> ReadAsync(this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected} but got {response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<JsonElement>(body);
    }

    public static async Task<Guid> ReadIdAsync(this HttpResponseMessage response) =>
        (await response.ReadAsync(HttpStatusCode.Created)).GetProperty("id").GetGuid();

    /// <summary>Checks that a failure has the expected status and uses the API's standard error shape.</summary>
    public static async Task ShouldFailAsync(this HttpResponseMessage response, HttpStatusCode status, string errorCode)
    {
        var error = await response.ReadAsync(status);
        Assert.Equal(errorCode, error.GetProperty("error").GetString());
        Assert.False(string.IsNullOrEmpty(error.GetProperty("message").GetString()));
    }
}
