using System.ComponentModel.DataAnnotations;
using Northwind.Data.Enums;

namespace Northwind.Core.Models.Account;

/* ============================== کاربر ============================== */

public sealed record UserViewModel(
    Guid Id, string Email, string FullName, Role Role,
    string? Company, string? Phone, string? Country,
    DateTime CreatedAt, DateTime? LastLoginAt,
    /// <summary>نشانیِ تصویرِ پروفایل؛ خالی = نمایشِ حروفِ اولِ نام.</summary>
    string? AvatarUrl = null, bool PhoneVerified = false);

/// <summary>سطرِ جدولِ مشتریان در پنلِ مدیر، با آمارِ خرید.</summary>
public sealed record CustomerViewModel(
    Guid Id, string Email, string FullName, Role Role, string? Company, string? Phone,
    string? Country, DateTime CreatedAt, DateTime? LastLoginAt,
    int OrderCount, decimal TotalSpentToman, int LicenseCount,
    /// <summary>تصویرِ پروفایل؛ تهی = تصویرِ پیش‌فرضِ سایت.</summary>
    string? AvatarUrl = null);

/// <summary>گذاشتن/برداشتنِ تصویرِ پروفایلِ یک مشتری توسطِ مدیر.</summary>
public sealed class CustomerAvatarInput
{
    /// <summary>نشانیِ فایل (مثلِ <c>/files/….png</c>)؛ تهی = برگشت به تصویرِ پیش‌فرض.</summary>
    [MaxLength(400)]
    public string? AvatarUrl { get; set; }

    /// <summary>نشانیِ قبلی — سرور فایلِ بی‌مصرفش را پاک می‌کند.</summary>
    [MaxLength(400)]
    public string? PreviousUrl { get; set; }
}

/* ============================== احراز هویت ============================== */

public sealed class LoginInput
{
    /// <summary>
    /// شناسهٔ ورود: ایمیل **یا** شمارهٔ موبایل. نامِ فیلد به احترامِ کلاینت‌هایِ
    /// قدیمی همان `email` مانده است؛ اعتبارسنجی و تفسیرش در سرویس انجام می‌شود
    /// (نه با [EmailAddress]، چون آن شماره را رد می‌کند) — دورِ ۷۱.
    /// </summary>
    [MaxLength(256)]
    public string? Email { get; set; }

    /// <summary>نامِ روشنِ همان شناسه؛ اگر پر باشد بر <see cref="Email"/> مقدم است.</summary>
    [MaxLength(256)]
    public string? Identifier { get; set; }

    /// <summary>شناسه‌ای که واقعاً استفاده می‌شود (Identifier اگر بیاید، وگرنه Email).</summary>
    public string RawIdentifier => string.IsNullOrWhiteSpace(Identifier) ? Email ?? "" : Identifier!;

    // در «ورود» حداقلِ طول بررسی نمی‌شود: پیامِ خطا نباید سیاستِ رمز را لو بدهد.
    // هر رمزی که درست نباشد پاسخِ یکسانِ «ایمیل یا رمز درست نیست» می‌گیرد.
    [Required(ErrorMessage = "رمز عبور لازم است.")]
    [MaxLength(128)]
    public string Password { get; set; } = "";
}

public sealed class RegisterInput
{
    [Required(ErrorMessage = "نام و نامِ خانوادگی لازم است.")]
    [MaxLength(200)]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "ایمیل لازم است.")]
    [EmailAddress(ErrorMessage = "ایمیل معتبر نیست.")]
    [MaxLength(256)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "رمز عبور لازم است.")]
    [MinLength(6, ErrorMessage = "رمز عبور حداقل ۶ نویسه است.")]
    [MaxLength(128)]
    public string Password { get; set; } = "";

    [MaxLength(32)] public string? Phone { get; set; }
    [MaxLength(200)] public string? Company { get; set; }
    [MaxLength(80)] public string? Country { get; set; }

    public AccountType AccountType { get; set; } = AccountType.Individual;
    [MaxLength(32)] public string? EconomicCode { get; set; }
    [MaxLength(32)] public string? NationalId { get; set; }
}

/// <summary>
/// پاسخِ ورود. در مرحلهٔ سرویس‌ها با JWT پر می‌شود؛ فعلاً شکلِ قرارداد را تثبیت می‌کند.
/// </summary>
public sealed record AuthResultViewModel(
    UserViewModel User, string Token, DateTime ExpiresAt);

/// <summary>وضعیتِ ساختِ اولین ادمین روی پایگاه‌دادهٔ بدون مدیر (فاز ۶).</summary>
public sealed record SetupStatusViewModel(bool NeedsSetup, bool SetupTokenRequired);

/// <summary>درخواستِ ساختِ اولین حساب مدیر از صفحهٔ راه‌اندازی (فقط وقتی هیچ ادمینی نیست).</summary>
public sealed class FirstAdminSetupInput
{
    [MaxLength(200)] public string? FullName { get; set; }
    [MaxLength(256)] public string? Email { get; set; }
    [MaxLength(128)] public string? Password { get; set; }

    /// <summary>فقط وقتی در محیط Auth__SetupToken ست شده باشد لازم است.</summary>
    [MaxLength(256)] public string? SetupToken { get; set; }
}

public sealed class MobileCodeRequestInput
{
    [Required, MaxLength(32)] public string Phone { get; set; } = "";
}

public sealed class MobileCodeVerifyInput
{
    [Required, MaxLength(32)] public string Phone { get; set; } = "";
    [Required, MaxLength(16)] public string Code { get; set; } = "";
}

public sealed record MobileCodeRequestResult(string Message, int CooldownSeconds, int ExpiresInSeconds, string? DevCode = null);

public sealed class ForgotPasswordRequestInput
{
    [Required(ErrorMessage = "ایمیل یا شماره موبایل لازم است.")]
    [MaxLength(256)]
    public string Identifier { get; set; } = "";
}

public sealed record ForgotPasswordRequestResultViewModel(
    string Message,
    int CooldownSeconds,
    int ExpiresInSeconds,
    string? DevCode = null);

public sealed class ResetPasswordInput
{
    [Required(ErrorMessage = "ایمیل یا شماره موبایل لازم است.")]
    [MaxLength(256)]
    public string Identifier { get; set; } = "";

    [Required(ErrorMessage = "کدِ تأیید لازم است.")]
    [MaxLength(16)]
    public string Code { get; set; } = "";

    [Required(ErrorMessage = "رمز عبورِ جدید لازم است.")]
    [MinLength(8, ErrorMessage = "رمز عبورِ جدید حداقل ۸ نویسه است.")]
    [MaxLength(128)]
    public string NewPassword { get; set; } = "";
}

public sealed record ResetPasswordResultViewModel(string Message);

public sealed class UpdateProfileInput
{
    // null/omitted preserves the existing email. Empty explicitly clears it.
    [MaxLength(256)] public string? Email { get; set; }
    [Required(ErrorMessage = "نام و نامِ خانوادگی لازم است.")]
    [MaxLength(200)]
    public string FullName { get; set; } = "";

    [MaxLength(32)] public string? Phone { get; set; }
    [MaxLength(200)] public string? Company { get; set; }
    [MaxLength(80)] public string? Country { get; set; }
    [MaxLength(32)] public string? EconomicCode { get; set; }
    [MaxLength(32)] public string? NationalId { get; set; }
}

public sealed class ChangePasswordInput
{
    [Required(ErrorMessage = "رمزِ فعلی لازم است.")]
    [MaxLength(128)]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "رمزِ جدید لازم است.")]
    [MinLength(6, ErrorMessage = "رمزِ جدید حداقل ۶ نویسه است.")]
    [MaxLength(128)]
    public string NewPassword { get; set; } = "";
}

/* ============================ مدیریتِ کاربران ============================ */

/// <summary>
/// ساختِ مشتری از پنلِ مدیر — برایِ وقتی تجربه‌ای هست که باید به یک حسابِ
/// تازه وصل شود (مثلاً مشتریِ تلفنی که هنوز ثبت‌نام نکرده است).
/// </summary>
public sealed class CreateCustomerInput
{
    [Required(ErrorMessage = "نام و نامِ خانوادگی لازم است.")]
    [MaxLength(120)]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "ایمیل لازم است.")]
    [EmailAddress(ErrorMessage = "ایمیل معتبر نیست.")]
    [MaxLength(256)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "رمزِ عبورِ اولیه لازم است.")]
    [MinLength(8, ErrorMessage = "رمز دست‌کم ۸ نویسه باشد.")]
    [MaxLength(128)]
    public string Password { get; set; } = "";

    [MaxLength(160)] public string? Company { get; set; }
    [MaxLength(32)] public string? Phone { get; set; }
}

public sealed class UpdateCustomerInput
{
    public Role Role { get; set; } = Role.Customer;
    public bool Locked { get; set; }

    /// <summary>نامِ کامل؛ خالی یعنی «تغییر نده».</summary>
    [MaxLength(120)]
    public string? FullName { get; set; }

    /// <summary>نامِ شرکت؛ خالی یعنی «تغییر نده».</summary>
    [MaxLength(160)]
    public string? Company { get; set; }
    /// <summary>تهی یعنی بدون تغییر؛ رشتهٔ خالی یعنی حذف شمارهٔ تأییدنشده.</summary>
    [MaxLength(32)] public string? Phone { get; set; }

}
