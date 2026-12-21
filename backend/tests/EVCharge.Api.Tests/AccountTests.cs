using System.Net;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Accounts;
using EVCharge.Core.Auth;
using static EVCharge.Api.Tests.Infrastructure.ApiClient;

namespace EVCharge.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class AccountTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Profile_update_changes_the_name_email_and_phone()
    {
        var auth = await _client.RegisterAsync();
        var newEmail = NewEmail("yeni");

        var updated = await (await _client.SendAsync(Authed(HttpMethod.Put, "/api/me", auth.AccessToken,
            new { fullName = "Yeni Ad", email = newEmail, phone = "+90 555 123 45 67" }))).ReadAsync<UserProfile>();

        Assert.Equal("Yeni Ad", updated.FullName);
        Assert.Equal(newEmail, updated.Email);
        Assert.Equal("+90 555 123 45 67", updated.Phone);

        // The new e-mail is the one to sign in with.
        Assert.Equal(HttpStatusCode.OK, (await _client.LoginAsync(newEmail)).StatusCode);
    }

    [Theory]
    [InlineData("05551234567")]
    [InlineData("5551234567")]
    [InlineData("+90(555)123-45-67")]
    public async Task Profile_update_stores_the_phone_in_one_form(string typed)
    {
        var auth = await _client.RegisterAsync();

        var updated = await (await _client.SendAsync(Authed(HttpMethod.Put, "/api/me", auth.AccessToken,
            new { fullName = "Ad", email = auth.User.Email, phone = typed }))).ReadAsync<UserProfile>();

        Assert.Equal("+90 555 123 45 67", updated.Phone);
    }

    [Theory]
    [InlineData("+90 555 123 45 678")] // one digit too many
    [InlineData("555 123 45")] // too few
    [InlineData("+1 555 123 4567")] // not a Turkish number
    [InlineData("5551234567123456789")]
    [InlineData("0555abc1234")]
    public async Task Profile_update_refuses_a_phone_that_is_not_ten_digits(string typed)
    {
        var auth = await _client.RegisterAsync();

        var response = await _client.SendAsync(Authed(HttpMethod.Put, "/api/me", auth.AccessToken,
            new { fullName = "Ad", email = auth.User.Email, phone = typed }));

        var problem = await response.ProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        Assert.True(problem.GetProperty("errors").TryGetProperty("phone", out _));
    }

    [Fact]
    public async Task Profile_update_refuses_another_users_email()
    {
        var other = await _client.RegisterAsync();
        var auth = await _client.RegisterAsync();

        var response = await _client.SendAsync(Authed(HttpMethod.Put, "/api/me", auth.AccessToken,
            new { fullName = "Ad", email = other.User.Email.ToUpperInvariant() }));

        await response.ProblemAsync(HttpStatusCode.Conflict, "email_taken");
    }

    [Fact]
    public async Task Change_password_checks_the_current_one()
    {
        var auth = await _client.RegisterAsync();

        var response = await _client.SendAsync(Authed(HttpMethod.Post, "/api/me/password", auth.AccessToken,
            new { currentPassword = "yanlis-sifre", newPassword = "yepyeni-sifre-1" }));

        var problem = await response.ProblemAsync(HttpStatusCode.BadRequest, "wrong_password");
        Assert.Equal("Mevcut şifre hatalı.", problem.GetProperty("errors").GetProperty("currentPassword")[0].GetString());
    }

    [Fact]
    public async Task Change_password_signs_out_other_sessions_and_keeps_this_one()
    {
        var email = NewEmail();
        var thisDevice = await _client.RegisterAsync(email);
        var otherDevice = await (await _client.LoginAsync(email)).ReadAsync<AuthResponse>();

        var fresh = await (await _client.SendAsync(Authed(HttpMethod.Post, "/api/me/password", thisDevice.AccessToken,
            new { currentPassword = Password, newPassword = "yepyeni-sifre-1" }))).ReadAsync<AuthResponse>();

        await (await _client.RefreshAsync(otherDevice.RefreshToken))
            .ProblemAsync(HttpStatusCode.Unauthorized, "invalid_refresh_token");
        Assert.Equal(HttpStatusCode.OK, (await _client.RefreshAsync(fresh.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.LoginAsync(email, "yepyeni-sifre-1")).StatusCode);
    }

    [Fact]
    public async Task New_accounts_get_the_default_settings()
    {
        var auth = await _client.RegisterAsync();

        var settings = await (await _client.SendAsync(Authed(HttpMethod.Get, "/api/me/settings", auth.AccessToken)))
            .ReadAsync<UserSettings>();

        Assert.Equal(new UserSettings(PushNotifications: true, CampaignEmails: false,
            SmsNotifications: true, UseLocation: true), settings);
    }

    [Fact]
    public async Task Settings_patch_changes_only_what_is_sent()
    {
        var auth = await _client.RegisterAsync();

        var settings = await (await _client.SendAsync(Authed(HttpMethod.Patch, "/api/me/settings", auth.AccessToken,
            new { campaignEmails = true, useLocation = false }))).ReadAsync<UserSettings>();

        Assert.Equal(new UserSettings(PushNotifications: true, CampaignEmails: true,
            SmsNotifications: true, UseLocation: false), settings);

        var reread = await (await _client.SendAsync(Authed(HttpMethod.Get, "/api/me/settings", auth.AccessToken)))
            .ReadAsync<UserSettings>();
        Assert.Equal(settings, reread);
    }

    [Fact]
    public async Task Deleting_the_account_needs_the_password()
    {
        var auth = await _client.RegisterAsync();

        var response = await _client.SendAsync(Authed(HttpMethod.Delete, "/api/me", auth.AccessToken,
            new { password = "yanlis-sifre" }));

        await response.ProblemAsync(HttpStatusCode.BadRequest, "wrong_password");
    }

    [Fact]
    public async Task A_deleted_account_can_no_longer_sign_in_or_refresh()
    {
        var email = NewEmail();
        var auth = await _client.RegisterAsync(email);

        var delete = await _client.SendAsync(Authed(HttpMethod.Delete, "/api/me", auth.AccessToken,
            new { password = Password }));
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        await (await _client.LoginAsync(email)).ProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        await (await _client.RefreshAsync(auth.RefreshToken))
            .ProblemAsync(HttpStatusCode.Unauthorized, "invalid_refresh_token");

        // The access token is still unexpired, but its account is gone.
        await (await _client.SendAsync(Authed(HttpMethod.Get, "/api/me", auth.AccessToken)))
            .ProblemAsync(HttpStatusCode.Unauthorized, "account_missing");

        // And the e-mail is free to sign up again.
        await _client.RegisterAsync(email);
    }
}
