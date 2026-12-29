using Microsoft.Extensions.Configuration;

namespace Northwind.Core.Services.Payments;

/// <summary>
/// Builds the isolated Zarinpal transport from configuration. Checkout stays
/// unavailable (503) until MerchantId, CallbackUrl and ClientBaseUrl are all
/// configured; real merchant secrets belong in environment variables or a
/// secret store, never in source files.
/// </summary>
public sealed class ZarinpalGatewayFactory
{
    private readonly string? _merchantId;
    private readonly Uri? _callback;
    private readonly bool _sandbox;

    public ZarinpalGatewayFactory(IConfiguration configuration)
    {
        var section = configuration.GetSection("Payments:Zarinpal");

        if (Guid.TryParseExact(section["MerchantId"], "D", out var id) && id != Guid.Empty)
            _merchantId = id.ToString("D");

        if (Uri.TryCreate(section["CallbackUrl"], UriKind.Absolute, out var callbackUri)
            && callbackUri.Scheme == Uri.UriSchemeHttps
            && string.IsNullOrEmpty(callbackUri.UserInfo)
            && string.IsNullOrEmpty(callbackUri.Query)
            && string.IsNullOrEmpty(callbackUri.Fragment))
            _callback = callbackUri;

        if (Uri.TryCreate(section["ClientBaseUrl"], UriKind.Absolute, out var clientUri)
            && (clientUri.Scheme == Uri.UriSchemeHttps || clientUri.Scheme == Uri.UriSchemeHttp))
            ClientBaseUrl = clientUri.AbsoluteUri.TrimEnd('/');

        _sandbox = section.GetValue<bool>("Sandbox");
    }

    /// <summary>True only when merchant, gateway callback and storefront base are all usable.</summary>
    public bool IsConfigured => _merchantId is not null && _callback is not null && ClientBaseUrl is not null;

    /// <summary>Storefront origin (no trailing slash) used for post-payment landing URLs.</summary>
    public string? ClientBaseUrl { get; }

    /// <summary>A fresh transport per payment attempt; dispose it at the call site.</summary>
    public ZarinpalGateway? Create()
        => IsConfigured ? ZarinpalGateway.Create(_merchantId!, _callback!, _sandbox) : null;

    /// <summary>Resumes an already-issued attempt without contacting the gateway again.</summary>
    public string StartPayUri(string authority)
        => (_sandbox ? "https://sandbox.zarinpal.com/" : "https://payment.zarinpal.com/") + "pg/StartPay/" + authority;

    /// <summary>Landing page on the storefront after the gateway callback.</summary>
    public string ClientResultUrl(Guid? requestId, string status)
        => $"{ClientBaseUrl}/checkout/result?status={status}"
           + (requestId.HasValue ? $"&requestId={requestId.Value:N}" : "");
}
