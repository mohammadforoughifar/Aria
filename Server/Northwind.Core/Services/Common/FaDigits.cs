namespace Northwind.Core.Services.Common;

/// <summary>ارقامِ لاتین را به فارسی برمی‌گرداند (برایِ متن‌هایی که سرور می‌سازد).</summary>
public static class FaDigits
{
    private const string Persian = "۰۱۲۳۴۵۶۷۸۹";

    public static string Of(int value) => Convert(value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>هر رقمِ لاتینِ داخلِ رشته را فارسی می‌کند؛ بقیهٔ نویسه‌ها دست نمی‌خورند.</summary>
    public static string Convert(string text) => string.Concat(
        text.Select(ch => ch is >= '0' and <= '9' ? Persian[ch - '0'] : ch));
}
