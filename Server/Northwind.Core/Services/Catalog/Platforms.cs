using Northwind.Data.Enums;

namespace Northwind.Core.Services.Catalog;

/// <summary>
/// کمک‌کننده‌هایِ سکویِ محصول (دورِ ۵۸). یک محصول می‌تواند چند سکو داشته باشد؛
/// همهٔ برچسب‌ها و تجزیهٔ متن‌ها فقط از این‌جا می‌آید تا در کلِ برنامه یکسان
/// باشد: ویندوز ← Windows، وب ← Web، اندروید ← Android، iOS ← Ios.
/// </summary>
public static class Platforms
{
    /// <summary>ترتیبِ نمایش (راست به چپ در UI خودش اعمال می‌شود).</summary>
    public static readonly PlatformKind[] Order =
    {
        PlatformKind.Windows, PlatformKind.Web, PlatformKind.Android, PlatformKind.Ios
    };

    public static string LabelOf(PlatformKind single) => single switch
    {
        PlatformKind.Windows => "ویندوز",
        PlatformKind.Web => "وب",
        PlatformKind.Android => "اندروید",
        PlatformKind.Ios => "iOS",
        _ => ""
    };

    /// <summary>برچسبِ خوانا برایِ هر ترکیبی؛ «نمونهٔ» خالی ‹—› خالی برمی‌گردد.</summary>
    public static string Label(PlatformKind flags)
    {
        var parts = Order.Where(p => flags.HasFlag(p)).Select(LabelOf).Where(s => s.Length > 0).ToList();
        return parts.Count == 0 ? "" : string.Join("، ", parts);
    }

    /// <summary>فهرستِ نام‌هایِ لاتین (قراردادِ API) به همان ترتیبِ نمایش.</summary>
    public static IReadOnlyList<string> Names(PlatformKind flags)
        => Order.Where(p => flags.HasFlag(p)).Select(p => p.ToString()).ToList();

    /// <summary>همهٔ سکوها — «همه» هم به همین معنا پذیرفته می‌شود.</summary>
    public static PlatformKind FromNames(IEnumerable<string>? names)
    {
        var flags = PlatformKind.None;

        foreach (var raw in names ?? Array.Empty<string>())
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;

            var name = raw.Trim();

            // نام‌هایِ لاتین (قراردادِ API) و برچسب‌هایِ فارسی (ورودیِ قدیمی/دستی).
            if (Enum.TryParse<PlatformKind>(name, ignoreCase: true, out var parsed)
                && parsed != PlatformKind.None)
            {
                flags |= parsed & PlatformKind.All;
                continue;
            }

            var lower = name.ToLowerInvariant();
            if (name.Contains("ویندوز") || lower.Contains("window")) flags |= PlatformKind.Windows;
            if (name.Contains("وب") || lower.Contains("web")) flags |= PlatformKind.Web;
            if (name.Contains("اندروید") || lower.Contains("android")) flags |= PlatformKind.Android;
            if (lower.Contains("ios") || name.Contains("آی‌او‌اس")) flags |= PlatformKind.Ios;
            if (lower.Contains("all") || name.Contains("همه")) flags |= PlatformKind.All;
        }

        return flags & PlatformKind.All;
    }

    /// <summary>تجزیهٔ متنِ آزاد (ستونِ قدیمیِ Platform یا ورودیِ کلاینت).</summary>
    public static PlatformKind Parse(string? text)
        => string.IsNullOrWhiteSpace(text) ? PlatformKind.None : FromNames(new[] { text });

    /// <summary>
    /// پرچم‌هایِ نهایی برایِ ذخیره: اگر هیچ سکویی انتخاب نشده باشد، ویندوز
    /// پیش‌فرض است (هم‌راستا با رفتارِ قبلیِ سایت) و «همه» هم پشتیبانی می‌شود.
    /// </summary>
    public static PlatformKind Normalize(PlatformKind flags)
    {
        var clean = flags & PlatformKind.All;
        return clean == PlatformKind.None ? PlatformKind.Windows : clean;
    }

    /// <summary>آیا این پرچم‌ها شاملِ سکویی هستند که نصبِ دسکتاپ می‌خواهد؟</summary>
    public static bool NeedsDesktopInstall(PlatformKind flags) => flags.HasFlag(PlatformKind.Windows);
}
