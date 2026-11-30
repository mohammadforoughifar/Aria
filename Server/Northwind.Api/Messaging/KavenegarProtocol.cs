// پروتکلِ HTTP کاوه‌نگار — ساختِ نشانی و خواندنِ پاسخ، جدا از ارسال.
//
// چرا جدا؟ چون این دو تابع «قرارداد» هستند و باید بدونِ پایگاه‌داده و شبکه هم
// آزمودنی باشند. کلاسِ ارسال (KavenegarSmsSender) فقط این‌ها را صدا می‌زند و
// نتیجهٔ شبکه را مدیریت می‌کند.

using System.Globalization;
using System.Net;
using System.Text.Json;
using Northwind.Core.Services.Messaging;

namespace Northwind.Api.Messaging;

public static class KavenegarProtocol
{
    /// <summary>نشانیِ ارسالِ الگویی: <c>{base}{key}/verify/lookup.json</c>.</summary>
    public static string PatternUrl(string baseUrl, string apiKey, string receptor,
        string patternCode, IReadOnlyList<string?> tokens)
    {
        var query = new List<string>
        {
            "receptor=" + Uri.EscapeDataString(receptor),
            "template=" + Uri.EscapeDataString(patternCode.Trim())
        };

        // پنج پارامترِ کاوه‌نگار: token، token2، token3، token10، token20.
        // هر جایگاهی که خالی باشد فرستاده نمی‌شود (مثلِ کادرِ خالیِ پنل).
        for (var i = 0; i < tokens.Count && i < KavenegarTokens.Max; i++)
        {
            if (!string.IsNullOrWhiteSpace(tokens[i]))
                query.Add($"{KavenegarTokens.At(i)}=" + Uri.EscapeDataString(tokens[i]!));
        }

        return $"{Normalize(baseUrl)}{Uri.EscapeDataString(apiKey)}/verify/lookup.json?" + string.Join('&', query);
    }

    /// <summary>نشانیِ ارسالِ متنی: <c>{base}{key}/sms/send.json</c>. بدونِ خطِ فرستنده null.</summary>
    public static string? PlainUrl(string baseUrl, string apiKey, string receptor,
        string? sender, string? message)
    {
        if (string.IsNullOrWhiteSpace(sender)) return null;

        var text = string.IsNullOrWhiteSpace(message) ? "پیامِ آزمایشی" : message;

        return $"{Normalize(baseUrl)}{Uri.EscapeDataString(apiKey)}/sms/send.json" +
               $"?receptor={Uri.EscapeDataString(receptor)}" +
               $"&sender={Uri.EscapeDataString(sender)}" +
               $"&message={Uri.EscapeDataString(text)}";
    }

    /// <summary>
    /// بدنهٔ پاسخ: <c>{"return":{"status":200,"message":"تایید شد"},
    /// "entries":[{"messageid":123,…}]}</c>. کدِ ۲۰۰ = پذیرفته شد.
    /// </summary>
    public static SmsSendResult Parse(string json, HttpStatusCode httpStatus)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var status = 0;
            var message = "";

            if (root.TryGetProperty("return", out var ret))
            {
                if (ret.TryGetProperty("status", out var st) && st.ValueKind == JsonValueKind.Number)
                    status = st.GetInt32();
                if (ret.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                    message = msg.GetString() ?? "";
            }

            string? messageId = null;
            if (root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in entries.EnumerateArray())
                {
                    if (entry.TryGetProperty("messageid", out var id))
                    {
                        messageId = id.ValueKind switch
                        {
                            JsonValueKind.Number => id.GetInt64().ToString(CultureInfo.InvariantCulture),
                            JsonValueKind.String => id.GetString(),
                            _ => null
                        };
                        break;
                    }
                }
            }

            if (status == 200) return SmsSendResult.Ok(messageId);

            // پاسخِ بی‌ساختار ولی ۲۰۰ — سرویس‌دهنده پذیرفته است.
            if (status == 0 && httpStatus == HttpStatusCode.OK) return SmsSendResult.Ok(messageId);

            return SmsSendResult.Fail(string.IsNullOrWhiteSpace(message)
                ? $"سرویس‌دهندهٔ پیامک خطا داد (کدِ {(status == 0 ? (int)httpStatus : status)})."
                : $"سرویس‌دهندهٔ پیامک: {message}");
        }
        catch
        {
            return SmsSendResult.Fail("پاسخِ سرویس‌دهندهٔ پیامک خوانده نشد.");
        }
    }

    private static string Normalize(string baseUrl)
    {
        var value = string.IsNullOrWhiteSpace(baseUrl) ? "https://api.kavenegar.com/v1/" : baseUrl.Trim();
        return value.EndsWith('/') ? value : value + "/";
    }
}
