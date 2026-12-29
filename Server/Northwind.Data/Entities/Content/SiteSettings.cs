using Northwind.Data.Common;

namespace Northwind.Data.Entities.Content;

/// <summary>
/// تنظیماتِ سایت — یک رکوردِ تکی (singleton)، به همین دلیل Id همیشه ۱ است و
/// کلیدِ Guid ندارد.
/// </summary>
public class SiteSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    public string SiteName { get; set; } = "";

    /// <summary>
    /// نشانیِ لوگویِ فروشگاه (مثلِ <c>/files/2f1c….png</c>). خالی یعنی لوگویِ
    /// پیش‌فرضِ خودِ سایت نشان داده شود.
    /// </summary>
    public string? LogoUrl { get; set; }

    /// <summary>نشانیِ دفترِ شرکت که در صفحهٔ «دربارهٔ ما» نمایش داده می‌شود.</summary>
    public string OfficeAddress { get; set; } = "";

    /// <summary>تصویرِ نقشهٔ بارگذاری‌شده از پنلِ تنظیماتِ سایت.</summary>
    public string? OfficeMapUrl { get; set; }

    /// <summary>
    /// ساعت‌هایِ پاسخ‌گویی که مدیر در تنظیماتِ فروشگاه ثبت می‌کند. هر خط یک
    /// ردیف است با قالبِ «عنوان: ساعت» — مثلِ «شنبه تا چهارشنبه: ۹:۰۰ – ۱۸:۰۰».
    /// صفحهٔ تماس و درخواست دمو همین متن را نشان می‌دهد.
    /// </summary>
    public string SupportHours { get; set; } = "";
    public string SupportEmail { get; set; } = "";
    public string SalesEmail { get; set; } = "";
    public string SupportPhone { get; set; } = "";

    public string HeroHeadline { get; set; } = "";
    public string HeroSubheading { get; set; } = "";

    /// <summary>
    /// محتوایِ JSONِ صفحهٔ «دربارهٔ ما». این بخش متشکل از چند فهرستِ کوچک و
    /// متن‌هایِ وابسته به هم است و فقط از مسیرِ تنظیماتِ سایت ویرایش می‌شود؛
    /// به همین دلیل به‌جای جدول‌هایِ متعدد، یک سندِ JSON در همان رکوردِ تکی
    /// نگه داشته می‌شود. خالی یعنی محتوایِ پیش‌فرضِ خودِ برنامه.
    /// </summary>
    public string? AboutJson { get; set; }

    /// <summary>
    /// فهرستِ JSONِ نمایندگی‌ها برای صفحهٔ «نمایندگی‌ها». هر ردیف شامل شهر،
    /// نام دفتر، مسئول، تلفن، ایمیل، نشانی، خدمات و وضعیت فعال/غیرفعال است.
    /// این فهرست فقط از بخش تنظیمات سایت مدیریت می‌شود؛ خالی یعنی فهرست
    /// پیش‌فرض خود برنامه.
    /// </summary>
    public string? AgenciesJson { get; set; }

    /// <summary>متن قوانین و شرایط استفاده که مدیر سایت تعریف می‌کند.</summary>
    public string? SiteRules { get; set; }

    /// <summary>نشانی‌های عمومی شبکه‌های اجتماعی به صورت JSON.</summary>
    public string? SocialLinksJson { get; set; }

    /// <summary>نرخِ مالیات بر ارزش افزوده به واحدِ «پایهٔ یک‌صدمِ درصد» (۱۰۰۰ = ۱۰٪).</summary>
    public int TaxRateBps { get; set; } = 1000;

    public int TrialDays { get; set; } = 14;

    /* -------------------- هزینهٔ نصب و راه‌اندازی (دورِ ۵۶) --------------------
       نسخهٔ لوکال (نصب رویِ سرورِ خودِ مشتری) هزینهٔ نصب دارد: حضورِ کارشناس،
       استقرار و انتقالِ داده. مدیر از پنل، مبلغ را می‌گذارد و با کلیدِ
       «فعال/غیرفعال» آن را روشن یا خاموش می‌کند — یک‌بار بر هر فاکتور
       (اگر سفارش حداقل یک ردیفِ لوکال داشته باشد).                       */

    public bool InstallationFeeEnabled { get; set; }

    /// <summary>مبلغِ هزینهٔ نصب به تومان (فقط وقتی <see cref="InstallationFeeEnabled"/> روشن است).</summary>
    public decimal InstallationFeeToman { get; set; }
    public bool MaintenanceMode { get; set; }
    public string? Announcement { get; set; }

    /* ------------------------------ پیامک (دورِ ۴۱) ------------------------------
       کلیدِ API در جدولِ تنظیمات می‌مانَد، نه در سورس؛ پنلِ مدیریت آن را ست می‌کند و
       هرگز در پاسخِ عمومیِ /api/v1/settings برنمی‌گردد (فقط در مسیرِ مدیر و ماسک‌شده). */

    /// <summary>کلیدِ سراسریِ پیامک؛ خاموش یعنی هیچ پیامکی فرستاده نمی‌شود.</summary>
    public bool SmsEnabled { get; set; }

    /// <summary>سرویس‌دهنده — فعلاً فقط <c>kavenegar</c>.</summary>
    public string SmsProvider { get; set; } = "kavenegar";

    /// <summary>کلیدِ API کاوه‌نگار.</summary>
    public string? SmsApiKey { get; set; }

    /// <summary>شمارهٔ خطِ فرستنده (برایِ ارسالِ متنی؛ در ارسالِ الگویی لازم نیست).</summary>
    public string? SmsSenderNumber { get; set; }

    /// <summary>مسیر SDK؛ null فقط برای مقداردهی اولیه از پیکربندی است.</summary>
    public bool? SmsSdkSendEnabled { get; set; }

    /// <summary>موبایلِ مدیر/پشتیبان برایِ خبرِ سفارش و درخواست‌ها.</summary>
    public string? SmsAdminNumber { get; set; }

    /* ----------------------------- چت‌بات (دورِ ۷۲) -----------------------------
       ویجتِ گفت‌وگویِ خودکار در همهٔ صفحاتِ فروشگاه. حالتِ «ترکیبی»: اول دانشِ
       داخلی (پرسش‌های پرتکرار، محصولات و قیمت‌ها، مقالات، «دربارهٔ ما» و تماس)
       و اگر جواب پیدا نشد و کلید تنظیم شده باشد، از سرویسِ هوش مصنوعیِ
       سازگار با OpenAI. کلید مثلِ کلیدِ پیامک در پایگاه‌داده می‌مانَد و هرگز
       در پاسخِ عمومیِ تنظیمات برنمی‌گردد.                                       */

    /// <summary>کلیدِ روشن/خاموشِ کلیِ ویجت — خاموش یعنی دکمهٔ چت هم دیده نمی‌شود.</summary>
    public bool ChatbotEnabled { get; set; } = true;

    /// <summary>کلیدِ سرویسِ هوش مصنوعی (OpenAI-compatible)؛ تهی یعنی فقط دانشِ داخلی.</summary>
    public string? ChatbotApiKey { get; set; }

    /// <summary>نشانیِ پایهٔ API — پیش‌فرضِ خالی یعنی <c>https://api.openai.com/v1</c>.</summary>
    public string? ChatbotBaseUrl { get; set; }

    /// <summary>نامِ مدل، مثلِ <c>gpt-4o-mini</c>.</summary>
    public string ChatbotModel { get; set; } = "gpt-4o-mini";

    /// <summary>پیامِ خوش‌آمدِ ویجت؛ خالی یعنی متنِ پیش‌فرضِ برنامه.</summary>
    public string? ChatbotWelcome { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
