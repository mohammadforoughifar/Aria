using Northwind.Data.Common;

namespace Northwind.Data.Entities.Support;

/// <summary>
/// الگویِ پیامکِ خدماتی (دورِ ۴۱).
///
/// چرا جدول و نه متنِ سخت‌کدشده؟ چون متنِ الگو در سامانهٔ پیامک (کاوه‌نگار) تعریف
/// و تأیید می‌شود و «کدِ الگو» را مدیر باید از پنلِ همان سامانه بردارد و این‌جا
/// بگذارد. متنِ ذخیره‌شده این‌جا **آینهٔ** همان الگوست: برایِ نمایش، برایِ جست‌وجو،
/// و برایِ ارسالِ متنی (وقتی کدِ الگو خالی است).
///
/// کلیدها ثابت‌اند و در کد به رویدادها وصل شده‌اند:
/// <c>order-customer</c>، <c>order-admin</c>، <c>consult-customer</c>،
/// <c>consult-admin</c>، <c>demo-customer</c>، <c>demo-admin</c>.
/// </summary>
public class SmsTemplate : EntityBase
{
    /// <summary>کلیدِ ثابتِ رویداد — یکتا.</summary>
    public string Key { get; set; } = "";

    /// <summary>عنوانِ فارسی برایِ پنل.</summary>
    public string Title { get; set; } = "";

    /// <summary><c>customer</c> یا <c>admin</c> — مخاطبِ الگو.</summary>
    public string Audience { get; set; } = "customer";

    /// <summary>کدِ الگو در سامانهٔ پیامک (مثلِ <c>order-created</c>).</summary>
    public string PatternCode { get; set; } = "";

    /// <summary>متنِ الگو با جای‌نگهدارهایِ <c>{...}</c>.</summary>
    public string Body { get; set; } = "";

    /// <summary>راهنمایِ متغیرها، برایِ نمایش در پنل.</summary>
    public string TokenHint { get; set; } = "";

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}

/// <summary>
/// دفترِ ارسالِ پیامک: هر تلاش یک ردیف. چرا؟ چون پیامک پول دارد و باید معلوم
/// باشد چه رفت، به که رفت، و اگر نرفت چرا. خطایِ ارسال هرگز به کاربرِ سایت
/// نشان داده نمی‌شود؛ این‌جا ثبت می‌شود.
/// </summary>
public class SmsLog : EntityBase
{
    /// <summary>گیرنده به شکلِ نرمال‌شده: <c>09xxxxxxxxx</c>.</summary>
    public string To { get; set; } = "";

    /// <summary>کلیدِ الگو (یا <c>test</c> برایِ ارسالِ آزمایشی).</summary>
    public string TemplateKey { get; set; } = "";

    public string? PatternCode { get; set; }

    /// <summary>متنِ نهایی — همان چیزی که برایِ گیرنده رفت (یا می‌رفت).</summary>
    public string? Body { get; set; }

    public string Provider { get; set; } = "kavenegar";

    /// <summary><c>sent</c>، <c>failed</c> یا <c>skipped</c>.</summary>
    public string Status { get; set; } = "queued";

    public string? ProviderMessageId { get; set; }

    /// <summary>پیامِ خطایِ سرویس‌دهنده (برایِ عیب‌یابیِ مدیر).</summary>
    public string? Error { get; set; }

    public Guid? UserId { get; set; }

    /// <summary>شمارهٔ سفارش/تیکت/درخواست — تا بتوان پیامک را به رکوردش چسباند.</summary>
    public string? Reference { get; set; }
}
