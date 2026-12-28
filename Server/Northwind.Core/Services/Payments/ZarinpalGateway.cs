using System.Net.Http.Json;
using System.Text.Json;

namespace Northwind.Core.Services.Payments;

/// <summary>
/// Low-level Zarinpal v4 transport. This class is NOT connected to checkout,
/// cannot mutate orders, and never treats a browser callback as verification.
/// The future caller must persist the authority, order amount and state before
/// redirecting, and implement durable idempotency and reconciliation.
/// </summary>
public sealed class ZarinpalGateway : IDisposable
{
    private const int MaximumResponseBytes = 64 * 1024;
    private readonly HttpClient _http;
    private readonly string _merchantId;
    private readonly Uri _callback;
    private readonly Uri _baseUri;

    private ZarinpalGateway(HttpClient http, string merchantId, Uri callback, bool sandbox)
    {
        if (!Guid.TryParseExact(merchantId, "D", out var id) || id == Guid.Empty)
            throw new ArgumentException("A valid nonempty merchant ID is required.", nameof(merchantId));
        if (!callback.IsAbsoluteUri || callback.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(callback.UserInfo) || !string.IsNullOrEmpty(callback.Fragment) ||
            !string.IsNullOrEmpty(callback.Query))
            throw new ArgumentException("An absolute HTTPS callback without user info, query or fragment is required.", nameof(callback));
        _http = http;
        _merchantId = id.ToString("D");
        _callback = callback;
        _baseUri = new Uri(sandbox ? "https://sandbox.zarinpal.com/" : "https://payment.zarinpal.com/");
    }

    /// <summary>For production use only after checkout and reconciliation are implemented and reviewed.</summary>
    public static ZarinpalGateway Create(string merchantId, Uri callback, bool sandbox = false)
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
        try { return new ZarinpalGateway(client, merchantId, callback, sandbox); }
        catch { client.Dispose(); throw; }
    }

    /// <summary>Injects a local fake transport for isolated tests; never register this in production.</summary>
    public static ZarinpalGateway CreateForTests(HttpMessageHandler handler, string merchantId, Uri callback, bool sandbox = true)
    {
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
        try { return new ZarinpalGateway(client, merchantId, callback, sandbox); }
        catch { client.Dispose(); throw; }
    }

    public sealed record PaymentRequest(string Authority, Uri RedirectUri);
    public sealed record Verification(bool PreviouslyVerified, long ReferenceId);

    /// <summary>
    /// Call only for an immutable persisted pending order. On an uncertain
    /// request outcome, never assume failure or automatically create another
    /// attempt; reconcile with the provider and your durable local state.
    /// </summary>
    public async Task<PaymentRequest> RequestAsync(decimal storedAmountToman, CancellationToken ct = default)
    {
        var amount = Rial(storedAmountToman);
        using var doc = await SendAsync("pg/v4/payment/request.json", new {
            merchant_id = _merchantId, amount, currency = "IRR", callback_url = _callback.AbsoluteUri,
            description = "پرداخت سفارش"
        }, ct);
        var data = Data(doc);
        var code = Code(data);
        if (code != 100) throw new ZarinpalRejectedException(code);
        if (!data.TryGetProperty("authority", out var authorityValue) || authorityValue.ValueKind != JsonValueKind.String)
            throw new ZarinpalUnknownOutcomeException("پاسخ درگاه شناسهٔ پرداخت معتبر ندارد.");
        var authority = authorityValue.GetString();
        if (!ValidAuthority(authority)) throw new ZarinpalUnknownOutcomeException("پاسخ درگاه شناسهٔ پرداخت معتبر ندارد.");
        return new PaymentRequest(authority!, new Uri(_baseUri, "pg/StartPay/" + authority));
    }

    /// <summary>
    /// Call with the locally persisted authority and immutable amount, never
    /// values supplied by the callback browser. Success must be committed to
    /// the order atomically with the package snapshot and entitlements.
    /// </summary>
    public async Task<Verification> VerifyAsync(string storedAuthority, decimal storedAmountToman, CancellationToken ct = default)
    {
        if (!ValidAuthority(storedAuthority)) throw new ArgumentException("Invalid authority.", nameof(storedAuthority));
        var amount = Rial(storedAmountToman);
        using var doc = await SendAsync("pg/v4/payment/verify.json", new {
            merchant_id = _merchantId, amount, authority = storedAuthority
        }, ct);
        var data = Data(doc);
        var code = Code(data);
        if (code is not (100 or 101)) throw new ZarinpalRejectedException(code);
        if (!data.TryGetProperty("ref_id", out var refValue) ||
            !(refValue.ValueKind == JsonValueKind.Number && refValue.TryGetInt64(out var refId)) || refId <= 0)
            throw new ZarinpalUnknownOutcomeException("نتیجهٔ پرداخت شمارهٔ پیگیری معتبر ندارد؛ بررسی مجدد لازم است.");
        return new Verification(code == 101, refId);
    }

    private static long Rial(decimal amountToman)
    {
        decimal amount;
        try { amount = checked(amountToman * 10m); }
        catch (OverflowException) { throw new ArgumentOutOfRangeException(nameof(amountToman)); }
        // No rounding or truncation: fractional rials must be resolved by the
        // future final-pricing policy before the amount is persisted.
        if (amount < 10_000m || amount > long.MaxValue || amount != decimal.Truncate(amount))
            throw new ArgumentOutOfRangeException(nameof(amountToman), "The amount must be a whole number of rials and meet the gateway minimum.");
        return (long)amount;
    }

    private static bool ValidAuthority(string? value) => value is { Length: >= 1 and <= 128 } && value.All(char.IsAsciiLetterOrDigit);
    private static JsonElement Data(JsonDocument doc)
        => doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
            ? data : throw new ZarinpalUnknownOutcomeException("پاسخ درگاه قابل بررسی نیست.");
    private static int Code(JsonElement data)
        => data.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var value)
            ? value : throw new ZarinpalUnknownOutcomeException("کد پاسخ درگاه معتبر نیست.");

    private async Task<JsonDocument> SendAsync(string endpoint, object body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_baseUri, endpoint)) { Content = JsonContent.Create(body) };
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaximumResponseBytes)
                throw new ZarinpalUnknownOutcomeException("وضعیت ارتباط با درگاه مشخص نیست؛ نیاز به بررسی دارد.");
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var bytes = new byte[4096];
            int read;
            while ((read = await stream.ReadAsync(bytes, ct)) != 0)
            {
                if (buffer.Length + read > MaximumResponseBytes) throw new ZarinpalUnknownOutcomeException("پاسخ درگاه معتبر نیست.");
                buffer.Write(bytes, 0, read);
            }
            buffer.Position = 0;
            return await JsonDocument.ParseAsync(buffer, cancellationToken: ct);
        }
        catch (ZarinpalUnknownOutcomeException) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or IOException)
        { throw new ZarinpalUnknownOutcomeException("وضعیت ارتباط با درگاه مشخص نیست؛ نیاز به بررسی دارد.", ex); }
    }

    public void Dispose() => _http.Dispose();
}

/// <summary>An explicit provider rejection; this alone never creates an order or entitlement.</summary>
public sealed class ZarinpalRejectedException(int code) : Exception("درخواست پرداخت توسط درگاه پذیرفته نشد.")
{
    public int Code { get; } = code;
}

/// <summary>Timeouts, invalid responses and uncertain transport results require reconciliation, not automatic charging.</summary>
public sealed class ZarinpalUnknownOutcomeException(string message, Exception? inner = null) : Exception(message, inner);
