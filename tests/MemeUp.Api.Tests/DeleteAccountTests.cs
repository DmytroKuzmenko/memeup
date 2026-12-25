using System.Net;
using System.Net.Http.Json;
using MemeUp.Api.Features.Auth;
using MemeUp.Api.Features.Curator;
using MemeUp.Api.Features.Takedown;
using MemeUp.Api.Tests.Infrastructure;
using MemeUp.Core.Memes;
using MemeUp.Core.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static MemeUp.Api.Tests.Infrastructure.ContentBuilder;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class DeleteAccountTests(ApiFactory api)
{
    private const string Password = "correct horse battery";

    /// <summary>Every table that can hold a Learner's data (docs/ACCOUNT-DELETION.md). A new one must be added to both.</summary>
    private static readonly string[] LearnerTables =
    [
        "Accounts", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens", "AttemptLogs",
        "LevelProgress", "RefreshTokens", "TakedownRequests", "TaskAttempts", "TaskProgress",
    ];

    private sealed record Learner(AuthResponse Auth, string Email, HttpClient Client)
    {
        public Guid Id => Auth.Account.Id;
    }

    [Fact]
    public async Task Deleting_removes_the_learner_from_every_table_and_leaves_others_untouched()
    {
        var (curator, meme, _) = await api.PlayableMemeAsync();
        var leaving = await LearnerWithDataAsync("Lena Leaving", meme.Id);
        var staying = await LearnerWithDataAsync("Stefan Staying", meme.Id);

        // Guards the test itself: the data to delete is really there, in exactly the documented tables.
        Assert.Equal(LearnerTables, (await RowsMentioningAsync(leaving.Id.ToString())).Keys);
        var othersBefore = await RowsMentioningAsync(staying.Id.ToString());
        Assert.Equal(LearnerTables, othersBefore.Keys);

        var response = await DeleteAsync(leaving.Client, new DeleteAccountRequest(true, Password));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        foreach (var trace in new[] { leaving.Id.ToString(), leaving.Email, "Lena Leaving", "Report by Lena Leaving", "contact-" + leaving.Email })
        {
            Assert.Empty(await RowsMentioningAsync(trace));
        }

        Assert.Equal(othersBefore, await RowsMentioningAsync(staying.Id.ToString()));
        Assert.Equal(HttpStatusCode.OK, (await staying.Client.GetAsync("/api/auth/me")).StatusCode);

        // The report itself still waits for a Curator: without it the Meme would stay hidden for good.
        var reports = await api.QueryAsync(db => db.TakedownRequests.AsNoTracking().Where(r => r.MemeId == meme.Id).ToListAsync());
        var anonymous = Assert.Single(reports, r => r.ReporterId is null);
        Assert.Equal((TakedownReason.Offensive, TakedownStatus.Open, null, null), (anonymous.Reason, anonymous.Status, anonymous.Message, anonymous.Contact));
        var resolved = await curator.PostAsJsonAsync($"/api/curator/memes/{meme.Id}/takedown/resolve",
            new ResolveTakedownRequest(TakedownDecision.Restore, null), GameClient.Json);
        Assert.Equal(2, (await GameClient.ReadAsync<ResolvedTakedownDto>(resolved)).ResolvedRequests);
    }

    [Fact]
    public async Task Sessions_and_tokens_stop_working_at_once_on_every_device()
    {
        var phone = await RegisterAsync("Lena");
        var laptop = await GameClient.ReadAsync<AuthResponse>(await PostAsync("/api/auth/login", new LoginRequest(phone.Email, Password)));
        var laptopClient = api.CreateBearerClient(laptop.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await laptopClient.GetAsync("/api/game/themes")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(phone.Client, new DeleteAccountRequest(true, Password))).StatusCode);

        // The access tokens have not expired; they are refused because the Account is gone.
        foreach (var client in new[] { phone.Client, laptopClient })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/game/themes")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await DeleteAsync(client, new DeleteAccountRequest(true, Password))).StatusCode);
        }

        foreach (var refresh in new[] { phone.Auth.RefreshToken, laptop.RefreshToken })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync("/api/auth/refresh", new RefreshRequest(refresh))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync("/api/auth/login", new LoginRequest(phone.Email, Password))).StatusCode);
        await RegisterAsync("Lena again", phone.Email); // the email is free again
    }

    [Fact]
    public async Task A_report_with_the_token_of_a_deleted_account_is_anonymous()
    {
        var (_, meme, _) = await api.PlayableMemeAsync();
        var learner = await RegisterAsync("Lena");
        await DeleteAsync(learner.Client, new DeleteAccountRequest(true, Password));

        var report = await learner.Client.PostAsJsonAsync($"/api/memes/{meme.Id}/takedown", new ReportMemeRequest(TakedownReason.Other, null, null), GameClient.Json);

        Assert.Equal(HttpStatusCode.Accepted, report.StatusCode);
        Assert.Empty(await RowsMentioningAsync(learner.Id.ToString()));
    }

    [Theory]
    [InlineData(false, Password, "confirm", "ConfirmationRequired")]
    [InlineData(true, "wrong password!", "password", "PasswordMismatch")]
    [InlineData(true, null, "password", "PasswordMismatch")]
    public async Task Nothing_is_deleted_without_confirmation_and_the_right_password(bool confirm, string? password, string field, string code)
    {
        var learner = await RegisterAsync("Lena");

        var response = await DeleteAsync(learner.Client, new DeleteAccountRequest(confirm, password));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(code, (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors[field]);
        Assert.Equal(HttpStatusCode.OK, (await learner.Client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Guessing_the_password_locks_the_account_instead_of_deleting_it()
    {
        var learner = await RegisterAsync("Lena");
        for (var i = 0; i < 5; i++)
        {
            await DeleteAsync(learner.Client, new DeleteAccountRequest(true, "wrong password!"));
        }

        var correct = await DeleteAsync(learner.Client, new DeleteAccountRequest(true, Password));

        Assert.Equal(HttpStatusCode.TooManyRequests, correct.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await learner.Client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task A_learner_cannot_delete_somebody_else()
    {
        var victim = await RegisterAsync("Victim");
        var attacker = await RegisterAsync("Attacker");

        // The request has no field for an Account; naming one anyway changes nothing. The token decides.
        var response = await attacker.Client.PostAsJsonAsync("/api/auth/delete-account",
            new { confirm = true, password = Password, id = victim.Id, accountId = victim.Id, email = victim.Email });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await victim.Client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await attacker.Client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await DeleteAsync(api.CreateClient(), new DeleteAccountRequest(true, Password))).StatusCode);
    }

    [Fact]
    public async Task A_guest_confirms_without_a_password()
    {
        var (guest, auth) = await api.SignInAsGuestAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await DeleteAsync(guest.Http, new DeleteAccountRequest(false, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(guest.Http, new DeleteAccountRequest(true, null))).StatusCode);

        Assert.Empty(await RowsMentioningAsync(auth.Account.Id.ToString()));
    }

    [Fact]
    public async Task A_curator_account_is_refused()
    {
        var curator = await api.SignInAsCuratorAsync();

        var response = await DeleteAsync(curator, new DeleteAccountRequest(true, "curator test password"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await curator.GetAsync("/api/auth/me")).StatusCode);
    }

    private async Task<HttpResponseMessage> PostAsync<T>(string path, T body) =>
        await api.CreateClient().PostAsJsonAsync(path, body, GameClient.Json);

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, DeleteAccountRequest request) =>
        client.PostAsJsonAsync("/api/auth/delete-account", request, GameClient.Json);

    private async Task<Learner> RegisterAsync(string displayName, string? email = null)
    {
        email ??= $"learner-{Guid.NewGuid():N}@example.de";
        var auth = await GameClient.ReadAsync<AuthResponse>(await PostAsync("/api/auth/register", new RegisterRequest(email, Password, displayName)));
        return new Learner(auth, email, api.CreateBearerClient(auth.AccessToken));
    }

    /// <summary>A Learner with rows in every table of <see cref="LearnerTables"/>.</summary>
    private async Task<Learner> LearnerWithDataAsync(string displayName, Guid memeId)
    {
        var first = Choice();
        var theme = Theme(Level(first, Choice()));
        await api.SeedAsync(db => db.Themes.Add(theme));

        var learner = await RegisterAsync(displayName);
        var game = new GameClient(learner.Client);
        var delivery = await game.StartOkAsync(theme.Levels[0].Id);
        await game.AnswerCorrectlyAsync(delivery.Task!, first);
        await game.NextAsync(theme.Levels[0].Id);

        await api.SeedAsync(db =>
        {
            // Not written through the API today, but Identity can hold them. The reports go in directly because the
            // first one already hides the Meme.
            var role = new IdentityRole<Guid>($"role-{learner.Id:N}") { Id = Guid.NewGuid() };
            db.Roles.Add(role);
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = learner.Id, RoleId = role.Id });
            db.UserClaims.Add(new IdentityUserClaim<Guid> { UserId = learner.Id, ClaimType = "test", ClaimValue = "x" });
            db.UserLogins.Add(new IdentityUserLogin<Guid> { UserId = learner.Id, LoginProvider = "test", ProviderKey = learner.Id.ToString() });
            db.UserTokens.Add(new IdentityUserToken<Guid> { UserId = learner.Id, LoginProvider = "test", Name = "test", Value = "x" });
            db.TakedownRequests.Add(new TakedownRequest
            {
                MemeId = memeId,
                Reason = TakedownReason.Offensive,
                Message = $"Report by {displayName}",
                Contact = "contact-" + learner.Email,
                ReporterId = learner.Id,
            });
        });
        return learner;
    }

    /// <summary>
    /// Searches whole rows of every table in the database, so a table or column nobody thought of is found too.
    /// </summary>
    private Task<SortedDictionary<string, string>> RowsMentioningAsync(string text) => api.QueryAsync(async db =>
    {
        var tables = await db.Database
            .SqlQuery<string>($"SELECT table_name::text AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE'")
            .ToListAsync();
        Assert.Contains("GradeCache", tables);

        var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables)
        {
#pragma warning disable EF1002 // the table name comes from the database's own catalogue
            var rows = await db.Database
                .SqlQueryRaw<string>($"SELECT t::text AS \"Value\" FROM \"{table}\" t WHERE t::text ILIKE '%' || {{0}} || '%' ORDER BY 1", text)
                .ToListAsync();
#pragma warning restore EF1002
            if (rows.Count > 0)
            {
                found[table] = string.Join('\n', rows);
            }
        }

        return found;
    });
}
