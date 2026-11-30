// کمکی‌هایِ ویدیویِ معرفیِ محصول (آپارات).
//
// لینک‌هایی که مدیر می‌تواند وارد کند:
//   https://www.aparat.com/v/nlk1rob
//   https://www.aparat.com/v/0sPat/معرفی-نرم-افزار
//   https://www.aparat.com/embed/nlk1rob
//   https://www.aparat.com/video/video/embed/videohash/nlk1rob/vt/frame
//   aparat.com/v/nlk1rob                                                (بدون https://)
//   https://.../file.mp4                                                (ویدیویِ مستقیم)
//
// خروجی: شناسهٔ استخراج‌شده، لینکِ کانونیکال، آدرس embed و تصویر بندانگشتی.

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Northwind.Client.Helpers;

public static partial class Aparat
{
    [GeneratedRegex(@"^(?:https?://)?(?:www\.)?aparat\.com/(?:v/|embed/|video/video/embed/videohash/)(?<hash>[A-Za-z0-9_-]{3,32})(?:[/?#].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex HashPattern();

    [GeneratedRegex(@"^(?:https?://)?(?:www\.)?aparat\.com/shorts(?:/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex ShortsPattern();

    [GeneratedRegex(@"^https?://.+\.(mp4|webm|ogg)(\?.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex DirectVideoPattern();

    /// <summary>تلاش برای استخراج شناسهٔ ویدیو (hash) از لینک آپارات.</summary>
    public static bool TryExtractHash(string? url, [NotNullWhen(true)] out string? hash)
    {
        hash = null;
        if (string.IsNullOrWhiteSpace(url)) return false;

        var trimmed = url.Trim();
        if (ShortsPattern().IsMatch(trimmed)) return false;

        var m = HashPattern().Match(trimmed);
        if (!m.Success) return false;

        hash = m.Groups["hash"].Value;
        return !string.IsNullOrWhiteSpace(hash);
    }

    /// <summary>کدِ ویدیو (hash) در آپارات؛ اگر لینکِ آپارات معتبر نباشد null.</summary>
    public static string? HashOf(string? url)
        => TryExtractHash(url, out var hash) ? hash : null;

    /// <summary>آیا شناسهٔ آپارات شکلِ مجاز دارد؟</summary>
    public static bool IsValidHash(string? hash)
        => !string.IsNullOrWhiteSpace(hash) && Regex.IsMatch(hash.Trim(), @"^[A-Za-z0-9_-]{3,32}$");

    /// <summary>لینکِ آپارات معتبر است (هر شکلی).</summary>
    public static bool IsAparat(string? url) => HashOf(url) is not null;

    /// <summary>ویدیویِ مستقیم (mp4/webm/ogg) است.</summary>
    public static bool IsDirect(string? url)
        => !string.IsNullOrWhiteSpace(url) && DirectVideoPattern().IsMatch(url.Trim());

    /// <summary>
    /// نشانی واردشده را استاندارد می‌کند؛ برای لینک آپارات، شناسه را استخراج و
    /// لینک‌های embed/بدون-پروتکل را به شکل استاندارد <c>https://www.aparat.com/v/{hash}</c>
    /// یا <c>https://www.aparat.com/v/{hash}/عنوان</c> برمی‌گرداند.
    /// </summary>
    public static string? NormalizeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var trimmed = url.Trim();

        if (TryExtractHash(trimmed, out var hash))
        {
            if (Regex.IsMatch(trimmed, @"^(?:https?://)?(?:www\.)?aparat\.com/v/", RegexOptions.IgnoreCase))
            {
                return trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                    ? trimmed
                    : $"https://{trimmed.TrimStart('/')}";
            }

            return WatchUrlFromHash(hash);
        }

        return trimmed;
    }

    /// <summary>ساختِ نشانی رسمی embed آپارات مستقیم از روی شناسهٔ ویدیو.</summary>
    public static string? EmbedUrlFromHash(string? hash, bool autoplay = false, bool muted = false)
    {
        if (!IsValidHash(hash)) return null;
        var baseUrl = $"https://www.aparat.com/video/video/embed/videohash/{hash!.Trim()}/vt/frame";
        if (!autoplay && !muted) return baseUrl;
        var qs = new List<string>(2);
        if (autoplay) qs.Add("autoplay=true");
        if (muted) qs.Add("muted=true");
        return $"{baseUrl}?{string.Join("&", qs)}";
    }

    /// <summary>نشانیِ آماده برای <c>src</c> در <c>&lt;iframe&gt;</c>؛ برای mp4 و لینک نامعتبر null.</summary>
    public static string? EmbedUrl(string? url, bool autoplay = false, bool muted = false)
        => EmbedUrlFromHash(HashOf(url), autoplay, muted);

    /// <summary>نشانیِ تماشا در آپارات از روی شناسه.</summary>
    public static string? WatchUrlFromHash(string? hash)
        => IsValidHash(hash) ? $"https://www.aparat.com/v/{hash!.Trim()}" : null;

    /// <summary>تصویرِ بندانگشتیِ آپارات از روی شناسه.</summary>
    public static string? ThumbnailUrlFromHash(string? hash)
        => IsValidHash(hash)
            ? $"https://www.aparat.com/video/video/thumbnail/videohash/{hash!.Trim()}/w/720/h/405"
            : null;

    /// <summary>تصویرِ بندانگشتیِ آپارات؛ از روی لینکِ ثبت‌شده.</summary>
    public static string? ThumbnailUrl(string? url) => ThumbnailUrlFromHash(HashOf(url));

    /// <summary>آیا لینک به‌شکلی است که می‌توانیم نشانش دهیم؟</summary>
    public static bool IsPlayable(string? url) => IsAparat(url) || IsDirect(url);

    /// <summary>پیامِ خطای فارسی برایِ لینکِ نامعتبر؛ تهی = معتبر یا خالی.</summary>
    public static string? Problem(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null; // خالی = اختیاری

        var u = url.Trim();
        if (IsAparat(u) || IsDirect(u)) return null;

        if (ShortsPattern().IsMatch(u))
            return "ویدیوهای کوتاه (Shorts) آپارات قابلیت پخش در صفحهٔ محصول ندارند؛ لطفاً لینک عادی ویدیو (aparat.com/v/شناسه) را وارد کنید.";

        if (u.Contains("aparat.com", StringComparison.OrdinalIgnoreCase))
            return "این لینکِ آپارات معتبر نیست. نشانیِ صفحهٔ ویدیو باید شکلِ «https://www.aparat.com/v/کدِویدیو» داشته باشد.";

        return "فقط لینکِ آپارات (aparat.com/v/…) یا فایلِ ویدیویِ مستقیم (mp4) پذیرفته می‌شود.";
    }
}
