namespace Northwind.Core.Services.Common;

/// <summary>
/// گرد کردنِ مبالغ در یک جا.
///
/// مبالغ از نوعِ <c>decimal</c> هستند تا سقفِ int (۲٫۱ میلیارد) مانع نشود.
/// برایِ تومان دو رقمِ اعشار نگه داشته می‌شود تا محاسبهٔ درصدی و مالیات دقیق بماند
/// و در پایان به روشِ «نیم به بالا» گرد می‌شود.
/// </summary>
public static class Money
{
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// پایین‌آوردن به مضربِ <paramref name="step"/> — برایِ قیمت‌هایِ روان.
    /// در تخفیف‌ها استفاده می‌شود و همیشه <b>به سودِ مشتری</b> است
    /// (مثلاً ۱٬۴۹۹٬۲۵۰ ← ۱٬۴۹۹٬۰۰۰).
    /// </summary>
    public static decimal FloorTo(decimal amount, decimal step)
        => step <= 0m ? amount : Math.Floor(amount / step) * step;
}
