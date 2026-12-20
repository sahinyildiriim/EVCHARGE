using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EVCharge.Core.Payments;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EVCharge.Infrastructure.Payments.Iyzico;

/// <summary>The "Iyzico" configuration section. The keys live in user-secrets, never in appsettings.</summary>
public sealed class IyzicoOptions
{
    public const string Section = "Iyzico";

    public string BaseUrl { get; set; } = "https://sandbox-api.iyzipay.com/";
    public string ApiKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;

    // iyzico requires a buyer with an identity number, phone and address on every payment. The
    // app does not ask drivers for these, so these stand in (values iyzico accepts).
    public string BuyerIdentityNumber { get; set; } = "11111111111";
    public string BuyerPhone { get; set; } = "+905000000000";
    public string BuyerAddress { get; set; } = "İstanbul";
    public string BuyerCity { get; set; } = "Istanbul";
    public string BuyerCountry { get; set; } = "Turkey";

    /// <summary>Sent as the buyer's IP, which iyzico requires; the API does not pass the phone's IP down.</summary>
    public string BuyerIp { get; set; } = "85.34.78.112";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(SecretKey);
}

/// <summary>
/// iyzico over its REST API, signed with IYZWSv2 (HMAC-SHA256). Cards are kept in iyzico's card
/// storage; we only hold the cardUserKey and cardToken it returns. No 3D Secure yet.
/// </summary>
public sealed class IyzicoPaymentProvider(HttpClient http, IOptions<IyzicoOptions> options, ILogger<IyzicoPaymentProvider> logger)
    : IPaymentProvider
{
    private const string Locale = "tr";
    private const string Currency = "TRY";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private IyzicoOptions O => options.Value;

    public string Name => "iyzico";

    public async Task<CardTokenization> SaveCardAsync(CardDetails card, CardOwner owner, CancellationToken ct)
    {
        var body = new Dictionary<string, object?>
        {
            ["locale"] = Locale,
            ["conversationId"] = "card-" + Guid.NewGuid().ToString("N"),
            ["externalId"] = owner.UserId.ToString("N"),
            ["card"] = new
            {
                cardAlias = "EVCharge",
                cardHolderName = card.Holder,
                cardNumber = card.Number,
                expireMonth = card.ExpiryMonth.ToString("00", CultureInfo.InvariantCulture),
                expireYear = card.ExpiryYear.ToString(CultureInfo.InvariantCulture),
            },
        };
        if (owner.CustomerKey is { } key)
        {
            body["cardUserKey"] = key;
        }
        else
        {
            body["email"] = owner.Email;
        }

        var response = await SendAsync(HttpMethod.Post, "/cardstorage/card", body, ct);
        return response.Succeeded
            ? new CardTokenization(true, response.Text("cardToken"), response.Text("cardUserKey"), null)
            : new CardTokenization(false, null, null, response.Error);
    }

    public async Task DeleteCardAsync(StoredCard card, CancellationToken ct)
    {
        var response = await SendAsync(HttpMethod.Delete, "/cardstorage/card", new
        {
            locale = Locale,
            conversationId = "card-delete-" + Guid.NewGuid().ToString("N"),
            cardUserKey = card.CustomerKey,
            cardToken = card.Token,
        }, ct);
        if (!response.Succeeded)
        {
            // The card is gone on our side either way; a stale card at iyzico can never be charged by us.
            logger.LogWarning("iyzico did not delete a stored card: {Error}", response.Error);
        }
    }

    public Task<ChargeResult> ChargeAsync(StoredCard card, PaymentOrder order, CancellationToken ct) =>
        PayAsync("/payment/auth", card, order, ct);

    public Task<ChargeResult> AuthorizeAsync(StoredCard card, PaymentOrder order, CancellationToken ct) =>
        PayAsync("/payment/preauth", card, order, ct);

    public async Task<ChargeResult> CaptureAsync(string authorizationReference, decimal amount, CancellationToken ct)
    {
        var response = await SendAsync(HttpMethod.Post, "/payment/postauth", new
        {
            locale = Locale,
            conversationId = "capture-" + authorizationReference,
            paymentId = authorizationReference,
            paidPrice = Money(amount),
            ip = O.BuyerIp,
            currency = Currency,
        }, ct);
        return response.ToResult("paymentId");
    }

    public async Task<ChargeResult> ReleaseAsync(string authorizationReference, CancellationToken ct)
    {
        var response = await SendAsync(HttpMethod.Post, "/payment/cancel", new
        {
            locale = Locale,
            conversationId = "release-" + authorizationReference,
            paymentId = authorizationReference,
            ip = O.BuyerIp,
        }, ct);
        return response.ToResult("paymentId");
    }

    public async Task<ChargeResult> RefundAsync(string paymentReference, decimal amount, CancellationToken ct)
    {
        var response = await SendAsync(HttpMethod.Post, "/v2/payment/refund", new
        {
            locale = Locale,
            conversationId = "refund-" + paymentReference,
            paymentId = paymentReference,
            price = Money(amount),
            ip = O.BuyerIp,
            currency = Currency,
        }, ct);
        return response.ToResult("paymentId");
    }

    private async Task<ChargeResult> PayAsync(string path, StoredCard card, PaymentOrder order, CancellationToken ct)
    {
        var (name, surname) = SplitName(order.PayerName);
        var address = new { contactName = order.PayerName, city = O.BuyerCity, country = O.BuyerCountry, address = O.BuyerAddress };
        var price = Money(order.Amount);

        var response = await SendAsync(HttpMethod.Post, path, new
        {
            locale = Locale,
            conversationId = order.OrderId,
            price,
            paidPrice = price,
            currency = Currency,
            installment = 1,
            basketId = order.OrderId,
            paymentChannel = "MOBILE",
            paymentGroup = "PRODUCT",
            paymentCard = new { cardUserKey = card.CustomerKey, cardToken = card.Token },
            buyer = new
            {
                id = order.PayerId.ToString("N"),
                name,
                surname,
                gsmNumber = O.BuyerPhone,
                email = order.PayerEmail,
                identityNumber = O.BuyerIdentityNumber,
                registrationAddress = O.BuyerAddress,
                ip = O.BuyerIp,
                city = O.BuyerCity,
                country = O.BuyerCountry,
            },
            billingAddress = address,
            shippingAddress = address,
            basketItems = new[]
            {
                new { id = order.OrderId, name = Truncate(order.Description, 100), category1 = order.Category, itemType = "VIRTUAL", price },
            },
        }, ct);
        return response.ToResult("paymentId");
    }

    private async Task<IyzicoResponse> SendAsync(HttpMethod method, string path, object body, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(body, Json);
        var random = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)
            + RandomNumberGenerator.GetInt32(100_000_000, 999_999_999).ToString(CultureInfo.InvariantCulture);

        using var request = new HttpRequestMessage(method, path.TrimStart('/'))
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Authorization", Authorization(random, path, json));
        request.Headers.TryAddWithoutValidation("x-iyzi-rnd", random);

        try
        {
            using var response = await http.SendAsync(request, ct);
            var text = await response.Content.ReadAsStringAsync(ct);
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
            var result = new IyzicoResponse(document.RootElement.Clone());
            if (!result.Succeeded)
            {
                // The error code and message only: never the request, which can hold a card number.
                logger.LogWarning("iyzico {Path} failed: {Code} {Message}", path, result.Text("errorCode"), result.Text("errorMessage"));
            }

            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "iyzico {Path} could not be reached", path);
            return IyzicoResponse.Unreachable;
        }
    }

    /// <summary>IYZWSv2: base64("apiKey:..&amp;randomKey:..&amp;signature:" + hex(HMAC-SHA256(secret, random + path + body))).</summary>
    private string Authorization(string random, string path, string body)
    {
        var signature = Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(O.SecretKey), Encoding.UTF8.GetBytes(random + path + body)));
        var token = $"apiKey:{O.ApiKey}&randomKey:{random}&signature:{signature}";
        return "IYZWSv2 " + Convert.ToBase64String(Encoding.UTF8.GetBytes(token));
    }

    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static (string Name, string Surname) SplitName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => ("EVCharge", "Sürücü"),
            1 => (parts[0], parts[0]),
            _ => (string.Join(' ', parts[..^1]), parts[^1]),
        };
    }

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length];

    private sealed record IyzicoResponse(JsonElement Root)
    {
        public static readonly IyzicoResponse Unreachable =
            new(JsonDocument.Parse("""{"status":"failure","errorMessage":"Ödeme sağlayıcısına ulaşılamadı. Lütfen tekrar deneyin."}""").RootElement.Clone());

        public bool Succeeded => Text("status") == "success";

        public string Error => Text("errorMessage") ?? "Ödeme gerçekleştirilemedi.";

        public string? Text(string property) =>
            Root.ValueKind == JsonValueKind.Object && Root.TryGetProperty(property, out var value)
                ? value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Number => value.GetRawText(),
                    _ => null,
                }
                : null;

        public ChargeResult ToResult(string referenceProperty) =>
            Succeeded ? new ChargeResult(true, Text(referenceProperty), null) : new ChargeResult(false, null, Error);
    }
}
