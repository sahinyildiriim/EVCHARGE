using System.Net;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Accounts;
using EVCharge.Core.Entities;

namespace EVCharge.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class DriverRecordTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string NewUid() => Convert.ToHexString(Guid.NewGuid().ToByteArray()[..7]);

    [Fact]
    public async Task An_rfid_card_is_stored_normalised_and_belongs_to_one_account_only()
    {
        var driver = await BookingDriver.CreateAsync(_client, card: null);
        var other = await BookingDriver.CreateAsync(_client, card: null);
        var uid = NewUid();
        var spaced = string.Join(":", uid.ToLowerInvariant().Chunk(2).Select(p => new string(p)));

        var card = await (await driver.SendAsync(HttpMethod.Post, "/api/rfid-cards", new { name = " İş arabası ", uid = spaced }))
            .ReadAsync<RfidCardDto>(HttpStatusCode.Created);

        Assert.Equal(("İş arabası", true), (card.Name, card.IsActive));
        Assert.Equal(string.Join(" ", uid.Chunk(2).Select(p => new string(p))), card.Uid);

        await (await other.SendAsync(HttpMethod.Post, "/api/rfid-cards", new { name = "Benim", uid }))
            .ProblemAsync(HttpStatusCode.Conflict, "rfid_taken");
        await (await driver.SendAsync(HttpMethod.Post, "/api/rfid-cards", new { name = "Bozuk", uid = "04 A2 1B" }))
            .ProblemAsync(HttpStatusCode.BadRequest, "invalid_rfid_uid");
        await (await driver.SendAsync(HttpMethod.Post, "/api/rfid-cards", new { name = "Bozuk", uid = "ZZ A2 1B 9C" }))
            .ProblemAsync(HttpStatusCode.BadRequest, "invalid_rfid_uid");
    }

    [Fact]
    public async Task An_rfid_card_can_be_switched_off_renamed_and_removed_by_its_owner_only()
    {
        var driver = await BookingDriver.CreateAsync(_client, card: null);
        var other = await BookingDriver.CreateAsync(_client, card: null);
        var card = await (await driver.SendAsync(HttpMethod.Post, "/api/rfid-cards", new { name = "Kart", uid = NewUid() }))
            .ReadAsync<RfidCardDto>(HttpStatusCode.Created);

        var off = await (await driver.SendAsync(HttpMethod.Patch, $"/api/rfid-cards/{card.Id}", new { isActive = false }))
            .ReadAsync<RfidCardDto>();
        var renamed = await (await driver.SendAsync(HttpMethod.Patch, $"/api/rfid-cards/{card.Id}", new { name = "Yeni ad" }))
            .ReadAsync<RfidCardDto>();

        Assert.False(off.IsActive);
        Assert.Equal(("Yeni ad", false), (renamed.Name, renamed.IsActive));

        await (await other.SendAsync(HttpMethod.Delete, $"/api/rfid-cards/{card.Id}")).ProblemAsync(HttpStatusCode.NotFound, "rfid_not_found");
        Assert.Equal(HttpStatusCode.NoContent, (await driver.SendAsync(HttpMethod.Delete, $"/api/rfid-cards/{card.Id}")).StatusCode);
        Assert.Empty(await (await driver.SendAsync(HttpMethod.Get, "/api/rfid-cards")).ReadAsync<List<RfidCardDto>>());
    }

    [Fact]
    public async Task A_support_request_is_saved_and_confirmed_by_email()
    {
        var driver = await BookingDriver.CreateAsync(_client);
        var socket = await factory.AddSocketAsync();
        var session = await driver.ChargeAsync(factory, socket.Id, TimeSpan.FromMinutes(5));

        var created = await (await driver.SendAsync(HttpMethod.Post, "/api/support-requests", new
        {
            topic = "charging",
            message = "Şarj yarıda kesildi, ücret yanlış olabilir.",
            sessionId = session.Id,
        })).ReadAsync<SupportRequestDto>(HttpStatusCode.Created);

        Assert.Equal((SupportTopic.Charging, SupportRequestStatus.Open, session.Id), (created.Topic, created.Status, created.SessionId));
        Assert.Matches(@"^DT-\d{6}$", created.Reference);
        var mail = Assert.Single(factory.Emails.SentTo(driver.Auth.User.Email));
        Assert.Contains(created.Reference, mail.Subject);

        var listed = await (await driver.SendAsync(HttpMethod.Get, "/api/support-requests")).ReadAsync<List<SupportRequestDto>>();
        Assert.Equal(created.Id, Assert.Single(listed).Id);
    }

    [Fact]
    public async Task A_support_request_needs_a_real_message_and_the_drivers_own_records()
    {
        var driver = await BookingDriver.CreateAsync(_client);
        var other = await BookingDriver.CreateAsync(_client);
        var socket = await factory.AddSocketAsync();
        var othersSession = await other.ChargeAsync(factory, socket.Id, TimeSpan.FromMinutes(5));

        await (await driver.SendAsync(HttpMethod.Post, "/api/support-requests", new { topic = "other", message = "kısa" }))
            .ProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        await (await driver.SendAsync(HttpMethod.Post, "/api/support-requests", new
        {
            topic = "charging",
            message = "Başkasının şarjı hakkında soru.",
            sessionId = othersSession.Id,
        })).ProblemAsync(HttpStatusCode.NotFound, "session_not_found");
    }

    [Fact]
    public async Task A_driver_can_send_five_support_requests_a_day()
    {
        var driver = await BookingDriver.CreateAsync(_client, card: null);
        for (var i = 0; i < SupportRules.MaxPerDay; i++)
        {
            await (await driver.SendAsync(HttpMethod.Post, "/api/support-requests", new { topic = "other", message = $"Talep numarası {i}." }))
                .ReadAsync<SupportRequestDto>(HttpStatusCode.Created);
        }

        await (await driver.SendAsync(HttpMethod.Post, "/api/support-requests", new { topic = "other", message = "Bir talep daha." }))
            .ProblemAsync(HttpStatusCode.Conflict, "support_limit");
    }

    [Fact]
    public async Task Billing_details_are_saved_for_individuals_and_companies()
    {
        var driver = await BookingDriver.CreateAsync(_client, card: null);
        Assert.Equal(HttpStatusCode.NoContent, (await driver.SendAsync(HttpMethod.Get, "/api/me/billing")).StatusCode);

        var individual = await (await driver.SendAsync(HttpMethod.Put, "/api/me/billing", new
        {
            type = "individual",
            name = "Deneme Sürücü",
            taxId = "123 456 789 01",
            taxOffice = "Kadıköy",
            address = "Moda Cad. No: 1, Kadıköy, İstanbul",
        })).ReadAsync<BillingProfileDto>();
        Assert.Equal((BillingType.Individual, "12345678901", null), (individual.Type, individual.TaxId, individual.TaxOffice));

        var company = await (await driver.SendAsync(HttpMethod.Put, "/api/me/billing", new
        {
            type = "corporate",
            name = "Deneme Lojistik A.Ş.",
            taxId = "1234567890",
            taxOffice = "Kadıköy",
            address = "Moda Cad. No: 1, Kadıköy, İstanbul",
        })).ReadAsync<BillingProfileDto>();
        Assert.Equal((BillingType.Corporate, "Kadıköy"), (company.Type, company.TaxOffice));

        var stored = await (await driver.SendAsync(HttpMethod.Get, "/api/me/billing")).ReadAsync<BillingProfileDto>();
        Assert.Equal("Deneme Lojistik A.Ş.", stored.Name);
    }

    [Theory]
    [InlineData("individual", "1234567890", "Kadıköy", "invalid_tax_id")]
    [InlineData("corporate", "12345678901", "Kadıköy", "invalid_tax_id")]
    [InlineData("corporate", "12345678AB", "Kadıköy", "invalid_tax_id")]
    [InlineData("corporate", "1234567890", null, "tax_office_required")]
    public async Task Billing_numbers_must_fit_the_type(string type, string taxId, string? taxOffice, string code)
    {
        var driver = await BookingDriver.CreateAsync(_client, card: null);

        await (await driver.SendAsync(HttpMethod.Put, "/api/me/billing", new
        {
            type,
            name = "Deneme",
            taxId,
            taxOffice,
            address = "Moda Cad. No: 1, Kadıköy, İstanbul",
        })).ProblemAsync(HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task Statistics_sum_completed_charges_per_local_month()
    {
        var driver = await BookingDriver.CreateAsync(_client);
        var socket = await factory.AddSocketAsync(ConnectorType.Ccs2, 120, price: 10m);
        var a = await driver.ChargeAsync(factory, socket.Id, TimeSpan.FromMinutes(10));
        var b = await driver.ChargeAsync(factory, socket.Id, TimeSpan.FromMinutes(5));
        // Started 40 days ago: last month or the one before, with a full battery (60 kWh).
        var old = await driver.ChargeAsync(factory, socket.Id, TimeSpan.FromDays(40));
        await driver.StartOkAsync(socket.Id); // still charging: not counted

        var stats = await (await driver.SendAsync(HttpMethod.Get, "/api/me/statistics")).ReadAsync<ChargingStatistics>();

        Assert.Equal(6, stats.Months.Count);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        var thisMonth = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone);
        var oldMonth = TimeZoneInfo.ConvertTime(old.StartedAt, zone);

        var current = stats.Months[^1];
        Assert.Equal((thisMonth.Year, thisMonth.Month, 2), (current.Year, current.Month, current.SessionCount));
        Assert.Equal(a.EnergyKwh + b.EnergyKwh, current.EnergyKwh);
        Assert.Equal(a.Amount + b.Amount, current.Amount);
        Assert.Equal(10m, current.AveragePricePerKwh);

        var past = stats.Months.Single(m => m.Year == oldMonth.Year && m.Month == oldMonth.Month);
        Assert.Equal((1, 60m), (past.SessionCount, past.EnergyKwh));
        Assert.Equal(3, stats.TotalSessions);
        Assert.Equal(a.Amount + b.Amount + old.Amount, stats.TotalAmount);
        Assert.All(stats.Months.Where(m => m != current && m != past), m => Assert.Equal((0, null), (m.SessionCount, m.AveragePricePerKwh)));
    }
}
