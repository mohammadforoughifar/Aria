namespace Northwind.Client.Helpers;

/// <summary>
/// منبعِ واحدِ شناختِ آیکون‌های دسته‌بندی‌ها:
/// ۱) هفت آیکونِ موشنیِ صفحهٔ اصلی (GSAP / ModuleIcon)
/// ۲) نشانیِ تصویر یا آیکونِ بارگذاری‌شده (/files/..., svg, png, ...)
/// ۳) آیکون‌هایِ خطیِ کلاسیک (Icon.razor)
/// </summary>
public static class CategoryIcons
{
    public sealed record Option(string Key, string Label, string Hint);

    /// <summary>هفت آیکونِ موشنی اختصاصیِ صفحهٔ اصلی.</summary>
    public static readonly IReadOnlyList<Option> MotionIcons = new Option[]
    {
        new("automation", "اتوماسیون اداری", "نامه، مهر طلایی و گردش مکاتبات"),
        new("workorder", "دستور کار", "چک‌لیستِ عملیاتی و تاییدِ مراحل"),
        new("pos", "سامانه فروشگاهی", "سبدِ خرید و تاییدِ صندوق"),
        new("erp-hr", "منابع انسانی / ERP", "چارتِ سازمانی و پیوندِ واحدها"),
        new("tax", "مالی و مودیان", "سپرِ تایید، تطبیق و اسناد"),
        new("archive", "آرشیو اسناد", "پوشهٔ هوشمند و بایگانیِ اسناد"),
        new("messenger", "پیام‌رسان", "گفتگو و اعلان‌هایِ درون‌سیستمی")
    };

    /// <summary>آیکون‌های خطیِ کلاسیکِ موجود در Icon.razor.</summary>
    public static readonly IReadOnlyList<Option> ClassicIcons = new Option[]
    {
        new("wallet", "کیف پول / مالی", "خطی کلاسیک"),
        new("chart", "نمودار فروش", "خطی کلاسیک"),
        new("users", "کاربران و تیم", "خطی کلاسیک"),
        new("package", "بسته / ماژول", "خطی کلاسیک"),
        new("layers", "لایه‌ها و هسته", "خطی کلاسیک"),
        new("calculator", "حسابداری", "خطی کلاسیک"),
        new("boxes", "انبار و کالا", "خطی کلاسیک"),
        new("monitor", "دسکتاپ و کلاینت", "خطی کلاسیک"),
        new("puzzle", "افزونه و اتصال", "خطی کلاسیک"),
        new("settings", "تنظیمات و ابزار", "خطی کلاسیک"),
        new("shield", "امنیت و زیرساخت", "خطی کلاسیک"),
        new("server", "سرور و میزبانی", "خطی کلاسیک"),
        new("database", "پایگاه داده", "خطی کلاسیک"),
        new("cpu", "پردازش و هسته", "خطی کلاسیک"),
        new("globe", "شبکه و وب", "خطی کلاسیک"),
        new("lock", "دسترسی و مجوز", "خطی کلاسیک")
    };

    private static readonly HashSet<string> MotionKeySet =
        MotionIcons.Select(m => m.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] ImageExtensions =
        { ".png", ".jpg", ".jpeg", ".webp", ".avif", ".gif", ".svg", ".ico" };

    public static bool IsImage(string? icon)
    {
        if (string.IsNullOrWhiteSpace(icon)) return false;
        var s = icon.Trim();
        if (s.StartsWith('/') ||
            s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            s.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var pathOnly = s.Split('?', '#')[0];
        return ImageExtensions.Any(ext => pathOnly.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsMotion(string? icon)
        => !string.IsNullOrWhiteSpace(icon) && MotionKeySet.Contains(icon.Trim());

    public static string DefaultForSlug(string? slug) => (slug ?? "").Trim().ToLowerInvariant() switch
    {
        "finance" or "finance-accounting" => "tax",
        "sales" => "pos",
        "hr" or "erp-suite" => "erp-hr",
        "warehouse" or "operations-inventory" => "archive",
        "manufacturing" or "addons-integrations" => "workorder",
        "tools" or "desktop-productivity" => "automation",
        "mobile" => "messenger",
        "infra" => "shield",
        _ => "automation"
    };

    public static string Resolve(string? icon, string? fallbackSlug = null)
    {
        if (string.IsNullOrWhiteSpace(icon))
            return DefaultForSlug(fallbackSlug);

        var trimmed = icon.Trim();
        if (string.Equals(trimmed, "folder", StringComparison.OrdinalIgnoreCase))
            return DefaultForSlug(fallbackSlug);

        return trimmed;
    }

    public static string KindLabel(string? icon)
    {
        if (IsImage(icon)) return "تصویر بارگذاری‌شده";
        if (IsMotion(icon)) return "آیکون موشنی (انیمیشن GSAP)";
        return "آیکون خطی کلاسیک";
    }

    public static string DisplayTitle(string? icon)
    {
        if (string.IsNullOrWhiteSpace(icon)) return "پیش‌فرض (اتوماسیون)";
        var s = icon.Trim();
        if (IsImage(s)) return "آیکون اختصاصی (تصویر)";

        var motion = MotionIcons.FirstOrDefault(m => m.Key.Equals(s, StringComparison.OrdinalIgnoreCase));
        if (motion is not null) return motion.Label;

        var classic = ClassicIcons.FirstOrDefault(c => c.Key.Equals(s, StringComparison.OrdinalIgnoreCase));
        if (classic is not null) return classic.Label;

        return s;
    }
}
