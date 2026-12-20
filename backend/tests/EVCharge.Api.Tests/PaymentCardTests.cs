using System.Net;
using EVCharge.Api.Tests.Infrastructure;
using EVCharge.Core.Entities;
using EVCharge.Core.Payments;
using EVCharge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EVCharge.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class PaymentCardTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task A_card_is_saved_without_its_number_and_the_first_is_the_default()
    {
        var driver = await BookingDriver.CreateAsync(_client, card: null);

        var visa = await (await driver.AddCardAsync("4111 1111 1111 1111")).ReadAsync<PaymentCardDto>(HttpStatusCode.Created);
        var mastercard = await (await driver.AddCardAsync("5555-5555-5555-4444")).ReadAsync<PaymentCardDto>(HttpStatusCode.Created);

        Assert.Equal((CardBrand.Visa, "1111", true), (visa.Brand, visa.Last4, visa.IsDefault));
        Assert.Equal((CardBrand.Mastercard, "4444", false), (mastercard.Brand, mastercard.Last4, mastercard.IsDefault));
        Assert.Equal("DENEME SÜRÜCÜ", visa.Holder);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.PaymentCards.AsNoTracking().SingleAsync(c => c.Id == visa.Id);
        Assert.DoesNotContain("41111111", stored.ProviderToken);
    }

    [Theory]
    [InlineData("4111 1111 1111 1112", "invalid_card_number")] // fails the check digit
    [InlineData("1234 5678 9012 3452", "unsupported_card")] // valid digits, unknown brand
    [InlineData("4111 abcd 1111 1111", "invalid_card_number")]
    public async Task Bad_card_numbers_are_rejected(string number, string code)
    {
        var driver = await BookingDriver.CreateAsync(_client, card: null);

        await (await driver.AddCardAsync(number)).ProblemAsync(HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task An_expired_card_is_rejected()
    {
        var driver = await BookingDriver.CreateAsync(_client, card: null);

        await (await driver.AddCardAsync(BookingDriver.GoodCard, expiryYear: DateTime.UtcNow.Year - 1))
            .ProblemAsync(HttpStatusCode.BadRequest, "card_expired");
    }

    [Fact]
    public async Task Deleting_the_default_card_hands_it_on_and_other_drivers_cards_are_out_of_reach()
    {
        var driver = await BookingDriver.CreateAsync(_client);
        var other = await BookingDriver.CreateAsync(_client);
        var second = await (await driver.AddCardAsync("5555 5555 5555 4444")).ReadAsync<PaymentCardDto>(HttpStatusCode.Created);
        var cards = await (await driver.SendAsync(HttpMethod.Get, "/api/payment-cards")).ReadAsync<List<PaymentCardDto>>();
        var first = cards.Single(c => c.IsDefault);

        await (await other.SendAsync(HttpMethod.Delete, $"/api/payment-cards/{first.Id}"))
            .ProblemAsync(HttpStatusCode.NotFound, "card_not_found");
        Assert.Equal(HttpStatusCode.NoContent, (await driver.SendAsync(HttpMethod.Delete, $"/api/payment-cards/{first.Id}")).StatusCode);

        var left = await (await driver.SendAsync(HttpMethod.Get, "/api/payment-cards")).ReadAsync<List<PaymentCardDto>>();
        Assert.Equal(second.Id, Assert.Single(left).Id);
        Assert.True(left[0].IsDefault);
    }
}
