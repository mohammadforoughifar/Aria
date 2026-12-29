using Microsoft.AspNetCore.Hosting;
using Northwind.Core.Services.Security;
using Northwind.Data.Persistence;

namespace Northwind.Api;

/// <summary>
/// سخت‌گیریِ پیکربندیِ تولید (فاز ۵).
///
/// در محیطِ Production برنامه با سکرتِ پیش‌فرض، دادهٔ نمایشی، رمزِ نمونه یا
/// پرداختِ Mock اصلاً بالا نمی‌آید: همهٔ مواردِ مهلک یک‌جا گزارش می‌شوند و
/// فرایند با کدِ خروجِ ۱ تمام می‌شود تا خطای پیکربندی در همان شروع دیده شود،
/// نه بعد از deploy. مواردِ غیرمهلک (مثلاً دامنهٔ نهایی هنوز تنظیم نشده)
/// هشدارند و مانعِ اجرا نمی‌شوند.
///
/// سکرت‌ها باید از متغیرِ محیطی بیایند (Jwt__Key، Database__ConnectionString
/// یا ConnectionStrings__DefaultConnection، Payments__Zarinpal__MerchantId و…)؛
/// فایل‌های appsettings فقط placeholder دارند. جزئیات: docs/PRODUCTION-HARDENING.md
/// </summary>
public static class ProductionHardening
{
    public static void Validate(IConfiguration config, IWebHostEnvironment env, DatabaseOptions db)
    {
        if (!env.IsProduction()) return;

        var fatal = new List<string>();
        var warnings = new List<string>();

        // --- کلید امضای JWT: پیش‌فرضِ توسعه یا مقدار کوتاه یعنی توکن‌ها با کلیدی
        // شناخته‌شده امضا می‌شوند و هر کسی می‌تواند توکن جعل کند. ---
        var jwtKey = config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(jwtKey)
            || jwtKey == JwtOptions.DevelopmentDefaultKey
            || jwtKey.Trim().Length < 32)
            fatal.Add("Jwt:Key نامعتبر است (خالی، همان کلیدِ پیش‌فرضِ توسعه، یا کوتاه‌تر از ۳۲ نویسه). " +
                      "متغیر محیطی Jwt__Key را با یک مقدار تصادفیِ طولانی تنظیم کنید (مثلاً openssl rand -base64 48).");

        // --- دادهٔ نمایشی: حساب‌های نمونه با رمزهای معلوم (DemoSeeder) ---
        if (db.SeedDemoData)
            fatal.Add("Database:SeedDemoData=true است؛ دادهٔ نمایشی و حساب‌های نمونه نباید در تولید ساخته شوند. آن را false کنید (یا متغیر Database__SeedDemoData را حذف کنید).");

        // --- رشتهٔ اتصال: رمز نمونه/placeholder یعنی یا دیتابیس اشتباه وصل می‌شود یا با رمزِ لو رفته ---
        var cs = db.ConnectionString;
        if (string.IsNullOrWhiteSpace(cs))
            fatal.Add("رشتهٔ اتصال SQL Server تنظیم نشده است. Database__ConnectionString یا ConnectionStrings__DefaultConnection را در محیط تنظیم کنید.");
        else if (cs.Contains("Admin@123", StringComparison.OrdinalIgnoreCase)
              || cs.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase)
              || cs.Contains("Password=;", StringComparison.OrdinalIgnoreCase)
              || cs.Contains("Password=\"\"", StringComparison.OrdinalIgnoreCase))
            fatal.Add("رشتهٔ اتصال حاوی رمزِ نمونه/placeholder است؛ رمز واقعی دیتابیس را فقط از متغیر محیطی بدهید، هرگز از فایلِ داخل ریپو.");

        // --- پرداخت Mock فقط در Developmentِ صریح (OrderService هم جداگانه گارد دارد) ---
        if (config.GetValue<bool>("Payments:AllowDevelopmentMockCheckout"))
            fatal.Add("Payments:AllowDevelopmentMockCheckout در تولید باید false باشد؛ پرداختِ واقعی فقط از درگاه است.");

        // --- هشدارهای غیرمهلک ---
        var hosts = config["AllowedHosts"];
        if (string.IsNullOrWhiteSpace(hosts) || hosts.Trim() == "*")
            warnings.Add("AllowedHosts محدود نشده است؛ دامنهٔ واقعی را با متغیر محیطی AllowedHosts تنظیم کنید.");

        var seo = config["Seo:PublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(seo)
            || seo.Contains("yourdomain", StringComparison.OrdinalIgnoreCase)
            || seo.Contains("example", StringComparison.OrdinalIgnoreCase))
            warnings.Add("Seo:PublicBaseUrl روی دامنهٔ واقعی تنظیم نشده است؛ URLهای کانونی/اشتراک‌گذاری موقتاً از هدرِ درخواست ساخته می‌شوند.");

        var merchant = config["Payments:Zarinpal:MerchantId"];
        if (string.IsNullOrWhiteSpace(merchant))
            warnings.Add("زرین‌پال: MerchantId تنظیم نشده است؛ تا زمانی که Payments__Zarinpal__MerchantId در محیط ست نشود، تسویه با 503 (payment_gateway_unavailable) برمی‌گردد و فروشگاه فقط اطلاع‌رسانی می‌کند.");
        else if (string.IsNullOrWhiteSpace(config["Payments:Zarinpal:CallbackUrl"]))
            warnings.Add("زرین‌پال: CallbackUrl تنظیم نشده است؛ برگشتِ کاربر از درگاه کار نخواهد کرد.");

        if (config.GetValue<bool?>("Payments:Zarinpal:Sandbox") == true)
            warnings.Add("زرین‌پال: Sandbox=true است (درگاه آزمایشی)؛ برای پذیرشِ واقعی آن را false کنید.");

        if (config.GetValue<bool>("KavenegarSms:SdkSendEnabled")
            && string.IsNullOrWhiteSpace(config["KavenegarSms:ApiKey"]))
            warnings.Add("KavenegarSms:SdkSendEnabled=true ولی ApiKey خالی است؛ پیامک ارسال نخواهد شد.");

        foreach (var w in warnings)
            Console.WriteLine($"▸ هشدار پیکربندی تولید: {w}");

        if (fatal.Count == 0) return;

        foreach (var f in fatal)
            Console.Error.WriteLine($"✖ پیکربندی تولید ناامن است: {f}");
        Console.Error.WriteLine("✖ برنامه در محیط Production با پیکربندی بالا نمی‌آید. سکرت‌ها را از متغیر محیطی بدهید (docs/PRODUCTION-HARDENING.md).");
        Environment.Exit(1);
    }
}
