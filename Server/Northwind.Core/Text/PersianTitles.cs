namespace Northwind.Core.Text;

/// <summary>
/// نامِ کمپین همان چیزی است که رویِ کارتِ محصول، سبد، فاکتور و نوارِ مناسبتی به
/// مشتری نشان داده می‌شود؛ پس باید فارسی باشد. مدیر آزاد است هر چه می‌خواهد
/// بنویسد (حتی «Yalda»)، اما ویترین همیشه معادلِ فارسی را می‌بیند.
///
/// قاعده:
/// <list type="number">
///   <item>اگر نام حتی یک حرفِ فارسی داشته باشد، دست‌نخورده می‌ماند.</item>
///   <item>اگر لاتین باشد، مناسبت‌هایِ شناخته‌شده به فارسی برگردانده می‌شوند
///         («Shab-e Yalda» ← «یلدا»).</item>
///   <item>در غیرِ این صورت <c>null</c> برمی‌گردد تا فراخوان همان متنِ پیش‌فرضِ
///         فارسی («تخفیفِ مناسبتی») را بگذارد — بهتر از نمایشِ متنِ انگلیسی.</item>
/// </list>
///
/// دادهٔ ذخیره‌شده تغییر نمی‌کند؛ فقط لایهٔ نمایش فارسی می‌شود.
/// </summary>
public static class PersianTitles
{
    /* از بلندترین به کوتاه‌ترین بررسی می‌شود تا «black friday» پیش از «friday» دیده شود. */
    private static readonly (string Latin, string Persian)[] KnownOccasions =
    {
        ("blackfriday", "بلک‌فرایدی"),
        ("black friday", "بلک‌فرایدی"),
        ("شب یلدا", "یلدا"),
        ("shabe yalda", "یلدا"),
        ("shab-e yalda", "یلدا"),
        ("yalda", "یلدا"),
        ("norouz", "نوروز"),
        ("nowruz", "نوروز"),
        ("norooz", "نوروز"),
        ("new year", "سالِ نو"),
        ("christmas", "کریسمس"),
        ("xmas", "کریسمس"),
        ("ramadan", "رمضان"),
        ("muharram", "محرم"),
        ("eid", "عید"),
        ("spring sale", "جشنوارهٔ بهاره"),
        ("summer sale", "جشنوارهٔ تابستانه"),
        ("autumn sale", "جشنوارهٔ پاییزه"),
        ("winter sale", "جشنوارهٔ زمستانه"),
        ("birthday", "تولدِ فروشگاه"),
        ("anniversary", "سالگرد"),
        ("clearance", "تخفیفِ پایانِ فصل"),
        ("launch", "رونمایی"),
    };

    /// <summary>آیا متن دست‌کم یک حرفِ الفبایِ فارسی/عربی دارد؟</summary>
    public static bool HasPersian(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;

        foreach (var ch in text)
        {
            // حروفِ فارسی/عربی (بدونِ ارقام و نشانه‌ها: ۰-۹ و ٪ و …)
            if (ch >= '\u0621' && ch <= '\u06FF' && !char.IsDigit(ch)) return true;
        }

        return false;
    }

    /// <summary>معادلِ فارسیِ نام برایِ نمایش؛ <c>null</c> یعنی «نامِ قابلِ نمایش ندارد».</summary>
    public static string? Display(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;

        var trimmed = title.Trim();
        if (HasPersian(trimmed)) return trimmed;

        var lower = trimmed.ToLowerInvariant();
        foreach (var (latin, persian) in KnownOccasions)
        {
            if (lower.Contains(latin, StringComparison.Ordinal)) return persian;
        }

        return null;
    }

    /// <summary>
    /// همان کارِ <see cref="Display"/> ولی با متنِ جانشین: هرگاه نام فارسی نبود،
    /// متنِ پیش‌فرضِ فارسی برگردانده می‌شود (برایِ جاهایی که نمی‌توانند null بدهند).
    /// </summary>
    public static string DisplayOr(string? title, string fallback)
        => Display(title) ?? fallback;
}
