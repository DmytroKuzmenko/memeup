using System.Net.Http.Headers;
using System.Net.Http.Json;
using MemeUp.Api.Features.Auth;
using MemeUp.Core.Accounts;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace MemeUp.Api.Tests.Infrastructure;

/// <summary>
/// Runs the real API, including real JWT authentication, against a throwaway PostgreSQL
/// (same image as production) with a controllable clock.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();

    /// <summary>Starts at the real time; tests only move it forward.</summary>
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    /// <summary>A per-run temp directory for uploaded media.</summary>
    public string MediaRoot { get; } = Path.Combine(Path.GetTempPath(), "memeup-tests-media", Guid.NewGuid().ToString("N"));

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MemeUpDbContext>().Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        if (Directory.Exists(MediaRoot))
        {
            Directory.Delete(MediaRoot, recursive: true);
        }
    }

    /// <summary>Creates a Guest through the API and returns a client carrying its access token.</summary>
    public async Task<(GameClient Game, AuthResponse Auth)> SignInAsGuestAsync()
    {
        var auth = await GameClient.ReadAsync<AuthResponse>(await CreateClient().PostAsync("/api/auth/guest", null));
        return (new GameClient(CreateBearerClient(auth.AccessToken)), auth);
    }

    /// <summary>Creates an Account with the Curator role and returns a client signed in as it.</summary>
    public async Task<HttpClient> SignInAsCuratorAsync()
    {
        const string password = "curator test password";
        var email = $"curator-{Guid.NewGuid():N}@memeup.test";

        await using (var scope = Services.CreateAsyncScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            if (!await roles.RoleExistsAsync(Roles.Curator))
            {
                await roles.CreateAsync(new IdentityRole<Guid>(Roles.Curator));
            }

            var accounts = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
            var curator = new Account { Email = email, CreatedAt = Clock.GetUtcNow() };
            curator.UserName = $"curator-{curator.Id:N}";
            await accounts.CreateAsync(curator, password);
            await accounts.AddToRoleAsync(curator, Roles.Curator);
        }

        var login = await CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        var auth = await GameClient.ReadAsync<AuthResponse>(login);
        return CreateBearerClient(auth.AccessToken);
    }

    public HttpClient CreateBearerClient(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    public async Task SeedAsync(Action<MemeUpDbContext> seed)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MemeUpDbContext>();
        seed(db);
        await db.SaveChangesAsync();
    }

    public async Task<T> QueryAsync<T>(Func<MemeUpDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<MemeUpDbContext>());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting($"ConnectionStrings:{DatabaseRegistration.ConnectionName}", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdef");
        builder.UseSetting("RateLimiting:AuthPermitPerMinute", "100000");
        builder.UseSetting("Media:RootPath", MediaRoot);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
