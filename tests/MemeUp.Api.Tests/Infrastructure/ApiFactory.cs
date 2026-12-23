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

    public const string AnalysisReply = """
        {"isMeme":true,"isGerman":true,"transcript":"Wenn der Zug pünktlich kommt","scene":"A man stares at a train in disbelief.","recognisedSource":null,"safety":{"category":"None","severity":"None","reason":null}}
        """;

    public const string CardReply = """
        {"transcript":"Wenn der Zug pünktlich kommt",
         "en":{"translation":"When the train arrives on time","humour":"Deutsche Bahn is famously late, so a punctual train is a miracle.","kulturnotiz":"Delays are a national running joke."},
         "uk":{"translation":"Коли потяг приходить вчасно","humour":"Deutsche Bahn славиться запізненнями.","kulturnotiz":null},
         "de":{"translation":"Wenn der Zug pünktlich kommt","humour":"Die Bahn ist oft zu spät. Ein pünktlicher Zug ist eine Sensation.","kulturnotiz":null},
         "vocabulary":[{"term":"pünktlich","meaning":"on time","note":null}],
         "grammarFocus":"wenn-clause with verb at the end","cefrLevel":"B1","sourceUncertain":false}
        """;

    public const string TasksReply = """
        {"tasks":[
          {"type":"TextChoice","prompt":"Was bedeutet „pünktlich“?","options":[{"label":"on time","isCorrect":true,"correctAnswer":null},{"label":"late","isCorrect":false,"correctAnswer":null},{"label":"full","isCorrect":false,"correctAnswer":null}],"explanation":{"en":"Trains are rarely on time.","uk":"Потяги рідко приходять вчасно.","de":"Züge sind selten pünktlich."}},
          {"type":"GapFill","prompt":"Wenn der Zug ___ kommt.","options":[{"label":"___","isCorrect":false,"correctAnswer":"pünktlich"}],"explanation":{"en":"The punchline word.","uk":"Ключове слово жарту.","de":"Das Wort der Pointe."}},
          {"type":"Matching","prompt":"Was passt zusammen?","options":[{"label":"Zug","isCorrect":false,"correctAnswer":"train"},{"label":"pünktlich","isCorrect":false,"correctAnswer":"on time"}],"explanation":{"en":"Both words are in the meme.","uk":"Обидва слова є в мемі.","de":"Beide Wörter stehen im Meme."}},
          {"type":"CaptionIt","prompt":"Schreib eine neue Bildunterschrift zum Meme.","options":[],"explanation":{"en":"A caption keeps the joke about lateness.","uk":"Підпис зберігає жарт про запізнення.","de":"Die Unterschrift behält den Witz über Verspätung."},"rubric":"In German; keeps the joke that DB trains are late.","referenceAnswer":"Ein pünktlicher ICE? Ich muss träumen."}
        ]}
        """;

    /// <summary>Stand-ins for the vision, Meme Card and task models; tests can script other answers.</summary>
    public ScriptedChatClient Analysis { get; } = new(_ => AnalysisReply);

    public ScriptedChatClient Cards { get; } = new(_ => CardReply);

    public ScriptedChatClient Tasks { get; } = new(_ => TasksReply);

    public const string Approve = """{"approve":true,"problems":[]}""";

    public ScriptedChatClient Critic { get; } = new(_ => Approve);

    public const string GradePass = """{"score":85,"feedback":"Nice: the caption keeps the joke about late trains.","correction":null}""";

    /// <summary>Stand-in for the Free-Answer grading model.</summary>
    public ScriptedChatClient Grader { get; } = new(_ => GradePass);

    public ScriptedImageGenerator Images { get; } = new();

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

    /// <summary>What the Worker does: claim queued Pipeline Runs and execute them until the queue is empty.</summary>
    public async Task DrainPipelineAsync()
    {
        while (true)
        {
            await using var scope = Services.CreateAsyncScope();
            var run = await scope.ServiceProvider.GetRequiredService<MemeUp.Core.Memes.Pipeline.PipelineDispatcher>().ClaimNextAsync(default);
            if (run is null)
            {
                return;
            }

            await scope.ServiceProvider.GetRequiredService<MemeUp.Core.Memes.Pipeline.MemePipeline>().RunAsync(run, default);
        }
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
        builder.UseSetting("RateLimiting:TakedownPerHour", "100000");
        builder.UseSetting("Media:RootPath", MediaRoot);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            // The last keyed registration wins: the Pipeline talks to scripted models.
            services.AddKeyedSingleton<Microsoft.Extensions.AI.IChatClient>(MemeUp.AI.AiFeature.MemeAnalysis, Analysis);
            services.AddKeyedSingleton<Microsoft.Extensions.AI.IChatClient>(MemeUp.AI.AiFeature.CardGeneration, Cards);
            services.AddKeyedSingleton<Microsoft.Extensions.AI.IChatClient>(MemeUp.AI.AiFeature.TaskGeneration, Tasks);
            services.AddKeyedSingleton<Microsoft.Extensions.AI.IChatClient>(MemeUp.AI.AiFeature.Critic, Critic);
            services.AddKeyedSingleton<Microsoft.Extensions.AI.IChatClient>(MemeUp.AI.AiFeature.AnswerGrading, Grader);
#pragma warning disable MEAI001
            services.AddKeyedSingleton<Microsoft.Extensions.AI.IImageGenerator>(MemeUp.AI.AiFeature.Illustration, Images);
#pragma warning restore MEAI001
        });
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
