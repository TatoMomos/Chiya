using System.Net;
using System.Net.Http.Json;

namespace Chiya.Api.Tests;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFactory api)
{
    [Theory]
    [InlineData("/v1/feed")]
    [InlineData("/v1/users/me")]
    [InlineData("/v1/places/search?q=momo")]
    public async Task Endpoints_require_a_token(string path)
    {
        var response = await api.CreateClient().GetAsync(path);

        await response.ShouldFailAsync(HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Google_login_creates_an_account_once()
    {
        var token = $"{Guid.NewGuid()}|{Guid.NewGuid():N}@example.com|Asha Rai";

        var first = (await (await LoginAsync(token)).ReadAsync()).GetProperty("user");
        var second = (await (await LoginAsync(token)).ReadAsync()).GetProperty("user");

        Assert.True(first.GetProperty("isNewUser").GetBoolean());
        Assert.False(second.GetProperty("isNewUser").GetBoolean());
        Assert.Equal(first.GetProperty("id").GetGuid(), second.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Invalid_google_token_is_rejected()
    {
        await (await LoginAsync("not-a-token")).ShouldFailAsync(HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Refresh_replaces_the_refresh_token()
    {
        var user = await api.CreateUserAsync();

        var refreshed = await (await RefreshAsync(user.RefreshToken)).ReadAsync();

        var newToken = refreshed.GetProperty("refreshToken").GetString()!;
        Assert.NotEqual(user.RefreshToken, newToken);
        await (await RefreshAsync(newToken)).ReadAsync();
    }

    [Fact]
    public async Task Reusing_an_old_refresh_token_ends_every_session()
    {
        var user = await api.CreateUserAsync();
        var refreshed = await (await RefreshAsync(user.RefreshToken)).ReadAsync();
        var newToken = refreshed.GetProperty("refreshToken").GetString()!;

        await (await RefreshAsync(user.RefreshToken)).ShouldFailAsync(HttpStatusCode.Unauthorized, "UNAUTHORIZED");

        await (await RefreshAsync(newToken)).ShouldFailAsync(HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var user = await api.CreateUserAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await user.PostAsync("/auth/logout")).StatusCode);

        await (await RefreshAsync(user.RefreshToken)).ShouldFailAsync(HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    private Task<HttpResponseMessage> LoginAsync(string idToken) =>
        api.CreateClient().PostAsJsonAsync("/v1/auth/login/google", new { idToken });

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        api.CreateClient().PostAsJsonAsync("/v1/auth/refresh", new { refreshToken });
}
