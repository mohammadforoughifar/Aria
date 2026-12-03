using Northwind.Data.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Entities.Identity;

namespace Northwind.Data.Entities.Commerce;

/// <summary>
/// درخواستِ **آموزش** — مشتری از صفحهٔ «آموزش» یک دوره می‌خواهد (برایِ خودش یا
/// تیمش) و آکادمی آن را هماهنگ می‌کند.
///
/// <para>
/// چرخهٔ کار: جدید → تماس گرفته شد → زمان‌بندی شد → برگزار شد / لغو شد.
/// درخواست می‌تواند از کاربرِ واردشده بیاید (<see cref="UserId"/>) یا از فرمِ
/// مهمان — در هر دو حالت نام و شمارهٔ تماس رویِ خودِ رکورد می‌مانَد تا اگر
/// حساب بعداً حذف شد، پیگیریِ درخواست ممکن باشد.
/// </para>
/// </summary>
public class TrainingRequest : EntityBase
{
    /// <summary>شمارهٔ پیگیریِ خوانا برایِ مشتری و پشتیبانی، مثل <c>TR-1405-0007</c>.</summary>
    public string RequestNumber { get; set; } = "";

    /// <summary>کاربرِ ثبت‌کننده؛ <c>null</c> برایِ درخواستِ مهمان.</summary>
    public Guid? UserId { get; set; }
    public User? User { get; set; }

    /* ------------------------------ تماس ------------------------------ */

    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? Company { get; set; }
    public string? City { get; set; }

    /* ----------------------------- خودِ دوره ----------------------------- */

    /// <summary>عنوانِ دوره؛ یا یکی از دوره‌هایِ آکادمی یا «دورهٔ اختصاصی».</summary>
    public string Topic { get; set; } = "";

    /// <summary>ماژولی که آموزشش خواسته شده (اختیاری).</summary>
    public Guid? ProductId { get; set; }
    public Product? Product { get; set; }

    public TrainingMode Mode { get; set; } = TrainingMode.Online;
    public TrainingLevel Level { get; set; } = TrainingLevel.Beginner;

    /// <summary>تعدادِ شرکت‌کنندگان.</summary>
    public int Participants { get; set; } = 1;

    /// <summary>تاریخِ دلخواهِ مشتری (UTC).</summary>
    public DateTime? PreferredAt { get; set; }

    /// <summary>بازهٔ ساعتیِ دلخواه (صبح/بعدازظهر/عصر).</summary>
    public TrainingTimeSlot TimeSlot { get; set; } = TrainingTimeSlot.Morning;

    public string? Notes { get; set; }

    /* ---------------------------- سمتِ آکادمی ---------------------------- */

    public TrainingStatus Status { get; set; } = TrainingStatus.New;

    /// <summary>زمانِ قطعیِ برگزاری که آکادمی تعیین می‌کند (UTC).</summary>
    public DateTime? ScheduledAt { get; set; }

    /// <summary>مدرس/کارشناسِ مسئول.</summary>
    public string? TrainerName { get; set; }

    /// <summary>مبلغِ اعلام‌شده به مشتری (تومان) — خالی یعنی هنوز قیمت نداده‌ایم.</summary>
    /// <summary>
    /// ستونِ بازمانده از وقتی آموزش‌ها با اعلامِ مبلغ برگزار می‌شدند. اکنون همهٔ
    /// دوره‌ها رایگان‌اند (دورِ ۷۰) و این ستون نه پر می‌شود نه خوانده — فقط برایِ
    /// سازگاری با دیتابیس‌هایِ موجود نگه داشته شده است. حذفش نیازِ مایگریشن دارد.
    /// </summary>
    public decimal? QuotedPriceToman { get; set; }

    /// <summary>یادداشتِ داخلی؛ مشتری این را نمی‌بیند.</summary>
    public string? AdminNote { get; set; }

    /// <summary>زمانِ نخستین تماس/تغییرِ وضعیت.</summary>
    public DateTime? ContactedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    /// <summary>لغو توسطِ خودِ مشتری (برایِ نمایش در پنل و آمار).</summary>
    public bool CanceledByCustomer { get; set; }
}
