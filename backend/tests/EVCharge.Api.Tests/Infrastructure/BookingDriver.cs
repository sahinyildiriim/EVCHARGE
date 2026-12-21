using System.Net;
using EVCharge.Core.Auth;
using EVCharge.Core.Bookings;
using EVCharge.Core.Entities;
using EVCharge.Core.Payments;
using EVCharge.Core.Vehicles;
using EVCharge.Infrastructure.Data;
using EVCharge.Infrastructure.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static EVCharge.Api.Tests.Infrastructure.ApiClient;

namespace EVCharge.Api.Tests.Infrastructure;

/// <summary>A signed-in driver with a vehicle (and usually a card), and the calls the booking tests make.</summary>
public sealed class BookingDriver(HttpClient client, AuthResponse auth, VehicleDto vehicle)
{
    public const string GoodCard = "4111 1111 1111 1111";

    public AuthResponse Auth => auth;
    public VehicleDto Vehicle => vehicle;

    /// <summary>
    /// Registers a driver with a CCS2 + Type 2 car (60 kWh, 11 kW AC, 170 kW DC) and, unless
    /// <paramref name="card"/> is null, a saved card.
    /// </summary>
    public static async Task<BookingDriver> CreateAsync(HttpClient client, string? card = GoodCard)
    {
        var auth = await client.RegisterAsync();
        var vehicle = await (await client.SendAsync(Authed(HttpMethod.Post, "/api/vehicles", auth.AccessToken, new
        {
            name = "Tesla Model 3",
            batteryKwh = 60,
            connectorTypes = new[] { "ccs2", "type2" },
            maxAcKw = 11,
            maxDcKw = 170,
        }))).ReadAsync<VehicleDto>(HttpStatusCode.Created);

        var driver = new BookingDriver(client, auth, vehicle);
        if (card is not null)
        {
            await (await driver.AddCardAsync(card)).ReadAsync<PaymentCardDto>(HttpStatusCode.Created);
        }

        return driver;
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null) =>
        client.SendAsync(Authed(method, url, auth.AccessToken, body));

    public Task<HttpResponseMessage> AddCardAsync(string number, int? expiryYear = null, int expiryMonth = 12) =>
        SendAsync(HttpMethod.Post, "/api/payment-cards", new
        {
            holder = "Deneme Sürücü",
            number,
            expiryMonth,
            expiryYear = expiryYear ?? DateTime.UtcNow.Year + 3,
            cvc = "123",
        });

    public Task<HttpResponseMessage> BookAsync(int connectorId, DateTimeOffset startsAt, int minutes = 60, int? cardId = null, int? vehicleId = null) =>
        SendAsync(HttpMethod.Post, "/api/appointments", new
        {
            connectorId,
            vehicleId = vehicleId ?? vehicle.Id,
            startsAt,
            durationMinutes = minutes,
            cardId,
        });

    public async Task<AppointmentDto> BookOkAsync(int connectorId, DateTimeOffset startsAt, int minutes = 60) =>
        await (await BookAsync(connectorId, startsAt, minutes)).ReadAsync<AppointmentDto>(HttpStatusCode.Created);

    public Task<HttpResponseMessage> StartAsync(int connectorId) =>
        SendAsync(HttpMethod.Post, "/api/sessions", new { connectorId, vehicleId = vehicle.Id });

    public async Task<SessionDto> StartOkAsync(int connectorId) =>
        await (await StartAsync(connectorId)).ReadAsync<SessionDto>(HttpStatusCode.Created);

    /// <summary>Starts on the socket, pretends it has run for <paramref name="charged"/>, stops it and pays with the default card.</summary>
    public async Task<SessionDto> ChargeAsync(ApiFactory factory, int connectorId, TimeSpan charged)
    {
        var session = await StartOkAsync(connectorId);
        await factory.BackdateSessionAsync(session.Id, charged);
        var stopped = await StopOkAsync(session.Id);
        return stopped.PaymentStatus == SessionPaymentStatus.AwaitingPayment ? await PayOkAsync(session.Id) : stopped;
    }

    public async Task<SessionDto> StopOkAsync(int sessionId) =>
        await (await SendAsync(HttpMethod.Post, $"/api/sessions/{sessionId}/stop")).ReadAsync<SessionDto>();

    /// <summary>Pays a stopped session; with no card, the default one.</summary>
    public Task<HttpResponseMessage> PayAsync(int sessionId, int? cardId = null) =>
        SendAsync(HttpMethod.Post, $"/api/sessions/{sessionId}/pay", new { cardId });

    public async Task<SessionDto> PayOkAsync(int sessionId, int? cardId = null) =>
        await (await PayAsync(sessionId, cardId)).ReadAsync<SessionDto>();

    public async Task<IReadOnlyList<PaymentDto>> PaymentsAsync() =>
        await (await SendAsync(HttpMethod.Get, "/api/payments")).ReadAsync<List<PaymentDto>>();

    public async Task<IReadOnlyList<AppointmentDto>> AppointmentsAsync(string scope = "upcoming") =>
        await (await SendAsync(HttpMethod.Get, $"/api/appointments?scope={scope}")).ReadAsync<List<AppointmentDto>>();
}

public static class BookingTestData
{
    /// <summary>The first slot boundary (quarter hour) at least <paramref name="ahead"/> from now.</summary>
    public static DateTimeOffset Slot(TimeSpan ahead)
    {
        var t = DateTimeOffset.UtcNow + ahead;
        var quarter = TimeSpan.FromMinutes(15).Ticks;
        return new DateTimeOffset((t.UtcTicks + quarter - 1) / quarter * quarter, TimeSpan.Zero);
    }

    /// <summary>A station with one socket, somewhere no other test looks.</summary>
    public static async Task<Connector> AddSocketAsync(
        this ApiFactory factory, ConnectorType type = ConnectorType.Ccs2, decimal powerKw = 120, decimal price = 10m, bool green = false)
    {
        var (lat, lng) = TestData.NewArea();
        var station = await factory.AddStationAsync(
            $"İstasyon {TestData.NewToken()}", lat, lng, s => s.IsGreen = green, TestData.Socket(type, powerKw, price));
        return station.Connectors.Single();
    }

    /// <summary>Moves an appointment in time, e.g. so that it started a while ago.</summary>
    public static async Task ShiftAppointmentAsync(this ApiFactory factory, int appointmentId, TimeSpan by)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var appointment = await db.Appointments.SingleAsync(a => a.Id == appointmentId);
        appointment.StartsAt += by;
        appointment.EndsAt += by;
        await db.SaveChangesAsync();
    }

    /// <summary>Pretends a session started earlier than it did, so it has delivered energy.</summary>
    public static async Task BackdateSessionAsync(this ApiFactory factory, int sessionId, TimeSpan by)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.ChargingSessions.SingleAsync(s => s.Id == sessionId);
        session.StartedAt -= by;
        session.EndedAt -= by;
        await db.SaveChangesAsync();
    }

    public static async Task<HousekeepingResult> RunHousekeepingAsync(this ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IBookingHousekeeping>().RunAsync(CancellationToken.None);
    }

    public static string DeclinedCard => FakePaymentProvider.DeclinedCardNumber;

    public static string NoCaptureCard => FakePaymentProvider.NoCaptureCardNumber;
}
