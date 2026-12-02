using Northwind.Data.Entities.Catalog;
using Northwind.Data.Entities.Content;

namespace Northwind.Core.Services.Commerce;

/// <summary>
/// قاعدهٔ قیمتِ نسخهٔ ابری و هزینهٔ نصبِ نسخهٔ لوکال — در یک جا، تا سبد،
/// تسویه و فاکتور هر سه از یک محاسبه استفاده کنند و عددهایشان یکی باشد.
///
/// قرارداد (دورِ ۵۶):
/// <list type="bullet">
///   <item><c>CloudMonths = 0</c> یعنی نصبِ لوکال؛ <c>1</c> ماهانه؛ <c>12</c> سالانه.</item>
///   <item>قیمتِ ابری از خودِ محصول می‌آید (<c>CloudMonthlyPriceToman</c> / <c>CloudAnnualPriceToman</c>).</item>
///   <item>هزینهٔ نصب یک‌بار بر هر فاکتور می‌نشیند و تنها وقتی که مدیر روشنش کرده
///         باشد و دست‌کم یک ردیفِ لوکال در سفارش باشد.</item>
/// </list>
/// </summary>
public static class CloudPricing
{
    public const int Monthly = 1;
    public const int Annual = 12;

    public static bool IsLocal(int months) => months == 0;

    /// <summary>فقط سه حالتِ مجاز؛ هر عددِ دیگری در ورودیِ کلاینت رد می‌شود.</summary>
    public static bool IsValid(int months) => months is 0 or Monthly or Annual;

    /// <summary>قیمتِ یک دورهٔ ابری (نه ضرب‌در‌تعداد). صفر یعنی قیمت‌گذاری نشده.</summary>
    public static decimal UnitPrice(Product product, int months) => months switch
    {
        Monthly => product.CloudMonthlyPriceToman,
        Annual => product.CloudAnnualPriceToman,
        _ => 0m
    };

    /// <summary>متنِ آمادهٔ نمایش برایِ ردیفِ سبد/فاکتور؛ <c>null</c> یعنی لوکال.</summary>
    public static string? Label(int months) => months switch
    {
        Monthly => "اشتراکِ ابری — ماهانه",
        Annual => "اشتراکِ ابری — سالانه",
        _ => null
    };

    /// <summary>
    /// هزینهٔ نصب برایِ یک سفارش: یک‌بار، و فقط اگر روشن باشد و ردیفِ لوکال باشد.
    /// </summary>
    public static decimal InstallationFee(SiteSettings? settings, bool hasLocalLine)
    {
        if (settings is null || !settings.InstallationFeeEnabled || !hasLocalLine) return 0m;
        return settings.InstallationFeeToman < 0 ? 0m : settings.InstallationFeeToman;
    }
}
