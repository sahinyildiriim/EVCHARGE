using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Auth;
using static EVCharge.Api.Tests.Infrastructure.ApiClient;

namespace EVCharge.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed partial class AuthTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Register_creates_a_driver_and_signs_it_in()
    {
        var email = NewEmail();
        var auth = await _client.RegisterAsync(email, fullName: "  Ayşe Yılmaz  ");

        Assert.Equal("Ayşe Yılmaz", auth.User.FullName);
        Assert.Equal(email, auth.User.Email);
        Assert.Equal([Roles.Driver], auth.User.Roles);
        Assert.Null(auth.User.OperatorId);
        Assert.True(auth.AccessTokenExpiresAt > DateTimeOffset.UtcNow);
        Assert.True(auth.RefreshTokenExpiresAt > auth.AccessTokenExpiresAt);

        var me = await (await _client.SendAsync(Authed(HttpMethod.Get, "/api/me", auth.AccessToken)))
            .ReadAsync<UserProfile>();
        Assert.Equal(auth.User.Id, me.Id);
    }

    [Fact]
    public async Task Register_refuses_an_email_that_is_taken_whatever_its_case()
    {
        var email = NewEmail();
        await _client.RegisterAsync(email);

        var again = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Başka Biri",
            email = email.ToUpperInvariant(),
            password = Password,
            acceptTerms = true,
        });

        await again.ProblemAsync(HttpStatusCode.Conflict, "email_taken");
    }

    [Fact]
    public async Task Register_requires_accepting_the_terms()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Deneme",
            email = NewEmail(),
            password = Password,
            acceptTerms = false,
        });

        var problem = await response.ProblemAsync(HttpStatusCode.BadRequest, "terms_not_accepted");
        Assert.True(problem.GetProperty("errors").TryGetProperty("acceptTerms", out _));
    }

    [Fact]
    public async Task Register_reports_invalid_fields_by_their_json_names()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "",
            email = "e-posta-degil",
            password = "kisa",
            acceptTerms = true,
        });

        var problem = await response.ProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        var errors = problem.GetProperty("errors");
        Assert.Equal("Şifre en az 8 karakter olmalı.", errors.GetProperty("password")[0].GetString());
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("fullName", out _));
    }

    [Fact]
    public async Task Login_does_not_tell_a_wrong_password_from_an_unknown_email()
    {
        var email = NewEmail();
        await _client.RegisterAsync(email);

        var wrongPassword = await _client.LoginAsync(email, "yanlis-sifre");
        var unknownEmail = await _client.LoginAsync(NewEmail(), Password);

        var first = await wrongPassword.ProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        var second = await unknownEmail.ProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.Equal(first.GetProperty("title").GetString(), second.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Login_works_with_the_email_in_any_case()
    {
        var email = NewEmail();
        await _client.RegisterAsync(email);

        var auth = await (await _client.LoginAsync($"  {email.ToUpperInvariant()} ")).ReadAsync<AuthResponse>();
        Assert.Equal(email, auth.User.Email);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_one()
    {
        var email = NewEmail();
        await _client.RegisterAsync(email);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await (await _client.LoginAsync(email, "yanlis-sifre"))
                .ProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        }

        await (await _client.LoginAsync(email, "yanlis-sifre")).ProblemAsync(HttpStatusCode.Locked, "account_locked");
        await (await _client.LoginAsync(email)).ProblemAsync(HttpStatusCode.Locked, "account_locked");
    }

    [Fact]
    public async Task A_successful_login_resets_the_failed_attempts()
    {
        var email = NewEmail();
        await _client.RegisterAsync(email);

        for (var round = 0; round < 2; round++)
        {
            for (var attempt = 0; attempt < 4; attempt++)
            {
                await _client.LoginAsync(email, "yanlis-sifre");
            }

            Assert.Equal(HttpStatusCode.OK, (await _client.LoginAsync(email)).StatusCode);
        }
    }

    [Fact]
    public async Task Refresh_rotates_the_token_pair()
    {
        var first = await _client.RegisterAsync();

        var second = await (await _client.RefreshAsync(first.RefreshToken)).ReadAsync<AuthResponse>();

        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.NotEqual(first.AccessToken, second.AccessToken);
        Assert.Equal(first.User.Id, second.User.Id);
        var me = await _client.SendAsync(Authed(HttpMethod.Get, "/api/me", second.AccessToken));
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Reusing_a_rotated_refresh_token_signs_out_every_session()
    {
        var stolen = await _client.RegisterAsync();
        var current = await (await _client.RefreshAsync(stolen.RefreshToken)).ReadAsync<AuthResponse>();

        // The old token shows up again: someone else has a copy.
        await (await _client.RefreshAsync(stolen.RefreshToken))
            .ProblemAsync(HttpStatusCode.Unauthorized, "invalid_refresh_token");

        // So the legitimate, newer token no longer works either.
        await (await _client.RefreshAsync(current.RefreshToken))
            .ProblemAsync(HttpStatusCode.Unauthorized, "invalid_refresh_token");
    }

    [Fact]
    public async Task Only_one_of_two_simultaneous_refreshes_with_the_same_token_succeeds()
    {
        var auth = await _client.RegisterAsync();

        var results = await Task.WhenAll(
            _client.RefreshAsync(auth.RefreshToken),
            _client.RefreshAsync(auth.RefreshToken));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_rejects_an_unknown_token()
    {
        await (await _client.RefreshAsync("boyle-bir-anahtar-yok"))
            .ProblemAsync(HttpStatusCode.Unauthorized, "invalid_refresh_token");
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var auth = await _client.RegisterAsync();

        var logout = await _client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = auth.RefreshToken });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        await (await _client.RefreshAsync(auth.RefreshToken))
            .ProblemAsync(HttpStatusCode.Unauthorized, "invalid_refresh_token");
    }

    [Fact]
    public async Task Protected_endpoints_need_a_valid_access_token()
    {
        await (await _client.GetAsync("/api/me")).ProblemAsync(HttpStatusCode.Unauthorized, "unauthenticated");

        var forged = await _client.SendAsync(Authed(HttpMethod.Get, "/api/me", "eyJhbGciOiJub25lIn0.e30."));
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
    }

    [Fact]
    public async Task The_access_token_carries_the_user_id_and_roles()
    {
        var auth = await _client.RegisterAsync();

        var payload = auth.AccessToken.Split('.')[1];
        var json = Convert.FromBase64String(payload.Replace('-', '+').Replace('_', '/')
            .PadRight(payload.Length + (4 - payload.Length % 4) % 4, '='));
        var claims = JsonDocument.Parse(json).RootElement;

        Assert.Equal(auth.User.Id.ToString(), claims.GetProperty("sub").GetString());
        Assert.Equal(Roles.Driver, claims.GetProperty("role").GetString());
        Assert.Equal("evcharge-api", claims.GetProperty("iss").GetString());
    }

    [Fact]
    public async Task Forgot_password_answers_the_same_for_an_unknown_email_and_sends_nothing()
    {
        var email = NewEmail();

        var response = await _client.PostAsJsonAsync("/api/auth/forgot-password", new { email });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(factory.Emails.SentTo(email));
    }

    [Fact]
    public async Task Password_reset_with_the_emailed_code_sets_the_new_password_and_signs_out()
    {
        var email = NewEmail();
        var auth = await _client.RegisterAsync(email);

        await _client.PostAsJsonAsync("/api/auth/forgot-password", new { email });
        var code = ResetCode(factory.Emails.SentTo(email).Single().Body);

        var reset = await _client.PostAsJsonAsync("/api/auth/reset-password",
            new { email, token = code, newPassword = "yepyeni-sifre-1" });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        await (await _client.LoginAsync(email)).ProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.Equal(HttpStatusCode.OK, (await _client.LoginAsync(email, "yepyeni-sifre-1")).StatusCode);
        await (await _client.RefreshAsync(auth.RefreshToken))
            .ProblemAsync(HttpStatusCode.Unauthorized, "invalid_refresh_token");
    }

    [Fact]
    public async Task Wrong_reset_codes_count_towards_the_lockout()
    {
        var email = NewEmail();
        await _client.RegisterAsync(email);
        await _client.PostAsJsonAsync("/api/auth/forgot-password", new { email });
        var code = ResetCode(factory.Emails.SentTo(email).Single().Body);
        var wrong = code == "000000" ? "111111" : "000000";

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await (await _client.PostAsJsonAsync("/api/auth/reset-password",
                    new { email, token = wrong, newPassword = "yepyeni-sifre-1" }))
                .ProblemAsync(HttpStatusCode.BadRequest, "invalid_reset_code");
        }

        await _client.PostAsJsonAsync("/api/auth/reset-password",
            new { email, token = wrong, newPassword = "yepyeni-sifre-1" });

        // Locked now: even the right code is refused, so guessing cannot go on.
        await (await _client.PostAsJsonAsync("/api/auth/reset-password",
                new { email, token = code, newPassword = "yepyeni-sifre-1" }))
            .ProblemAsync(HttpStatusCode.Locked, "account_locked");
    }

    private static string ResetCode(string body) => SixDigits().Match(body).Value;

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex SixDigits();
}
