using System.Net;
using System.Net.Http.Json;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Auth;
using EVCharge.Core.Bookings;
using EVCharge.Core.Campaigns;
using EVCharge.Core.Entities;
using EVCharge.Core.Payments;
using static EVCharge.Api.Tests.Infrastructure.ApiClient;
using static EVCharge.Api.Tests.Infrastructure.BookingTestData;

namespace EVCharge.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class CampaignTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task The_seeded_code_can_be_added_once_whatever_its_case()
    {
        var driver = await BookingDriver.CreateAsync(_client);

        var listed = await ListAsync(driver);
        Assert.Equal(DriverCampaignStatus.NotAdded, listed.Single(c => c.Code == "YESIL15").Status);

        var added = await (await RedeemAsync(driver, "  yesil15 ")).ReadAsync<CampaignDto>();
        Assert.Equal((DriverCampaignStatus.Added, 15, 100m, true, CurrentType.DC),
            (added.Status, added.DiscountPercent, added.MaxDiscountAmount, added.GreenStationsOnly, added.Current));

        await (await RedeemAsync(driver, "YESIL15")).ProblemAsync(HttpStatusCode.Conflict, "campaign_already_added");
        await (await RedeemAsync(driver, "YOKBOYLEKOD")).ProblemAsync(HttpStatusCode.NotFound, "campaign_not_found");
        Assert.Equal(DriverCampaignStatus.Added, (await ListAsync(driver)).Single(c => c.Code == "YESIL15").Status);
    }

    [Fact]
    public async Task An_added_code_takes_its_percentage_off_the_next_matching_charge_up_to_the_cap()
    {
        var campaign = await CreateCampaignAsync(percent: 20, max: 50m, current: CurrentType.DC);
        var socket = await factory.AddSocketAsync(ConnectorType.Ccs2, 120, price: 10m);
        var driver = await BookingDriver.CreateAsync(_client);
        await (await RedeemAsync(driver, campaign.Code)).ReadAsync<CampaignDto>();

        // 15 minutes at 120 kW: about 30 kWh, about 300 ₺; 20 % would be 60 ₺, capped at 50 ₺.
        var first = await driver.ChargeAsync(factory, socket.Id, TimeSpan.FromMinutes(15));
        var second = await driver.ChargeAsync(factory, socket.Id, TimeSpan.FromMinutes(15));

        Assert.Equal((50m, campaign.Code), (first.DiscountAmount, first.CampaignCode));
        Assert.Equal(ChargingMath.Amount(first.EnergyKwh, 10m) - 50m, first.Amount);
        Assert.Equal((0m, null), (second.DiscountAmount, second.CampaignCode));

        var payment = (await driver.PaymentsAsync()).Single(p => p.SessionId == first.Id);
        Assert.Equal((first.Amount, 50m, campaign.Code, PaymentStatus.Succeeded),
            (payment.Amount, payment.DiscountAmount, payment.CampaignCode, payment.Status));

        var used = (await ListAsync(driver)).Single(c => c.Code == campaign.Code);
        Assert.Equal((DriverCampaignStatus.Used, 50m, first.Id), (used.Status, used.DiscountAmount, used.SessionId));
        Assert.Equal(1, (await AdminListAsync()).Single(c => c.Id == campaign.Id).UsedCount);
    }

    [Fact]
    public async Task A_code_waits_for_a_charge_that_meets_its_conditions()
    {
        var campaign = await CreateCampaignAsync(percent: 10, max: 100m, current: CurrentType.DC, greenOnly: true);
        var plainDc = await factory.AddSocketAsync(ConnectorType.Ccs2, 120);
        var greenAc = await factory.AddSocketAsync(ConnectorType.Type2, 22, green: true);
        var greenDc = await factory.AddSocketAsync(ConnectorType.Ccs2, 120, price: 10m, green: true);
        var driver = await BookingDriver.CreateAsync(_client);
        await (await RedeemAsync(driver, campaign.Code)).ReadAsync<CampaignDto>();

        Assert.Equal(0m, (await driver.ChargeAsync(factory, plainDc.Id, TimeSpan.FromMinutes(10))).DiscountAmount);
        Assert.Equal(0m, (await driver.ChargeAsync(factory, greenAc.Id, TimeSpan.FromMinutes(30))).DiscountAmount);
        Assert.Equal(DriverCampaignStatus.Added, (await ListAsync(driver)).Single(c => c.Code == campaign.Code).Status);

        var matching = await driver.ChargeAsync(factory, greenDc.Id, TimeSpan.FromMinutes(10));
        Assert.Equal(CampaignServiceDiscount(matching.EnergyKwh * 10m, 10), matching.DiscountAmount);
    }

    [Fact]
    public async Task A_campaign_stops_giving_discounts_when_its_quota_is_used_up()
    {
        var campaign = await CreateCampaignAsync(percent: 10, max: 100m, quota: 1);
        var socket = await factory.AddSocketAsync();
        var first = await BookingDriver.CreateAsync(_client);
        var second = await BookingDriver.CreateAsync(_client);
        await (await RedeemAsync(first, campaign.Code)).ReadAsync<CampaignDto>();
        await (await RedeemAsync(second, campaign.Code)).ReadAsync<CampaignDto>();

        Assert.True((await first.ChargeAsync(factory, socket.Id, TimeSpan.FromMinutes(10))).DiscountAmount > 0);
        Assert.Equal(0m, (await second.ChargeAsync(factory, socket.Id, TimeSpan.FromMinutes(10))).DiscountAmount);

        var late = await BookingDriver.CreateAsync(_client);
        Assert.DoesNotContain(await ListAsync(late), c => c.Code == campaign.Code);
        await (await RedeemAsync(late, campaign.Code)).ProblemAsync(HttpStatusCode.Conflict, "campaign_exhausted");
    }

    [Fact]
    public async Task Expired_and_switched_off_codes_cannot_be_added()
    {
        var expired = await CreateCampaignAsync(endsAt: DateTimeOffset.UtcNow.AddDays(-1));
        var future = await CreateCampaignAsync(startsAt: DateTimeOffset.UtcNow.AddDays(2));
        var off = await CreateCampaignAsync(active: false);
        var driver = await BookingDriver.CreateAsync(_client);

        await (await RedeemAsync(driver, expired.Code)).ProblemAsync(HttpStatusCode.Conflict, "campaign_expired");
        await (await RedeemAsync(driver, future.Code)).ProblemAsync(HttpStatusCode.Conflict, "campaign_not_started");
        await (await RedeemAsync(driver, off.Code)).ProblemAsync(HttpStatusCode.NotFound, "campaign_not_found");
        Assert.DoesNotContain(await ListAsync(driver), c => c.Code == expired.Code || c.Code == future.Code || c.Code == off.Code);
    }

    [Fact]
    public async Task The_reservation_fee_is_never_discounted()
    {
        var campaign = await CreateCampaignAsync(percent: 50, max: 100m);
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(_client);
        await (await RedeemAsync(driver, campaign.Code)).ReadAsync<CampaignDto>();

        var appointment = await driver.BookOkAsync(socket.Id, Slot(TimeSpan.FromHours(2)));

        Assert.Equal(25m, Assert.Single(await driver.PaymentsAsync()).Amount);
        Assert.Equal(25m, appointment.ReservationFee);
        Assert.Equal(DriverCampaignStatus.Added, (await ListAsync(driver)).Single(c => c.Code == campaign.Code).Status);
    }

    [Fact]
    public async Task Only_admins_manage_campaigns()
    {
        var driver = await BookingDriver.CreateAsync(_client);

        var response = await driver.SendAsync(HttpMethod.Post, "/api/admin/campaigns", CampaignBody("X" + TestData.NewToken()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task An_admin_can_change_a_campaign_but_not_its_code()
    {
        var campaign = await CreateCampaignAsync(percent: 10);
        var token = await AdminTokenAsync();

        var updated = await (await _client.SendAsync(Authed(HttpMethod.Put, $"/api/admin/campaigns/{campaign.Id}", token,
            CampaignBody(campaign.Code.ToLowerInvariant(), percent: 25, active: false)))).ReadAsync<AdminCampaignDto>();
        Assert.Equal((25, false), (updated.DiscountPercent, updated.IsActive));

        await (await _client.SendAsync(Authed(HttpMethod.Put, $"/api/admin/campaigns/{campaign.Id}", token,
            CampaignBody("BASKAKOD1")))).ProblemAsync(HttpStatusCode.BadRequest, "campaign_code_fixed");
        await (await _client.SendAsync(Authed(HttpMethod.Post, "/api/admin/campaigns", token,
            CampaignBody(campaign.Code)))).ProblemAsync(HttpStatusCode.Conflict, "campaign_code_taken");
    }

    private static decimal CampaignServiceDiscount(decimal gross, int percent) =>
        Math.Round(Math.Round(gross, 2, MidpointRounding.AwayFromZero) * percent / 100m, 2, MidpointRounding.AwayFromZero);

    private static async Task<List<CampaignDto>> ListAsync(BookingDriver driver) =>
        await (await driver.SendAsync(HttpMethod.Get, "/api/campaigns")).ReadAsync<List<CampaignDto>>();

    private static Task<HttpResponseMessage> RedeemAsync(BookingDriver driver, string code) =>
        driver.SendAsync(HttpMethod.Post, "/api/campaigns/redeem", new { code });

    private async Task<string> AdminTokenAsync() =>
        (await (await _client.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword)).ReadAsync<AuthResponse>()).AccessToken;

    private async Task<List<AdminCampaignDto>> AdminListAsync() =>
        await (await _client.SendAsync(Authed(HttpMethod.Get, "/api/admin/campaigns", await AdminTokenAsync())))
            .ReadAsync<List<AdminCampaignDto>>();

    private async Task<AdminCampaignDto> CreateCampaignAsync(
        int percent = 10, decimal max = 100m, CurrentType? current = null, bool greenOnly = false, int? quota = null,
        DateTimeOffset? startsAt = null, DateTimeOffset? endsAt = null, bool active = true)
    {
        var body = CampaignBody("T" + TestData.NewToken().ToUpperInvariant(), percent, max, current, greenOnly, quota, startsAt, endsAt, active);
        return await (await _client.SendAsync(Authed(HttpMethod.Post, "/api/admin/campaigns", await AdminTokenAsync(), body)))
            .ReadAsync<AdminCampaignDto>(HttpStatusCode.Created);
    }

    private static object CampaignBody(
        string code, int percent = 10, decimal max = 100m, CurrentType? current = null, bool greenOnly = false, int? quota = null,
        DateTimeOffset? startsAt = null, DateTimeOffset? endsAt = null, bool active = true) => new
    {
        code,
        title = "Test kampanyası",
        description = "Testler için",
        discountPercent = percent,
        maxDiscountAmount = max,
        greenStationsOnly = greenOnly,
        current,
        startsAt,
        endsAt,
        totalQuota = quota,
        isActive = active,
    };
}
