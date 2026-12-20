using System.Net;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Bookings;
using EVCharge.Core.Entities;
using EVCharge.Core.Payments;
using EVCharge.Core.Stations;
using static EVCharge.Api.Tests.Infrastructure.BookingTestData;

namespace EVCharge.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class AppointmentTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Booking_holds_the_socket_and_charges_the_reservation_fee()
    {
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(_client);
        var start = Slot(TimeSpan.FromHours(3));

        var appointment = await driver.BookOkAsync(socket.Id, start, minutes: 45);

        Assert.Equal(AppointmentStatus.Confirmed, appointment.Status);
        Assert.Equal((start, start.AddMinutes(45)), (appointment.StartsAt, appointment.EndsAt));
        Assert.Equal((25m, true), (appointment.ReservationFee, appointment.RefundableIfCancelled));
        Assert.Equal("Tesla Model 3", appointment.VehicleName);

        var fee = Assert.Single(await driver.PaymentsAsync());
        Assert.Equal((PaymentKind.ReservationFee, 25m, PaymentStatus.Succeeded, appointment.Id),
            (fee.Kind, fee.Amount, fee.Status, fee.AppointmentId));
        Assert.Equal("1111", fee.CardLast4);

        Assert.Equal(appointment.Id, Assert.Single(await driver.AppointmentsAsync()).Id);

        var schedule = await (await driver.SendAsync(HttpMethod.Get,
            $"/api/stations/{socket.StationId}/schedule?date={TurkishDate(start):yyyy-MM-dd}")).ReadAsync<StationSchedule>();
        var busy = Assert.Single(Assert.Single(schedule.Connectors).Busy);
        Assert.Equal((start, start.AddMinutes(45), BusyReason.Appointment), (busy.From, busy.To, busy.Reason));
    }

    [Fact]
    public async Task An_overlapping_slot_on_the_same_socket_is_taken_but_the_next_one_is_free()
    {
        var socket = await factory.AddSocketAsync();
        var first = await BookingDriver.CreateAsync(_client);
        var second = await BookingDriver.CreateAsync(_client);
        var start = Slot(TimeSpan.FromHours(5));
        await first.BookOkAsync(socket.Id, start, minutes: 60);

        await (await second.BookAsync(socket.Id, start.AddMinutes(30))).ProblemAsync(HttpStatusCode.Conflict, "slot_taken");
        await (await second.BookAsync(socket.Id, start.AddMinutes(-45))).ProblemAsync(HttpStatusCode.Conflict, "slot_taken");
        await second.BookOkAsync(socket.Id, start.AddMinutes(60));

        // The refused attempts charged nothing.
        Assert.Single(await second.PaymentsAsync());
    }

    [Fact]
    public async Task Two_drivers_booking_the_same_slot_at_once_get_exactly_one_appointment()
    {
        var socket = await factory.AddSocketAsync();
        var drivers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => BookingDriver.CreateAsync(_client)));
        var start = Slot(TimeSpan.FromHours(7));

        var responses = await Task.WhenAll(drivers.Select(d => d.BookAsync(socket.Id, start)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Fact]
    public async Task A_declined_fee_books_nothing()
    {
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(_client, card: DeclinedCard);
        var start = Slot(TimeSpan.FromHours(4));

        await (await driver.BookAsync(socket.Id, start)).ProblemAsync(HttpStatusCode.PaymentRequired, "payment_declined");

        Assert.Empty(await driver.AppointmentsAsync());
        var someoneElse = await BookingDriver.CreateAsync(_client);
        await someoneElse.BookOkAsync(socket.Id, start);
    }

    [Fact]
    public async Task Booking_needs_a_card_a_matching_car_and_a_proper_time()
    {
        var ccs = await factory.AddSocketAsync();
        var chademo = await factory.AddSocketAsync(ConnectorType.Chademo, 50);
        var withoutCard = await BookingDriver.CreateAsync(_client, card: null);
        var driver = await BookingDriver.CreateAsync(_client);
        var start = Slot(TimeSpan.FromHours(2));

        await (await withoutCard.BookAsync(ccs.Id, start)).ProblemAsync(HttpStatusCode.BadRequest, "card_required");
        await (await driver.BookAsync(chademo.Id, start)).ProblemAsync(HttpStatusCode.BadRequest, "vehicle_incompatible");
        await (await driver.BookAsync(ccs.Id, start.AddMinutes(7))).ProblemAsync(HttpStatusCode.BadRequest, "start_not_on_slot");
        await (await driver.BookAsync(ccs.Id, start.AddDays(-1))).ProblemAsync(HttpStatusCode.BadRequest, "start_in_past");
        await (await driver.BookAsync(ccs.Id, start.AddDays(8))).ProblemAsync(HttpStatusCode.BadRequest, "start_too_far");
        await (await driver.BookAsync(ccs.Id, start, minutes: 20)).ProblemAsync(HttpStatusCode.BadRequest, "invalid_duration");
        await (await driver.BookAsync(ccs.Id, start, minutes: 240)).ProblemAsync(HttpStatusCode.BadRequest, "invalid_duration");
        await (await driver.BookAsync(ccs.Id, start, vehicleId: withoutCard.Vehicle.Id)).ProblemAsync(HttpStatusCode.NotFound, "vehicle_not_found");

        Assert.Empty(await driver.PaymentsAsync());
    }

    [Fact]
    public async Task A_driver_has_at_most_three_upcoming_appointments_and_none_overlapping()
    {
        var driver = await BookingDriver.CreateAsync(_client);
        var start = Slot(TimeSpan.FromHours(2));
        var sockets = new List<Connector>();
        for (var i = 0; i < 4; i++)
        {
            sockets.Add(await factory.AddSocketAsync());
        }

        await (await driver.BookAsync(sockets[1].Id, start.AddMinutes(30))).ReadAsync<AppointmentDto>(HttpStatusCode.Created);
        await (await driver.BookAsync(sockets[0].Id, start)).ProblemAsync(HttpStatusCode.Conflict, "overlapping_appointment");
        await driver.BookOkAsync(sockets[0].Id, start.AddHours(2));
        await driver.BookOkAsync(sockets[2].Id, start.AddHours(4));

        await (await driver.BookAsync(sockets[3].Id, start.AddHours(6))).ProblemAsync(HttpStatusCode.Conflict, "too_many_appointments");
    }

    [Fact]
    public async Task Cancelling_an_hour_ahead_refunds_the_fee()
    {
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(_client);
        var appointment = await driver.BookOkAsync(socket.Id, Slot(TimeSpan.FromHours(3)));

        var result = await (await driver.SendAsync(HttpMethod.Post, $"/api/appointments/{appointment.Id}/cancel"))
            .ReadAsync<CancelAppointmentResult>();

        Assert.True(result.Refunded);
        Assert.Equal(AppointmentStatus.Cancelled, result.Appointment.Status);
        var fee = Assert.Single(await driver.PaymentsAsync());
        Assert.Equal(PaymentStatus.Refunded, fee.Status);
        Assert.NotNull(fee.RefundedAt);

        Assert.Empty(await driver.AppointmentsAsync());
        Assert.Single(await driver.AppointmentsAsync("past"));

        await (await driver.SendAsync(HttpMethod.Post, $"/api/appointments/{appointment.Id}/cancel"))
            .ProblemAsync(HttpStatusCode.Conflict, "appointment_not_cancellable");
    }

    [Fact]
    public async Task Cancelling_late_keeps_the_fee_and_frees_the_socket()
    {
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(_client);
        var start = Slot(TimeSpan.FromHours(3));
        var appointment = await driver.BookOkAsync(socket.Id, start);
        // Now it starts in about half an hour.
        await factory.ShiftAppointmentAsync(appointment.Id, Slot(TimeSpan.FromMinutes(30)) - start);

        var result = await (await driver.SendAsync(HttpMethod.Post, $"/api/appointments/{appointment.Id}/cancel"))
            .ReadAsync<CancelAppointmentResult>();

        Assert.False(result.Refunded);
        Assert.Equal(PaymentStatus.Succeeded, Assert.Single(await driver.PaymentsAsync()).Status);
        var other = await BookingDriver.CreateAsync(_client);
        await other.BookOkAsync(socket.Id, result.Appointment.StartsAt);
    }

    [Fact]
    public async Task An_appointment_nobody_shows_up_for_becomes_a_no_show()
    {
        var socket = await factory.AddSocketAsync();
        var driver = await BookingDriver.CreateAsync(_client);
        var start = Slot(TimeSpan.FromHours(2));
        var appointment = await driver.BookOkAsync(socket.Id, start);
        await factory.ShiftAppointmentAsync(appointment.Id, -(start - DateTimeOffset.UtcNow) - TimeSpan.FromMinutes(20));

        await factory.RunHousekeepingAsync();

        var after = await (await driver.SendAsync(HttpMethod.Get, $"/api/appointments/{appointment.Id}")).ReadAsync<AppointmentDto>();
        Assert.Equal(AppointmentStatus.NoShow, after.Status);
        Assert.Equal(PaymentStatus.Succeeded, Assert.Single(await driver.PaymentsAsync()).Status);
        // The socket is free again for a walk-in.
        await (await (await BookingDriver.CreateAsync(_client)).StartAsync(socket.Id)).ReadAsync<SessionDto>(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Other_drivers_appointments_are_not_visible()
    {
        var socket = await factory.AddSocketAsync();
        var owner = await BookingDriver.CreateAsync(_client);
        var other = await BookingDriver.CreateAsync(_client);
        var appointment = await owner.BookOkAsync(socket.Id, Slot(TimeSpan.FromHours(2)));

        await (await other.SendAsync(HttpMethod.Get, $"/api/appointments/{appointment.Id}"))
            .ProblemAsync(HttpStatusCode.NotFound, "appointment_not_found");
        await (await other.SendAsync(HttpMethod.Post, $"/api/appointments/{appointment.Id}/cancel"))
            .ProblemAsync(HttpStatusCode.NotFound, "appointment_not_found");
    }

    private static DateTime TurkishDate(DateTimeOffset instant) =>
        TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")).DateTime;
}
