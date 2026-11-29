using Northwind.Data.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;

namespace Northwind.Data.Entities.Commerce;

/// <summary>
/// درخواستِ **نصب و راه‌اندازیِ** ماژولِ خریداری‌شده.
///
/// <para>
/// چرا این موجودیت وجود دارد؟ نرم‌افزار از داخلِ سایت دانلود نمی‌شود: مشتری
/// می‌خرد، بعد تیمِ پشتیبانی — حضوری یا آنلاین — برنامه را روی سیستمِ او نصب و
/// راه‌اندازی می‌کند. این رکورد همان درخواست است و چرخهٔ کارش را نگه می‌دارد
/// (در انتظار → زمان‌بندی‌شده → در حالِ نصب → نصب‌شده / لغوشده).
/// </para>
/// </summary>
public class InstallationRequest : EntityBase
{
    public Guid UserId { get; set; }
    public Northwind.Data.Entities.Identity.User? User { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>سفارشی که این نصب به آن مربوط است (اختیاری).</summary>
    public Guid? OrderId { get; set; }
    public Northwind.Data.Entities.Commerce.Order? Order { get; set; }

    /// <summary>شمارهٔ سفارش برایِ نمایشِ سریع در پنلِ مدیر.</summary>
    public string? OrderNumber { get; set; }

    public InstallationMethod Method { get; set; } = InstallationMethod.Online;
    public InstallationStatus Status { get; set; } = InstallationStatus.Pending;

    /// <summary>زمانِ دلخواهِ مشتری — تاریخ و ساعت (UTC).</summary>
    public DateTime? PreferredAt { get; set; }

    /// <summary>زمانِ قطعی‌شده توسطِ پشتیبانی.</summary>
    public DateTime? ScheduledAt { get; set; }

    /// <summary>نشانیِ نصب برایِ حالتِ حضوری.</summary>
    public string? Address { get; set; }

    public string? City { get; set; }

    /// <summary>شمارهٔ تماس برایِ هماهنگی (موبایل/ثابت).</summary>
    public string? Phone { get; set; }

    /// <summary>توضیحِ مشتری: تعدادِ سیستم، نسخهٔ ویندوز، محدودیتِ زمانی…</summary>
    public string? Notes { get; set; }

    /// <summary>یادداشتِ داخلیِ پشتیبانی (مشتری این را نمی‌بیند).</summary>
    public string? SupportNote { get; set; }

    /// <summary>نامِ کارشناسِ مسئول.</summary>
    public string? TechnicianName { get; set; }

    /// <summary>زمانِ بسته‌شدن/نصبِ نهایی.</summary>
    public DateTime? CompletedAt { get; set; }
}
