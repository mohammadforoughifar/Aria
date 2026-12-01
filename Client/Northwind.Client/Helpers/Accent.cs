namespace Northwind.Client.Helpers;

/// <summary>
/// رنگِ شاخصِ هر محصول (<c>AccentColor</c>) که مدیر در پنل انتخاب می‌کند.
///
/// صفحهٔ جزئیاتِ محصول با همین رنگ رنگ‌آمیزی می‌شود، پس دو چیز لازم است:
/// <list type="number">
///   <item>ورودیِ تمیز: هر چه مدیر وارد کرده (خالی، «#abc»، «ff8800»، «red»…)
///         به یک رنگِ شش‌رقمیِ معتبر تبدیل شود تا CSS نشکند.</item>
///   <item>رنگِ متنِ خوانا رویِ آن: رویِ زرد/نارنجیِ روشن، متنِ سفید خوانا نیست؛
///         پس با فرمولِ روشناییِ WCAG تصمیم می‌گیریم سفید باشد یا سرمه‌ایِ تیره.</item>
/// </list>
/// </summary>
public static class Accent
{
    /// <summary>رنگِ پیش‌فرضِ سایت وقتی محصول رنگِ شاخص ندارد.</summary>
    public const string Fallback = "#2563EB";

    /// <summary>
    /// رنگِ متنِ تیرهٔ رویِ رنگِ شاخص (سرمه‌ایِ نزدیک به سیاه). کمی تیره‌تر از
    /// <c>--navy-900</c> است تا رویِ رنگ‌هایِ میانه (مثلِ بنفش و سبز) هم به
    /// کنتراستِ AA برسد؛ چشم تفاوتش را با سرمه‌ایِ سایت نمی‌بیند.
    /// </summary>
    public const string InkDark = "#0A1128";

    /// <summary>رنگِ متنِ روشن.</summary>
    public const string InkLight = "#FFFFFF";

    /// <summary>
    /// هر ورودی‌ای را به «#RRGGBB» تبدیل می‌کند؛ نامعتبر ← <see cref="Fallback"/>.
    /// فرمت‌هایِ پذیرفته‌شده: <c>#RGB</c>، <c>#RRGGBB</c>، <c>RGB</c>، <c>RRGGBB</c>،
    /// با یا بدونِ <c>#</c>، و حروفِ کوچک/بزرگ.
    /// </summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Fallback;

        var hex = value.Trim().TrimStart('#');

        return hex.Length switch
        {
            // #abc ← #aabbcc
            3 when IsHex(hex) => $"#{hex[0]}{hex[0]}{hex[1]}{hex[1]}{hex[2]}{hex[2]}".ToUpperInvariant(),
            6 when IsHex(hex) => ("#" + hex).ToUpperInvariant(),
            _ => Fallback,
        };
    }

    /// <summary>روشناییِ نسبی بر پایهٔ فرمولِ WCAG 2.1 (۰ = سیاه، ۱ = سفید).</summary>
    public static double Luminance(string? value)
    {
        var hex = Normalize(value).TrimStart('#');

        var r = Channel(hex[..2]);
        var g = Channel(hex.Substring(2, 2));
        var b = Channel(hex.Substring(4, 2));

        return 0.2126 * r + 0.7152 * g + 0.0722 * b;

        static double Channel(string pair)
        {
            var v = Convert.ToInt32(pair, 16) / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
    }

    /// <summary>
    /// رنگِ خوانا برایِ متن/آیکونِ رویِ این رنگ (سفید یا سرمه‌ای). بر پایهٔ
    /// نسبتِ کنتراستِ WCAG انتخاب می‌شود، نه سلیقه.
    /// </summary>
    public static string Ink(string? value)
    {
        var lum = Luminance(value);

        var withWhite = Contrast(lum, 1.0);
        var withDark = Contrast(lum, Luminance(InkDark));

        var better = withWhite >= withDark ? InkLight : InkDark;
        var ratio = Math.Max(withWhite, withDark);

        // اگر هیچ‌کدام به AA (۴٫۵) نرسید، سیاه/سفیدِ خالص را امتحان می‌کنیم
        // تا متن هرگز کم‌کنتراست نماند.
        if (ratio < 4.5)
        {
            var withBlack = Contrast(lum, 0.0);
            return withBlack > ratio ? "#000000" : better;
        }

        return better;

        static double Contrast(double a, double b)
        {
            var hi = Math.Max(a, b);
            var lo = Math.Min(a, b);
            return (hi + 0.05) / (lo + 0.05);
        }
    }

    /// <summary>
    /// چند متغیرِ CSS صفحه را یک‌جا می‌سازد: رنگ، رنگِ متنِ رویِ آن، و
    /// نسخهٔ روشن‌تر برایِ متن رویِ کارت‌هایِ تیره.
    /// </summary>
    public static string CssVariables(string? accent, string? ink = null)
    {
        var hex = Normalize(accent);
        var textOn = string.IsNullOrWhiteSpace(ink) ? Ink(hex) : ink.Trim();

        return $"--ac:{hex};--ac-ink:{textOn}";
    }

    private static bool IsHex(string value)
        => value.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'));
}
