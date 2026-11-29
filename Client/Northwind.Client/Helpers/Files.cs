// کمکِ کوچک برایِ بارگذاریِ فایل.
//
// چرا لازم است؟ بعضی مرورگرها (و فایل‌هایی که از کلیپ‌بورد/گالری می‌آیند)
// نامی بدونِ پسوند می‌فرستند یا نامِ فارسی در مسیرِ multipart به هم می‌ریزد؛
// در این حالت سرور نمی‌تواند نوعِ فایل را از نام تشخیص بدهد. این‌جا قبل از
// ارسال، پسوند از contentType حدس زده و به نام اضافه می‌شود.

namespace Northwind.Client.Helpers;

public static class Files
{
    /// <summary>نامِ فایلی که همیشه پسوندِ درست دارد.</summary>
    public static string WithExtension(string? name, string? contentType)
    {
        var safe = string.IsNullOrWhiteSpace(name) ? "upload" : name.Trim();

        // نامِ خالی یا بدونِ نقطه → از نوعِ MIME پسوند می‌سازیم.
        if (Path.GetExtension(safe).Length > 1) return safe;

        var ext = ExtensionFor(contentType);
        return ext is null ? safe : safe + ext;
    }

    private static string? ExtensionFor(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType)) return null;

        return contentType.Split(';')[0].Trim().ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/jpeg" or "image/jpg" or "image/pjpeg" => ".jpg",
            "image/webp" => ".webp",
            "image/avif" => ".avif",
            "image/gif" => ".gif",
            "image/svg+xml" => ".svg",
            "image/x-icon" or "image/vnd.microsoft.icon" => ".ico",
            _ => null
        };
    }
}
