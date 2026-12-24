using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Chiya.Api.Data;
using Chiya.Api.Exceptions;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Chiya.Api.Tests;

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}

/// <summary>
/// Runs the real API against a throwaway PostGIS container shared by all integration tests.
/// Tests stay independent by creating their own users and places rather than resetting the database.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgis/postgis:16-3.4").Build();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChiyaDbContext>();

        // Never migrate or write to a developer's own database if the override below stops working.
        var actual = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        if (actual.Host != _database.Hostname || actual.Port != _database.GetMappedPublicPort(PostgreSqlBuilder.PostgreSqlPort))
        {
            throw new InvalidOperationException("Tests are not pointed at the test container.");
        }

        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // enables /v1/dev/login
        builder.UseSetting("ConnectionStrings:ChiyaDb", _database.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Error");
        builder.ConfigureTestServices(services =>
            services.AddKeyedScoped<IExternalIdentityVerifier, FakeGoogleVerifier>("google"));
    }

    /// <summary>Creates a new user and returns a client signed in as them.</summary>
    public async Task<TestUser> CreateUserAsync()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/v1/dev/login", new { username = $"user-{Guid.NewGuid():N}" });
        var auth = await response.ReadAsync();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return new TestUser(client, auth.GetProperty("user").GetProperty("id").GetGuid(), auth.GetProperty("refreshToken").GetString()!);
    }
}

/// <summary>Accepts tokens of the form "id|email|name", so sign-in can be tested without Google.</summary>
public class FakeGoogleVerifier : IExternalIdentityVerifier
{
    public Task<ExternalIdentity> VerifyAsync(string token, CancellationToken cancellationToken = default)
    {
        var parts = token.Split('|');
        return parts.Length == 3
            ? Task.FromResult(new ExternalIdentity(parts[0], parts[1], parts[2]))
            : throw new UnauthorizedApiException("Invalid Google ID token");
    }
}
