namespace Northwind.Core.Services.Common;

/// <summary>
/// قالب‌بندیِ مبلغِ تومانی برای متن‌هایی که سرور می‌سازد (مثلِ پاسخ‌هایِ چت‌بات):
/// «۳,۲۵۰,۰۰۰» با جداکنندهٔ هزارگان — بدونِ اعشارِ اضافی.
/// </summary>
public static class Toman
{
    public static string Format(decimal amount)
    {
        var rounded = Money.Round(amount);
        var text = rounded == Math.Truncate(rounded)
            ? ((long)rounded).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
            : rounded.ToString("#,0.##", System.Globalization.CultureInfo.InvariantCulture);
        return FaDigits.Convert(text);
    }
}
