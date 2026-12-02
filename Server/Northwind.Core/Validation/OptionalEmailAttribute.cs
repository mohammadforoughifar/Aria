using System.ComponentModel.DataAnnotations;

namespace Northwind.Core.Validation;

/// <summary>
/// «ایمیل، اگر نوشته شد باید معتبر باشد» — نه «ایمیل اجباری است».
///
/// چرا لازم شد؟ <see cref="EmailAddressAttribute"/> رشتهٔ تهی را نامعتبر
/// می‌داند (فقط <c>null</c> را رد می‌کند) و همین باعث می‌شد مدیر اگر کادرِ
/// «ایمیل فروش» را خالی می‌گذاشت، پاسخِ ۴۰۰ِ «برخی از فیلدها معتبر نیستند»
/// بگیرد؛ در حالی که خالی‌گذاشتنِ یک فیلدِ اختیاری خطا نیست. این ویژگی
/// رشتهٔ تهی/فاصله را «تنظیم‌نشده» می‌شمارد و بقیه را به همان بررسیِ استانداردِ
/// ایمیل می‌سپارد.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class OptionalEmailAttribute : ValidationAttribute
{
    private static readonly EmailAddressAttribute Inner = new();

    public OptionalEmailAttribute() : base("ایمیل معتبر نیست.")
    {
    }

    public override bool IsValid(object? value)
    {
        if (value is null) return true;
        if (value is string s && string.IsNullOrWhiteSpace(s)) return true;
        return Inner.IsValid(value);
    }
}
