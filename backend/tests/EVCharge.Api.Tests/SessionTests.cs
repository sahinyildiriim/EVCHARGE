using System.Net;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Bookings;
using EVCharge.Core.Entities;
using EVCharge.Core.Payments;
using EVCharge.Core.Stations;
using static EVCharge.Api.Tests.Infrastructure.BookingTestData;

namespace EVCharge.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class SessionTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task A_walk_in_charge_is_billed_for_the_energy_once_the_driver_pays()
    {
        // 120 kW CCS2 at 10 ₺/kWh; the car takes up to 170 kW DC, so it charges at 120 kW.
        var socket = await factory.AddSocketAsync(ConnectorType.Ccs2, 120, price: 10m);
        var driver = await BookingDriver.CreateAsync(_client);

        var started = await driver.StartOkAsync(socket.Id);
        Assert.Equal((ChargingSessionStatus.Active, 120m, 10m), (started.Status, started.PowerKw, started.PricePerKwh));
        Assert.Null(started.AppointmentId);
        // The hold is the full 60 kWh battery at 10 ₺/kWh.
        Assert.Equal(600m, started.HoldAmount);
        Assert.Equal(started.StartedAt.AddHours(0.5), started.EstimatedFullAt!.Value, TimeSpan.FromSeconds(1));

        var station = await (await driver.SendAsync(HttpMethod.Get, $"/api/stations/{socket.StationId}")).ReadAsync<StationDetail>();
        Assert.Equal(StationAvailability.Busy, station.Availability);
        Assert.True(Assert.Single(station.Connectors).InUse);

        // A quarter of an hour at 120 kW: 30 kWh.
        await factory.BackdateSessionAsync(started.Id, TimeSpan.FromMinutes(15));
        var active = await (await driver.SendAsync(HttpMethod.Get, "/api/sessions/active")).ReadAsync<SessionDto>();
        Assert.InRange(active.EnergyKwh, 30m, 30.2m);

        var stopped = await driver.StopOkAsync(started.Id);

        // Stopping only works out the bill; nothing is taken until the driver pays.
        Assert.Equal((ChargingSessionStatus.Completed, SessionPaymentStatus.AwaitingPayment), (stopped.Status, stopped.PaymentStatus));
        Assert.InRange(stopped.EnergyKwh, 30m, 30.2m);
        Assert.Equal(ChargingMath.Amount(stopped.EnergyKwh, 10m), stopped.Amount);
        Assert.Null(stopped.EstimatedFullAt);
        Assert.Empty(await driver.PaymentsAsync());

        var paid = await driver.PayOkAsync(started.Id);
        Assert.Equal(SessionPaymentStatus.Paid, paid.PaymentStatus);
        var payment = Assert.Single(await driver.PaymentsAsync());
        Assert.Equal((PaymentKind.Charging, stopped.Amount, PaymentStatus.Succeeded, stopped.Id),
            (payment.Kind, payment.Amount, payment.Status, payment.SessionId));
        await (await driver.PayAsync(started.Id)).ProblemAsync(HttpStatusCode.Conflict, "nothing_to_pay");

        Assert.Equal(HttpStatusCode.NoContent, (await driver.SendAsync(HttpMethod.Get, "/api/sessions/active")).StatusCode);
        var after = await (await driver.SendAsync(HttpMethod.Get, $"/api/stations/{socket.StationId}")).ReadAsync<StationDetail>();
        Assert.Equal(StationAvailability.Available, after.Availability);
        await (await driver.SendAsync(HttpMethod.Post, $"/api/sessions/{started.Id}/stop"))
            .ProblemAsync(HttpStatusCode.Conflict, "session_not_active");
    }

    [Fact]
    public async Task A_session_started_at_appointment_time_fulfils_the_appointment()
    {
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(_client);
        var start = Slot(TimeSpan.FromHours(2));
        var appointment = await driver.BookOkAsync(socket.Id, start);
        await factory.ShiftAppointmentAsync(appointment.Id, -(start - DateTimeOffset.UtcNow) + TimeSpan.FromMinutes(5));

        var session = await driver.StartOkAsync(socket.Id);

        Assert.Equal(appointment.Id, session.AppointmentId);
        var after = await (await driver.SendAsync(HttpMethod.Get, $"/api/appointments/{appointment.Id}")).ReadAsync<AppointmentDto>();
        Assert.Equal(AppointmentStatus.Fulfilled, after.Status);
    }

    [Fact]
    public async Task Without_walk_ins_only_a_driver_with_an_appointment_due_can_charge()
    {
        // The app's setting: charging needs a booking.
        using var bookingOnly = factory.WithWebHostBuilder(b => b.UseSetting("Booking:AllowWalkIn", "false"));
        var client = bookingOnly.CreateClient();
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(client);

        await (await driver.StartAsync(socket.Id)).ProblemAsync(HttpStatusCode.Conflict, "appointment_required");

        // A booking that is not due yet does not help either...
        var start = Slot(TimeSpan.FromHours(2));
        var appointment = await driver.BookOkAsync(socket.Id, start);
        await (await driver.StartAsync(socket.Id)).ProblemAsync(HttpStatusCode.Conflict, "appointment_required");

        // ...but five minutes before it starts, it does.
        await factory.ShiftAppointmentAsync(appointment.Id, -(start - DateTimeOffset.UtcNow) + TimeSpan.FromMinutes(5));
        var session = await driver.StartOkAsync(socket.Id);
        Assert.Equal(appointment.Id, session.AppointmentId);
        await driver.StopOkAsync(session.Id);
    }

    [Fact]
    public async Task Someone_else_cannot_walk_in_just_before_a_booking_or_while_a_car_charges()
    {
        var socket = await factory.AddSocketAsync();
        var booker = await BookingDriver.CreateAsync(_client);
        var walkIn = await BookingDriver.CreateAsync(_client);
        var start = Slot(TimeSpan.FromHours(2));
        var appointment = await booker.BookOkAsync(socket.Id, start);
        // The booking now starts in about 20 minutes: too soon for a walk-in on that socket.
        await factory.ShiftAppointmentAsync(appointment.Id, -(start - DateTimeOffset.UtcNow) + TimeSpan.FromMinutes(20));

        await (await walkIn.StartAsync(socket.Id)).ProblemAsync(HttpStatusCode.Conflict, "connector_reserved");

        var free = await factory.AddSocketAsync();
        await walkIn.StartOkAsync(free.Id);
        await (await booker.StartAsync(free.Id)).ProblemAsync(HttpStatusCode.Conflict, "connector_busy");
        await (await walkIn.StartAsync(socket.Id)).ProblemAsync(HttpStatusCode.Conflict, "session_already_active");
    }

    [Fact]
    public async Task A_booking_cannot_land_on_a_charge_that_is_still_running()
    {
        // 11 kW for a 60 kWh battery: about five and a half hours.
        var socket = await factory.AddSocketAsync(ConnectorType.Type2, 22);
        var charging = await BookingDriver.CreateAsync(_client);
        var booker = await BookingDriver.CreateAsync(_client);
        await charging.StartOkAsync(socket.Id);

        await (await booker.BookAsync(socket.Id, Slot(TimeSpan.FromHours(1)))).ProblemAsync(HttpStatusCode.Conflict, "slot_taken");
        await booker.BookOkAsync(socket.Id, Slot(TimeSpan.FromHours(6)));
    }

    [Fact]
    public async Task Housekeeping_stops_a_full_battery_and_bills_exactly_the_battery()
    {
        var socket = await factory.AddSocketAsync(ConnectorType.Type2, 22, price: 8m);
        var driver = await BookingDriver.CreateAsync(_client);
        var started = await driver.StartOkAsync(socket.Id);
        Assert.Equal(11m, started.PowerKw); // the car's AC limit
        // Full after 60/11 ≈ 5.45 hours: a few minutes ago, so the driver can still pay.
        await factory.BackdateSessionAsync(started.Id, TimeSpan.FromHours(5.5));

        await factory.RunHousekeepingAsync();

        var session = await (await driver.SendAsync(HttpMethod.Get, $"/api/sessions/{started.Id}")).ReadAsync<SessionDto>();
        Assert.Equal((ChargingSessionStatus.Completed, 60m, 480m, SessionPaymentStatus.AwaitingPayment),
            (session.Status, session.EnergyKwh, session.Amount, session.PaymentStatus));
        Assert.Equal(session.StartedAt + TimeSpan.FromHours(60.0 / 11), session.EndedAt!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task A_session_left_unpaid_is_taken_from_the_hold_after_the_payment_window()
    {
        var socket = await factory.AddSocketAsync(price: 10m);
        var driver = await BookingDriver.CreateAsync(_client);
        var started = await driver.StartOkAsync(socket.Id);
        await factory.BackdateSessionAsync(started.Id, TimeSpan.FromMinutes(10));
        var stopped = await driver.StopOkAsync(started.Id);

        // Within the window the driver still has time to pay.
        await factory.RunHousekeepingAsync();
        Assert.Empty(await driver.PaymentsAsync());

        await factory.BackdateSessionAsync(started.Id, TimeSpan.FromMinutes(31));
        await factory.RunHousekeepingAsync();

        var session = await (await driver.SendAsync(HttpMethod.Get, $"/api/sessions/{started.Id}")).ReadAsync<SessionDto>();
        Assert.Equal(SessionPaymentStatus.Paid, session.PaymentStatus);
        var payment = Assert.Single(await driver.PaymentsAsync());
        Assert.Equal((PaymentStatus.Succeeded, stopped.Amount), (payment.Status, payment.Amount));
    }

    [Fact]
    public async Task The_driver_can_pay_with_another_card_than_the_one_holding()
    {
        var socket = await factory.AddSocketAsync(price: 10m);
        var driver = await BookingDriver.CreateAsync(_client);
        // iyzico's sandbox card; the hold goes on the default card, which ends in 1111.
        var other = await (await driver.AddCardAsync("5528790000000008")).ReadAsync<PaymentCardDto>(HttpStatusCode.Created);
        var started = await driver.StartOkAsync(socket.Id);
        await factory.BackdateSessionAsync(started.Id, TimeSpan.FromMinutes(10));
        await driver.StopOkAsync(started.Id);

        var paid = await driver.PayOkAsync(started.Id, other.Id);

        Assert.Equal(SessionPaymentStatus.Paid, paid.PaymentStatus);
        Assert.Equal("0008", Assert.Single(await driver.PaymentsAsync()).CardLast4);
        // The hold on the first card was released, so housekeeping has nothing left to take.
        await factory.BackdateSessionAsync(started.Id, TimeSpan.FromHours(1));
        await factory.RunHousekeepingAsync();
        Assert.Single(await driver.PaymentsAsync());
    }

    [Fact]
    public async Task A_declined_card_at_payment_can_be_followed_by_another()
    {
        var socket = await factory.AddSocketAsync(price: 10m);
        var driver = await BookingDriver.CreateAsync(_client);
        var declined = await (await driver.AddCardAsync(DeclinedCard)).ReadAsync<PaymentCardDto>(HttpStatusCode.Created);
        var started = await driver.StartOkAsync(socket.Id);
        await factory.BackdateSessionAsync(started.Id, TimeSpan.FromMinutes(10));
        await driver.StopOkAsync(started.Id);

        var failed = await driver.PayOkAsync(started.Id, declined.Id);
        Assert.Equal(SessionPaymentStatus.Failed, failed.PaymentStatus);

        var paid = await driver.PayOkAsync(started.Id);
        Assert.Equal(SessionPaymentStatus.Paid, paid.PaymentStatus);
        var payments = await driver.PaymentsAsync();
        Assert.Equal([PaymentStatus.Succeeded, PaymentStatus.Failed], payments.Select(p => p.Status));
    }

    [Fact]
    public async Task A_card_that_refuses_the_hold_starts_no_charge()
    {
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(_client, card: DeclinedCard);

        await (await driver.StartAsync(socket.Id)).ProblemAsync(HttpStatusCode.PaymentRequired, "payment_declined");

        Assert.Equal(HttpStatusCode.NoContent, (await driver.SendAsync(HttpMethod.Get, "/api/sessions/active")).StatusCode);
        Assert.Empty(await driver.PaymentsAsync());
        await (await BookingDriver.CreateAsync(_client)).StartOkAsync(socket.Id);
    }

    [Fact]
    public async Task A_failed_capture_can_be_paid_with_another_card()
    {
        var socket = await factory.AddSocketAsync(price: 10m);
        var driver = await BookingDriver.CreateAsync(_client, card: NoCaptureCard);
        var started = await driver.StartOkAsync(socket.Id);
        await factory.BackdateSessionAsync(started.Id, TimeSpan.FromMinutes(10));

        var stopped = await driver.StopOkAsync(started.Id);
        var failed = await driver.PayOkAsync(started.Id);
        Assert.Equal(SessionPaymentStatus.Failed, failed.PaymentStatus);
        Assert.Equal(PaymentStatus.Failed, Assert.Single(await driver.PaymentsAsync()).Status);

        var good = await (await driver.AddCardAsync(BookingDriver.GoodCard)).ReadAsync<PaymentCardDto>(HttpStatusCode.Created);
        var paid = await driver.PayOkAsync(started.Id, good.Id);

        Assert.Equal(SessionPaymentStatus.Paid, paid.PaymentStatus);
        var payments = await driver.PaymentsAsync();
        Assert.Equal(2, payments.Count);
        Assert.Equal((PaymentStatus.Succeeded, "1111", stopped.Amount), (payments[0].Status, payments[0].CardLast4, payments[0].Amount));

        await (await driver.PayAsync(started.Id, good.Id)).ProblemAsync(HttpStatusCode.Conflict, "nothing_to_pay");
    }

    [Fact]
    public async Task Sessions_of_other_drivers_are_out_of_reach()
    {
        var socket = await factory.AddSocketAsync();
        var owner = await BookingDriver.CreateAsync(_client);
        var other = await BookingDriver.CreateAsync(_client);
        var session = await owner.StartOkAsync(socket.Id);

        await (await other.SendAsync(HttpMethod.Get, $"/api/sessions/{session.Id}")).ProblemAsync(HttpStatusCode.NotFound, "session_not_found");
        await (await other.SendAsync(HttpMethod.Post, $"/api/sessions/{session.Id}/stop")).ProblemAsync(HttpStatusCode.NotFound, "session_not_found");
        Assert.Empty(await (await other.SendAsync(HttpMethod.Get, "/api/sessions")).ReadAsync<List<SessionDto>>());
        Assert.Single(await (await owner.SendAsync(HttpMethod.Get, "/api/sessions")).ReadAsync<List<SessionDto>>());
    }

    [Fact]
    public async Task An_account_with_a_charge_in_progress_cannot_be_deleted()
    {
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(_client);
        var session = await driver.StartOkAsync(socket.Id);

        await (await driver.SendAsync(HttpMethod.Delete, "/api/me", new { password = ApiClient.Password }))
            .ProblemAsync(HttpStatusCode.Conflict, "open_charging_session");

        await driver.StopOkAsync(session.Id);
        // Stopped but not paid yet: still open.
        await (await driver.SendAsync(HttpMethod.Delete, "/api/me", new { password = ApiClient.Password }))
            .ProblemAsync(HttpStatusCode.Conflict, "open_charging_session");

        await driver.PayOkAsync(session.Id);
        Assert.Equal(HttpStatusCode.NoContent,
            (await driver.SendAsync(HttpMethod.Delete, "/api/me", new { password = ApiClient.Password })).StatusCode);
    }

    [Theory]
    [InlineData(120, 0.25, 60, 30)]
    [InlineData(11, 10, 60, 60)] // capped at the battery
    [InlineData(50, 0, 60, 0)]
    public void Energy_is_power_times_time_capped_at_the_battery(double kw, double hours, double battery, double expected) =>
        Assert.Equal((decimal)expected, ChargingMath.EnergyKwh((decimal)kw, TimeSpan.FromHours(hours), (decimal)battery));
}
