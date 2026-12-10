using System.Net;
using System.Net.Http.Json;
using MemeUp.Api.Features.Auth;
using MemeUp.Api.Features.Game;
using MemeUp.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using static MemeUp.Api.Tests.Infrastructure.ContentBuilder;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class AuthTests(ApiFactory api)
{
    private const string Password = "correct horse battery";

    private readonly HttpClient _anonymous = api.CreateClient();

    private static string NewEmail() => $"learner-{Guid.NewGuid():N}@example.de";

    private async Task<HttpResponseMessage> PostAsync<T>(string path, T body) =>
        await _anonymous.PostAsJsonAsync(path, body, GameClient.Json);

    private async Task<AuthResponse> RegisterAsync(string email, string? displayName = null) =>
        await GameClient.ReadAsync<AuthResponse>(await PostAsync("/api/auth/register", new RegisterRequest(email, Password, displayName)));

    private static async Task<string?> ProblemTypeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>())?.Type?.Replace("https://memeup.de/problems/", "", StringComparison.Ordinal);

    [Fact]
    public async Task Guest_gets_tokens_and_is_reported_as_guest()
    {
        var (game, auth) = await api.SignInAsGuestAsync();

        var me = await GameClient.ReadAsync<AccountDto>(await game.Http.GetAsync("/api/auth/me"));

        Assert.True(me.IsGuest);
        Assert.Null(me.Email);
        Assert.StartsWith("Gast ", me.PublicName, StringComparison.Ordinal);
        Assert.Equal(auth.Account.Id, me.Id);
    }

    [Fact]
    public async Task Registered_learner_can_sign_in_with_email_and_password()
    {
        var email = NewEmail();
        var registered = await RegisterAsync(email, "Lena");

        var login = await GameClient.ReadAsync<AuthResponse>(await PostAsync("/api/auth/login", new LoginRequest(email.ToUpperInvariant(), Password)));
        var me = await GameClient.ReadAsync<AccountDto>(await api.CreateBearerClient(login.AccessToken).GetAsync("/api/auth/me"));

        Assert.Equal(registered.Account.Id, me.Id);
        Assert.Equal(("Lena", false), (me.PublicName, me.IsGuest));
    }

    [Fact]
    public async Task Email_can_only_be_registered_once_regardless_of_case()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var again = await PostAsync("/api/auth/register", new RegisterRequest(email.ToUpperInvariant(), Password, null));

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("email-taken", await ProblemTypeAsync(again));
    }

    [Theory]
    [InlineData("short", "password", "PasswordTooShort")]
    [InlineData(Password, "email", "InvalidEmail")]
    public async Task Invalid_registration_returns_field_errors(string password, string field, string code)
    {
        var email = field == "email" ? "not-an-email" : NewEmail();

        var response = await PostAsync("/api/auth/register", new RegisterRequest(email, password, null));
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(code, problem!.Errors[field]);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var wrongPassword = await PostAsync("/api/auth/login", new LoginRequest(email, "wrong password!"));
        var unknownEmail = await PostAsync("/api/auth/login", new LoginRequest(NewEmail(), Password));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await ProblemTypeAsync(wrongPassword), await ProblemTypeAsync(unknownEmail));
    }

    [Fact]
    public async Task Five_failed_sign_ins_lock_the_account()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        for (var i = 0; i < 5; i++)
        {
            await PostAsync("/api/auth/login", new LoginRequest(email, "wrong password!"));
        }

        var correct = await PostAsync("/api/auth/login", new LoginRequest(email, Password));

        Assert.Equal(HttpStatusCode.TooManyRequests, correct.StatusCode);
        Assert.Equal("account-locked", await ProblemTypeAsync(correct));
    }

    [Fact]
    public async Task Refresh_rotates_and_reusing_an_old_token_revokes_the_whole_family()
    {
        var first = await RegisterAsync(NewEmail());

        var second = await GameClient.ReadAsync<AuthResponse>(await PostAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken)));
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);

        var replayed = await PostAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
        var legitimateNext = await PostAsync("/api/auth/refresh", new RefreshRequest(second.RefreshToken));

        Assert.Equal(HttpStatusCode.Unauthorized, replayed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, legitimateNext.StatusCode);
    }

    [Fact]
    public async Task Sessions_on_other_devices_survive_a_reuse_on_one_device()
    {
        var email = NewEmail();
        var phone = await RegisterAsync(email);
        var laptop = await GameClient.ReadAsync<AuthResponse>(await PostAsync("/api/auth/login", new LoginRequest(email, Password)));

        await PostAsync("/api/auth/refresh", new RefreshRequest(phone.RefreshToken));
        await PostAsync("/api/auth/refresh", new RefreshRequest(phone.RefreshToken)); // reuse → phone family revoked

        var laptopRefresh = await PostAsync("/api/auth/refresh", new RefreshRequest(laptop.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, laptopRefresh.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var auth = await RegisterAsync(NewEmail());

        var logout = await PostAsync("/api/auth/logout", new RefreshRequest(auth.RefreshToken));
        var refresh = await PostAsync("/api/auth/refresh", new RefreshRequest(auth.RefreshToken));

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Access_token_expires_after_its_lifetime()
    {
        var auth = await RegisterAsync(NewEmail());
        var client = api.CreateBearerClient(auth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        api.Clock.Advance(TimeSpan.FromMinutes(16));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Completing_registration_keeps_guest_progress_and_ends_guest_sessions()
    {
        var task = Choice(p1: 10);
        var theme = Theme(Level(task));
        await api.SeedAsync(db => db.Themes.Add(theme));
        var (guestGame, guest) = await api.SignInAsGuestAsync();
        var delivery = await guestGame.StartOkAsync(theme.Levels[0].Id);
        await guestGame.AnswerCorrectlyAsync(delivery.Task!, task);

        var email = NewEmail();
        var completed = await GameClient.ReadAsync<AuthResponse>(await guestGame.Http.PostAsJsonAsync(
            "/api/auth/complete-registration", new RegisterRequest(email, Password, "Max"), GameClient.Json));

        Assert.Equal((guest.Account.Id, false, "Max"), (completed.Account.Id, completed.Account.IsGuest, completed.Account.PublicName));

        var registered = new GameClient(api.CreateBearerClient(completed.AccessToken));
        var themes = await GameClient.ReadAsync<List<ThemeSummary>>(await registered.Http.GetAsync("/api/game/themes"));
        Assert.Equal(10, themes.Single(t => t.Id == theme.Id).Score);

        var oldGuestRefresh = await PostAsync("/api/auth/refresh", new RefreshRequest(guest.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, oldGuestRefresh.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync("/api/auth/login", new LoginRequest(email, Password))).StatusCode);
    }

    [Fact]
    public async Task Only_guests_can_complete_registration()
    {
        var auth = await RegisterAsync(NewEmail());

        var response = await api.CreateBearerClient(auth.AccessToken).PostAsJsonAsync(
            "/api/auth/complete-registration", new RegisterRequest(NewEmail(), Password, null), GameClient.Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("not-a-guest", await ProblemTypeAsync(response));
    }

    [Fact]
    public async Task Password_requirements_are_published_for_the_sign_up_form()
    {
        var requirements = await _anonymous.GetFromJsonAsync<PasswordRequirements>("/api/auth/password-requirements");

        Assert.Equal(8, requirements!.MinLength);
        Assert.False(requirements.RequireDigit);
    }

    [Fact]
    public async Task Auth_endpoints_are_rate_limited_per_client()
    {
        using var strict = api.WithWebHostBuilder(b => b.UseSetting("RateLimiting:AuthPermitPerMinute", "2"));
        var client = strict.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            statuses.Add((await client.PostAsync("/api/auth/guest", null)).StatusCode);
        }

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], statuses);
    }
}
