using System.ComponentModel.DataAnnotations;
using Northwind.Core.Validation;
using Northwind.Data.Enums;

namespace Northwind.Core.Models.Commerce;

/* ======================= درخواستِ آموزش (دورِ ۶۴) =======================
   مشتری از صفحهٔ «آموزش» یک دوره می‌خواهد: حضوری، آنلاین یا ویدیویی. همهٔ
   فیلدها این‌جا اعتبارسنجی می‌شوند تا خطاها فارسی و پیش از رسیدن به موتورِ
   داده برگردند.                                                          */

/// <summary>فرمِ «درخواستِ دوره» — چه از کاربرِ واردشده، چه از مهمان.</summary>
public sealed class CreateTrainingRequestInput
{
    [Required(ErrorMessage = "نام و نام خانوادگی را وارد کنید.")]
    [StringLength(160, MinimumLength = 3, ErrorMessage = "نام باید بین ۳ و ۱۶۰ نویسه باشد.")]
    public string FullName { get; set; } = "";

    /// <summary>موبایل؛ ارقامِ فارسی/عربی هم پذیرفته و به لاتین تبدیل می‌شوند.</summary>
    [Required(ErrorMessage = "شمارهٔ تماس لازم است.")]
    [StringLength(32, ErrorMessage = "شمارهٔ تماس طولانی‌تر از حدِ مجاز است.")]
    public string Phone { get; set; } = "";

    [OptionalEmail(ErrorMessage = "قالبِ رایانامه درست نیست.")]
    [StringLength(200)]
    public string? Email { get; set; }

    [StringLength(200, ErrorMessage = "نامِ شرکت حداکثر ۲۰۰ نویسه است.")]
    public string? Company { get; set; }

    [StringLength(80)]
    public string? City { get; set; }

    [Required(ErrorMessage = "عنوانِ دوره را انتخاب کنید.")]
    [StringLength(160, MinimumLength = 2, ErrorMessage = "عنوانِ دوره باید بین ۲ و ۱۶۰ نویسه باشد.")]
    public string Topic { get; set; } = "";

    /// <summary>ماژولی که آموزشش خواسته شده (اختیاری).</summary>
    public Guid? ProductId { get; set; }

    public TrainingMode Mode { get; set; } = TrainingMode.Online;

    public TrainingLevel Level { get; set; } = TrainingLevel.Beginner;

    [Range(1, 200, ErrorMessage = "تعدادِ شرکت‌کنندگان بین ۱ و ۲۰۰ نفر است.")]
    public int Participants { get; set; } = 1;

    /// <summary>تاریخِ دلخواه (میلادی، UTC). خالی یعنی «هر زمان که هماهنگ شد».</summary>
    public DateTime? PreferredAt { get; set; }

    public TrainingTimeSlot TimeSlot { get; set; } = TrainingTimeSlot.Morning;

    [StringLength(1500, ErrorMessage = "توضیحات حداکثر ۱۵۰۰ نویسه است.")]
    public string? Notes { get; set; }
}

/// <summary>تغییرِ وضعیت/زمان/مدرس/قیمت از پنلِ آکادمی.</summary>
public sealed class UpdateTrainingRequestInput
{
    public TrainingStatus Status { get; set; }

    public DateTime? ScheduledAt { get; set; }

    [StringLength(120)]
    public string? TrainerName { get; set; }

    /// <summary>مبلغِ اعلام‌شده به مشتری؛ خالی = هنوز قیمت نداده‌ایم.</summary>
    [Range(0, 10_000_000_000, ErrorMessage = "مبلغِ اعلام‌شده معتبر نیست.")]
    public decimal? QuotedPriceToman { get; set; }

    [StringLength(1500)]
    public string? AdminNote { get; set; }

    /// <summary>لغوِ درخواست با همین درخواست (بدونِ نیاز به وضعیت).</summary>
    public bool Cancel { get; set; }
}

/// <summary>یک درخواستِ آموزش، همان‌طور که مشتری و مدیر می‌بینند.</summary>
public sealed record TrainingRequestViewModel(
    Guid Id,
    string RequestNumber,
    Guid? UserId,
    string FullName,
    string Phone,
    string? Email,
    string? Company,
    string? City,
    string Topic,
    Guid? ProductId,
    string? ProductName,
    string? ProductSlug,
    TrainingMode Mode,
    TrainingLevel Level,
    int Participants,
    DateTime? PreferredAt,
    TrainingTimeSlot TimeSlot,
    string? Notes,
    TrainingStatus Status,
    DateTime? ScheduledAt,
    string? TrainerName,
    decimal? QuotedPriceToman,
    /// <summary>یادداشتِ داخلی — فقط مدیر آن را می‌بیند.</summary>
    string? AdminNote,
    DateTime? ContactedAt,
    DateTime? CompletedAt,
    bool CanceledByCustomer,
    DateTime CreatedAt,
    /// <summary>وضعیتِ خوانا برایِ نمایش («در انتظارِ تماس» …).</summary>
    string StatusLabel);

/// <summary>شمارنده‌هایِ درخواست‌هایِ آموزش — کارتِ پیشخوان و نشانِ سایدبار.</summary>
public sealed record TrainingSummaryViewModel(
    int New,
    int Contacted,
    int Scheduled,
    int Completed,
    int Canceled,
    /// <summary>درخواست‌هایِ باز (جدید + تماس‌گرفته + زمان‌بندی‌شده).</summary>
    int Open,
    /// <summary>تعدادِ درخواست‌هایِ همین کاربر (صفر برایِ مهمان).</summary>
    int Mine);
