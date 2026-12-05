using System.Text.Json;
using Northwind.Core.Models.Content;

namespace Northwind.Core.Services.Content;

public static class SocialLinksCodec
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static SocialLinksViewModel Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try
        {
            var v = JsonSerializer.Deserialize<SocialLinksViewModel>(json, Options) ?? new();
            return new(Clean(v.Instagram), Clean(v.Telegram), Clean(v.WhatsApp), Clean(v.LinkedIn), Clean(v.YouTube), Clean(v.Aparat), Clean(v.X));
        }
        catch (JsonException) { return new(); }
    }

    public static string Write(SocialLinksInput input) => JsonSerializer.Serialize(new SocialLinksViewModel(
        Clean(input.Instagram), Clean(input.Telegram), Clean(input.WhatsApp), Clean(input.LinkedIn),
        Clean(input.YouTube), Clean(input.Aparat), Clean(input.X)), Options);

    private static string Clean(string? raw)
    {
        var value = raw?.Trim() ?? "";
        if (value.Length > 500 || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo)) return "";
        return value;
    }
}
