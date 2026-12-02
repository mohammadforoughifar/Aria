using System.Text.Json;
using Northwind.Core.Models.Content;

namespace Northwind.Core.Services.Content;

/// <summary>
/// سریال‌سازی، پاک‌سازی و مقادیرِ پیش‌فرضِ محتوایِ صفحهٔ «دربارهٔ ما».
///
/// محتوا در ستونِ JSONِ همان رکوردِ تکیِ SiteSettings می‌نشیند؛ بنابراین
/// «تنظیماتِ سایت» مالکِ آن است، اما شکلِ API همچنان strongly-typed می‌مانَد.
/// مقادیرِ خالیِ عمدی (مثلاً فهرستِ خالیِ آمار) حفظ می‌شوند و فقط نبودِ کاملِ
/// محتوا به پیش‌فرض برمی‌گردد.
/// </summary>
public static class AboutContentCodec
{
    public const int MaxStats = 8;
    public const int MaxPrinciples = 12;
    public const int MaxMilestones = 30;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> Tones = new(StringComparer.OrdinalIgnoreCase)
    {
        "brand", "ok", "warn", "bad", "violet", "teal"
    };

    private static readonly HashSet<string> Icons = new(StringComparer.OrdinalIgnoreCase)
    {
        "award", "book", "building", "chart", "check", "clock", "code", "database",
        "globe", "headphones", "layers", "package", "rocket", "server", "shield",
        "sparkles", "target", "trending-up", "users", "zap"
    };

    /// <summary>محتوایِ فعلیِ صفحه؛ برایِ نصبِ تازه و رکوردهایِ قدیمی.</summary>
    public static AboutPageViewModel Defaults() => new(
        HeroEyebrow: "از ۱۳۸۸ مستقر در روتردام و تهران",
        HeroEyebrowAccent: "از ۱۳۸۸",
        HeroTitle: "ما نرم‌افزارِ کسب‌وکار را ساده‌تر نوشتیم",
        HeroTitleAccent: "ساده‌تر",
        HeroSubtitle:
            "فروغ آریا پارسیان یک تیمِ مهندسی است که یک کار انجام می‌دهد: نرم‌افزاری که شرکت‌های متوسط " +
            "بتوانند واقعاً راه‌اندازی کنند، بفهمند و سال‌ها روی آن حساب کنند.",
        StoryEyebrow: "داستان ما",
        StoryTitle: "از یک پروژهٔ جانبی تا یک مجموعهٔ کامل",
        StoryBody:
            "فروغ آریا پارسیان از دلِ یک پروژهٔ مهاجرتِ داده شروع شد: تیمی از حسابداران و مهندسان که خسته از " +
            "مغایرت‌گیریِ دستی بین پنج سیستمِ جدا، تصمیم گرفتند یک هستهٔ تراکنشیِ واحد بنویسند. " +
            "آن هسته امروز قلبِ مجموعهٔ ماست.\n\n" +
            "ما عمداً رشد نکردیم به هر قیمتی. ده ماژول داریم، نه صد تا؛ و هر ماژول را تا زمانی که " +
            "در حسابرسیِ واقعیِ مشتریان تأیید نشده، منتشر نمی‌کنیم.",
        Stats: new[]
        {
            new AboutStatViewModel("۴۸۰", "سازمانِ مشتری", "building", "در ۱۴ کشور", "brand"),
            new AboutStatViewModel("۱۰", "ماژولِ یکپارچه", "package", "روی یک هستهٔ داده", "brand"),
            new AboutStatViewModel("۹۸٪", "نرخ تمدید", "trending-up", "در سه سال گذشته", "ok"),
            new AboutStatViewModel("۴ ساعت", "زمان پاسخِ پشتیبانی", "headphones", "در روزهای کاری", "violet"),
        },
        PrinciplesEyebrow: "اصولِ کاری",
        PrinciplesTitle: "چهار قولی که به مشتریان‌مان می‌دهیم",
        Principles: new[]
        {
            new AboutPrincipleViewModel("server", "دادهٔ شما، نزدِ شما",
                "نصب روی زیرساخت خودتان، بدون ارسالِ داده به سرویسِ ثالث و بدون قفل‌شدگی."),
            new AboutPrincipleViewModel("zap", "زمانِ رسیدن به ارزش، نه زمانِ استقرار",
                "جادوگرِ نصب و ابزار مهاجرت، پیاده‌سازی را به روز به‌جای ماه می‌رسانند."),
            new AboutPrincipleViewModel("code", "هر چیزی یک API دارد",
                "هر قابلیتی که در رابط کار می‌کند، از طریق API و با مستنداتِ OpenAPI هم در دسترس است."),
            new AboutPrincipleViewModel("headphones", "پشتیبانی، خودِ مهندسان",
                "تیکت شما را کسی پاسخ می‌دهد که آن ماژول را نوشته است."),
        },
        TimelineEyebrow: "مسیر",
        TimelineTitle: "ده سال، گام‌به‌گام",
        Milestones: new[]
        {
            new AboutMilestoneViewModel("۱۳۸۸", "آغاز با یک هستهٔ تراکنشی",
                "نسخهٔ اولیه برای یک تولیدکنندهٔ قطعه با دو کاربر نوشته شد."),
            new AboutMilestoneViewModel("۱۳۹۱", "ماژولِ مالی",
                "دفتر کل و تطبیقِ بانکی به مجموعه اضافه شد و نخستین مشتریِ خارجی نصب کرد."),
            new AboutMilestoneViewModel("۱۳۹۵", "لایسنسِ دائمی",
                "مدلِ فروش به لایسنسِ دائمی تغییر کرد تا هزینهٔ مالکیت پیش‌بینی‌پذیر شود."),
            new AboutMilestoneViewModel("۱۳۹۹", "برنامه‌های دسکتاپ",
                "CRM و صندوقِ فروشگاهی برای تیم‌هایی که بیرون از دفتر کار می‌کنند منتشر شد."),
            new AboutMilestoneViewModel("۱۴۰۲", "لایهٔ تحلیلی",
                "کانکتورِ هوش تجاری با لایهٔ معناییِ آماده برای Power BI و Tableau."),
            new AboutMilestoneViewModel("۱۴۰۴", "نسخهٔ ۲۰۲۵٫۲",
                "موتورِ قواعدِ مغایرت‌گیری، API نسخهٔ ۲ و سازندهٔ داشبوردِ بازطراحی‌شده."),
        },
        CtaTitle: "بیایید دربارهٔ نیازِ شما حرف بزنیم",
        CtaSubtitle: "بدون اسلایدِ فروش — فقط یک گفت‌گوی فنیِ مفید.");

    /// <summary>خواندنِ JSON؛ دادهٔ خراب یا غایب نباید صفحهٔ عمومی را بشکند.</summary>
    public static AboutPageViewModel Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Defaults();

        try
        {
            return Normalize(JsonSerializer.Deserialize<AboutPageInput>(json, JsonOptions));
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return Defaults();
        }
    }

    public static string Write(AboutPageViewModel content)
        => JsonSerializer.Serialize(content, JsonOptions);

    /// <summary>
    /// برشِ طول، حذفِ ردیف‌هایِ کاملاً خالی و محدودکردنِ تعداد. هم اعتبارسنجیِ
    /// دادهٔ ورودی است و هم تضمین می‌کند JSONِ ذخیره‌شده شکلِ قابلِ اتکا دارد.
    /// </summary>
    public static AboutPageViewModel Normalize(AboutPageInput? input)
    {
        if (input is null) return Defaults();

        var stats = (input.Stats ?? new List<AboutStatInput>())
            .Where(x => x is not null)
            .Select(x => new AboutStatViewModel(
                Text(x.Value, 80), Text(x.Label, 120), Icon(x.Icon, "chart"),
                Text(x.Hint, 160), Tone(x.Tone)))
            .Where(x => !string.IsNullOrWhiteSpace(x.Value)
                     || !string.IsNullOrWhiteSpace(x.Label)
                     || !string.IsNullOrWhiteSpace(x.Hint))
            .Take(MaxStats)
            .ToList();

        var principles = (input.Principles ?? new List<AboutPrincipleInput>())
            .Where(x => x is not null)
            .Select(x => new AboutPrincipleViewModel(
                Icon(x.Icon, "check"), Text(x.Title, 160), Text(x.Text, 1000)))
            .Where(x => !string.IsNullOrWhiteSpace(x.Title) || !string.IsNullOrWhiteSpace(x.Text))
            .Take(MaxPrinciples)
            .ToList();

        var milestones = (input.Milestones ?? new List<AboutMilestoneInput>())
            .Where(x => x is not null)
            .Select(x => new AboutMilestoneViewModel(
                Text(x.Year, 40), Text(x.Title, 200), Text(x.Text, 1000)))
            .Where(x => !string.IsNullOrWhiteSpace(x.Year)
                     || !string.IsNullOrWhiteSpace(x.Title)
                     || !string.IsNullOrWhiteSpace(x.Text))
            .Take(MaxMilestones)
            .ToList();

        return new AboutPageViewModel(
            Text(input.HeroEyebrow, 160),
            Text(input.HeroEyebrowAccent, 80),
            Text(input.HeroTitle, 240),
            Text(input.HeroTitleAccent, 120),
            Text(input.HeroSubtitle, 1000),
            Text(input.StoryEyebrow, 120),
            Text(input.StoryTitle, 240),
            Text(input.StoryBody, 6000),
            stats,
            Text(input.PrinciplesEyebrow, 120),
            Text(input.PrinciplesTitle, 240),
            principles,
            Text(input.TimelineEyebrow, 120),
            Text(input.TimelineTitle, 240),
            milestones,
            Text(input.CtaTitle, 240),
            Text(input.CtaSubtitle, 600));
    }

    private static string Text(string? value, int maxLength)
    {
        var text = (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    private static string Tone(string? value)
    {
        var tone = (value ?? "").Trim().ToLowerInvariant();
        return Tones.Contains(tone) ? tone : "brand";
    }

    private static string Icon(string? value, string fallback)
    {
        var icon = (value ?? "").Trim().ToLowerInvariant();
        return Icons.Contains(icon) ? icon : fallback;
    }
}