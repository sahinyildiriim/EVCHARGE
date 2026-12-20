using EVCharge.Core.Payments;
using Microsoft.Extensions.Options;

namespace EVCharge.Infrastructure.Payments.Iyzico;

/// <summary>
/// "dotnet run -- check-iyzico": runs every call the app makes against the iyzico sandbox with
/// iyzico's own test card, and reports each step. Refuses to run against anything but the sandbox.
/// </summary>
public sealed class IyzicoSandboxCheck(IPaymentProvider provider, IOptions<IyzicoOptions> options)
{
    /// <summary>iyzico's sandbox test card (Halkbank, Mastercard).</summary>
    private const string TestCard = "5528790000000008";

    public async Task<bool> RunAsync(TextWriter output, CancellationToken ct)
    {
        if (provider is not IyzicoPaymentProvider)
        {
            output.WriteLine("Payments:Provider 'Iyzico' değil; kontrol edilecek bir şey yok.");
            return false;
        }

        if (!options.Value.BaseUrl.Contains("sandbox", StringComparison.OrdinalIgnoreCase))
        {
            output.WriteLine("Bu kontrol yalnızca iyzico sandbox adresinde çalışır.");
            return false;
        }

        var ok = true;
        var payer = Guid.NewGuid();
        PaymentOrder Order(string id, decimal amount) =>
            new($"check-{id}-{payer:N}", amount, "EVCharge sandbox kontrolü", "Şarj", payer, "Sandbox Deneme", "sandbox-check@example.com");

        void Report(string step, bool succeeded, string? detail = null)
        {
            ok &= succeeded;
            output.WriteLine($"{(succeeded ? "TAMAM " : "HATA  ")} {step}{(detail is null ? "" : " — " + detail)}");
        }

        var saved = await provider.SaveCardAsync(
            new CardDetails("Sandbox Deneme", TestCard, 12, DateTime.UtcNow.Year + 2, "123"),
            new CardOwner(payer, "sandbox-check@example.com", null), ct);
        Report("Kart saklama", saved.Succeeded, saved.FailureReason);
        if (!saved.Succeeded)
        {
            return false;
        }

        var card = new StoredCard(saved.CustomerKey, saved.Token!);

        var second = await provider.SaveCardAsync(
            new CardDetails("Sandbox Deneme", "5890040000000016", 12, DateTime.UtcNow.Year + 2, "123"),
            new CardOwner(payer, "sandbox-check@example.com", saved.CustomerKey), ct);
        Report("Aynı müşteriye ikinci kart", second.Succeeded && second.CustomerKey == saved.CustomerKey, second.FailureReason);

        var charge = await provider.ChargeAsync(card, Order("charge", 25m), ct);
        Report("Kayıtlı karttan 25,00 ₺ çekim", charge.Succeeded, charge.FailureReason);
        if (charge.Succeeded)
        {
            var refund = await provider.RefundAsync(charge.Reference!, 25m, ct);
            Report("25,00 ₺ iade", refund.Succeeded, refund.FailureReason);
        }

        var hold = await provider.AuthorizeAsync(card, Order("hold", 100m), ct);
        Report("Kayıtlı karta 100,00 ₺ ön provizyon", hold.Succeeded, hold.FailureReason);
        if (hold.Succeeded)
        {
            var capture = await provider.CaptureAsync(hold.Reference!, 37.45m, ct);
            Report("Provizyondan 37,45 ₺ kısmi tahsilat", capture.Succeeded, capture.FailureReason);
        }

        var unused = await provider.AuthorizeAsync(card, Order("release", 50m), ct);
        Report("50,00 ₺ ön provizyon (bırakılacak)", unused.Succeeded, unused.FailureReason);
        if (unused.Succeeded)
        {
            var release = await provider.ReleaseAsync(unused.Reference!, ct);
            Report("Kullanılmayan provizyonu bırakma", release.Succeeded, release.FailureReason);
        }

        var declinedCard = await provider.SaveCardAsync(
            new CardDetails("Sandbox Deneme", "4111111111111129", 12, DateTime.UtcNow.Year + 2, "123"),
            new CardOwner(payer, "sandbox-check@example.com", saved.CustomerKey), ct);
        if (declinedCard.Succeeded)
        {
            var declined = await provider.AuthorizeAsync(new StoredCard(declinedCard.CustomerKey, declinedCard.Token!), Order("declined", 10m), ct);
            Report("Bakiyesi yetersiz kart reddediliyor", !declined.Succeeded, declined.FailureReason);
            await provider.DeleteCardAsync(new StoredCard(declinedCard.CustomerKey, declinedCard.Token!), ct);
        }
        else
        {
            Report("Bakiyesi yetersiz kart saklama", false, declinedCard.FailureReason);
        }

        await provider.DeleteCardAsync(card, ct);
        if (second.Succeeded)
        {
            await provider.DeleteCardAsync(new StoredCard(second.CustomerKey, second.Token!), ct);
        }

        output.WriteLine("Kartlar silindi.");
        return ok;
    }
}
