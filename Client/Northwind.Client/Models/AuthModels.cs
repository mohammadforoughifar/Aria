using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Northwind.Client.Helpers;

namespace Northwind.Client.Models;

/// <summary>
/// ابزارهای نرمال‌سازی و اعتبارسنجی ورودی‌های فارسی/ایرانی در فرم‌های احراز هویت.
/// </summary>
public static class AuthInputNormalizer
{
    private static readonly Regex IranMobilePattern = new(@"^09\d{9}$", RegexOptions.Compiled);
    private static readonly EmailAddressAttribute EmailAttribute = new();

    public static string ToEnglishDigits(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (c is >= '۰' and <= '۹') chars[i] = (char)('0' + (c - '۰'));
            else if (c is >= '٠' and <= '٩') chars[i] = (char)('0' + (c - '٠'));
        }
        return new string(chars);
    }

    public static string NormalizeIranMobile(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var ascii = ToEnglishDigits(value).Trim()
            .Replace(" ", "", StringComparison.Ordinal)
            .Replace("-", "", StringComparison.Ordinal)
            .Replace("_", "", StringComparison.Ordinal)
            .Replace("(", "", StringComparison.Ordinal)
            .Replace(")", "", StringComparison.Ordinal);

        if (ascii.StartsWith("+98", StringComparison.Ordinal))
            ascii = "0" + ascii[3..];
        else if (ascii.StartsWith("0098", StringComparison.Ordinal))
            ascii = "0" + ascii[4..];
        else if (ascii.StartsWith("98", StringComparison.Ordinal) && ascii.Length == 12)
            ascii = "0" + ascii[2..];

        return ascii;
    }

    public static bool IsValidIranMobile(string? value)
        => IranMobilePattern.IsMatch(NormalizeIranMobile(value));

    public static bool IsValidEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = ToEnglishDigits(value).Trim();
        return trimmed.Contains('.', StringComparison.Ordinal)
            && !trimmed.Contains(' ', StringComparison.Ordinal)
            && EmailAttribute.IsValid(trimmed);
    }

    public static bool IsValidIdentifier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = ToEnglishDigits(value).Trim();
        return trimmed.Contains('@', StringComparison.Ordinal)
            ? IsValidEmail(trimmed)
            : IsValidIranMobile(trimmed);
    }

    public static string NormalizeOtpCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var digits = ToEnglishDigits(value);
        return new string(digits.Where(char.IsDigit).Take(6).ToArray());
    }

    public static string FormatCountdown(int totalSeconds)
    {
        var clamped = Math.Max(0, totalSeconds);
        var mins = clamped / 60;
        var secs = clamped % 60;
        return mins > 0
            ? Fa.DigitsOf($"{mins}:{secs:00}")
            : $"{Fa.Num(secs)} ثانیه";
    }

    public static PasswordStrengthResult EvaluatePasswordStrength(string? password)
    {
        if (string.IsNullOrEmpty(password))
            return new PasswordStrengthResult(0, "", "حداقل ۸ نویسه شامل حرف و عدد وارد کنید");

        var hasLower = password.Any(char.IsLower);
        var hasUpper = password.Any(char.IsUpper);
        var hasDigit = password.Any(char.IsDigit);
        var hasSymbol = password.Any(ch => !char.IsLetterOrDigit(ch));
        var hasPersianLetter = password.Any(ch => ch is >= '\u0600' and <= '\u06FF');

        var score = 0;
        if (password.Length >= 8) score++;
        if (password.Length >= 11) score++;
        if (hasDigit && (hasLower || hasUpper || hasPersianLetter)) score++;
        if ((hasUpper && hasLower) || hasSymbol) score++;

        if (password.Length < 6)
            return new PasswordStrengthResult(1, "ضعیف", "بسیار کوتاه است — حداقل ۸ نویسه لازم است");
        if (password.Length < 8 || score <= 1)
            return new PasswordStrengthResult(1, "ضعیف", "از حروف و اعداد ترکیبی استفاده کنید");
        if (score == 2)
            return new PasswordStrengthResult(2, "متوسط", "افزودن حرف بزرگ یا نشانه رمز را قوی‌تر می‌کند");
        if (score == 3)
            return new PasswordStrengthResult(3, "متوسط", "رمز مناسبی است؛ یک نشانه یا کاراکتر بیشتر عالی می‌شود");

        return new PasswordStrengthResult(4, "قوی", "رمز عبور ایمن و استاندارد است");
    }
}

public sealed record PasswordStrengthResult(int Level, string Label, string Hint);

/* ------------------- مدل پیکربندیِ قابل‌گسترش برای فرم ثبت‌نام ------------------- */

public enum AuthFieldKind
{
    Text,
    Email,
    Mobile,
    Password
}

/// <summary>
/// تعریفِ پیکربندی‌شدهٔ هر فیلد در فرم ثبت‌نام.
/// برای افزودن یا حذف/اختیاری‌کردن هر فیلد در آینده، تنها کافی است فهرستِ
/// <see cref="RegisterFieldCatalog.Default"/> تغییر کند.
/// </summary>
public sealed class RegisterFieldDefinition
{
    public required string Key { get; init; }
    public required string Label { get; init; }
    public required string Placeholder { get; init; }
    public required string Icon { get; init; }
    public AuthFieldKind Kind { get; init; } = AuthFieldKind.Text;
    public bool Enabled { get; init; } = true;
    public bool Required { get; init; } = true;
    public string Autocomplete { get; init; } = "off";
    public string InputMode { get; init; } = "text";
    public string Dir { get; init; } = "rtl";
    public int MinLength { get; init; }
    public int MaxLength { get; init; } = 128;
    public int Order { get; init; }
    public string? Hint { get; init; }
    public bool ShowStrengthMeter { get; init; }
}

public static class RegisterFieldCatalog
{
    public static IReadOnlyList<RegisterFieldDefinition> Default { get; } =
    [
        new RegisterFieldDefinition
        {
            Key = "fullName",
            Label = "نام و نام خانوادگی",
            Placeholder = "نام و نام خانوادگی خود را بنویسید",
            Icon = "user",
            Kind = AuthFieldKind.Text,
            Enabled = true,
            Required = true,
            Autocomplete = "name",
            InputMode = "text",
            Dir = "rtl",
            MinLength = 2,
            MaxLength = 120,
            Order = 10
        },
        new RegisterFieldDefinition
        {
            Key = "email",
            Label = "ایمیل",
            Placeholder = "ایمیل کاری یا شخصی خود را وارد کنید",
            Icon = "mail",
            Kind = AuthFieldKind.Email,
            Enabled = true,
            Required = true,
            Autocomplete = "email",
            InputMode = "email",
            Dir = "ltr",
            MaxLength = 256,
            Order = 20
        },
        new RegisterFieldDefinition
        {
            Key = "mobile",
            Label = "شماره موبایل",
            Placeholder = "۰۹۱۲۳۴۵۶۷۸۹",
            Icon = "phone",
            Kind = AuthFieldKind.Mobile,
            Enabled = true,
            Required = true,
            Autocomplete = "tel",
            InputMode = "tel",
            Dir = "ltr",
            MinLength = 11,
            MaxLength = 16,
            Order = 30,
            Hint = "با همین شماره هم می‌توانید وارد شوید — همراهِ رمزِ عبور."
        },
        // فیلدِ قابل‌گسترشِ نمونه: در صورت نیاز کافی است Enabled = true شود.
        new RegisterFieldDefinition
        {
            Key = "company",
            Label = "نام شرکت یا سازمان",
            Placeholder = "اختیاری",
            Icon = "building",
            Kind = AuthFieldKind.Text,
            Enabled = false,
            Required = false,
            Autocomplete = "organization",
            InputMode = "text",
            Dir = "rtl",
            MaxLength = 160,
            Order = 35
        },
        new RegisterFieldDefinition
        {
            Key = "password",
            Label = "رمز عبور",
            Placeholder = "حداقل ۸ نویسه وارد کنید",
            Icon = "lock",
            Kind = AuthFieldKind.Password,
            Enabled = true,
            Required = true,
            Autocomplete = "new-password",
            InputMode = "text",
            Dir = "ltr",
            MinLength = 8,
            MaxLength = 128,
            Order = 40,
            ShowStrengthMeter = true
        },
        new RegisterFieldDefinition
        {
            Key = "confirmPassword",
            Label = "تکرار رمز عبور",
            Placeholder = "رمز عبور را دوباره بنویسید",
            Icon = "lock",
            Kind = AuthFieldKind.Password,
            Enabled = true,
            Required = true,
            Autocomplete = "new-password",
            InputMode = "text",
            Dir = "ltr",
            MinLength = 8,
            MaxLength = 128,
            Order = 50
        }
    ];
}

/* ----------------------------- مدل‌هایِ فرم ----------------------------- */

public sealed class LoginFormModel
{
    /// <summary>شناسهٔ ورود: ایمیل یا شمارهٔ موبایل (دورِ ۷۱).</summary>
    public string Identifier { get; set; } = "";
    public string Password { get; set; } = "";
    public bool RememberMe { get; set; } = true;
}

public sealed class RegisterFormModel
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public bool AcceptTerms { get; set; } = true;

    public string GetValue(string key) => _values.TryGetValue(key, out var val) ? val : "";

    public void SetValue(string key, string? value) => _values[key] = value ?? "";

    public string FullName => GetValue("fullName").Trim();
    public string Email => AuthInputNormalizer.ToEnglishDigits(GetValue("email")).Trim();
    public string Mobile => AuthInputNormalizer.NormalizeIranMobile(GetValue("mobile"));
    public string? Company => string.IsNullOrWhiteSpace(GetValue("company")) ? null : GetValue("company").Trim();
    public string Password => GetValue("password");
    public string ConfirmPassword => GetValue("confirmPassword");
}

public sealed class ForgotPasswordRequestFormModel
{
    public string Identifier { get; set; } = "";
}

public sealed class ResetPasswordFormModel
{
    public string Code { get; set; } = "";
    public string NewPassword { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
}
