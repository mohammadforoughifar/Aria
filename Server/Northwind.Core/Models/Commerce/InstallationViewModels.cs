using System.ComponentModel.DataAnnotations;
using Northwind.Data.Enums;

namespace Northwind.Core.Models.Commerce;

/* ==================== نصب و راه‌اندازی توسطِ پشتیبانی ====================
   نرم‌افزار از سایت دانلود نمی‌شود. مشتری پس از خرید، درخواستِ نصب می‌دهد و
   تیمِ پشتیبانی حضوری یا آنلاین آن را نصب و راه‌اندازی می‌کند.            */

/// <summary>یک درخواستِ نصب، همان‌طور که مشتری و مدیر می‌بینند.</summary>
public sealed record InstallationRequestViewModel(
    Guid Id,
    Guid ProductId,
    string ProductName,
    string ProductSlug,
    string? ProductImage,
    string? OrderNumber,
    InstallationMethod Method,
    InstallationStatus Status,
    DateTime? PreferredAt,
    DateTime? ScheduledAt,
    string? Address,
    string? City,
    string? Phone,
    string? Notes,
    /// <summary>یادداشتِ پشتیبانی — فقط در پاسخِ مدیر پر می‌شود.</summary>
    string? SupportNote,
    string? TechnicianName,
    DateTime? CompletedAt,
    DateTime CreatedAt,
    /// <summary>نامِ مشتری — فقط در فهرستِ مدیر.</summary>
    string? CustomerName,
    string? CustomerEmail,
    /// <summary>متنِ فارسیِ وضعیت، آمادهٔ نمایش.</summary>
    string StatusText,
    string MethodText,
    string? CategoryIcon = null,
    string? CategorySlug = null,
    /// <summary>تصویرِ پروفایلِ مشتری — برایِ فهرستِ مدیر؛ تهی ⇒ تصویرِ پیش‌فرض.</summary>
    string? CustomerAvatarUrl = null);

/// <summary>بدنهٔ ثبتِ درخواستِ نصب — <c>POST /api/v1/installations</c>.</summary>
public sealed class CreateInstallationInput
{
    [Required(ErrorMessage = "انتخابِ ماژول لازم است.")]
    public Guid ProductId { get; set; }

    /// <summary>حضوری یا آنلاین.</summary>
    public InstallationMethod Method { get; set; } = InstallationMethod.Online;

    /// <summary>زمانِ دلخواهِ مشتری (اختیاری).</summary>
    public DateTime? PreferredAt { get; set; }

    /// <summary>برایِ نصبِ حضوری الزامی است.</summary>
    [MaxLength(400, ErrorMessage = "نشانی حداکثر ۴۰۰ نویسه است.")]
    public string? Address { get; set; }

    [MaxLength(80, ErrorMessage = "شهر حداکثر ۸۰ نویسه است.")]
    public string? City { get; set; }

    [MaxLength(32, ErrorMessage = "شمارهٔ تماس حداکثر ۳۲ نویسه است.")]
    public string? Phone { get; set; }

    [MaxLength(1200, ErrorMessage = "توضیحات حداکثر ۱۲۰۰ نویسه است.")]
    public string? Notes { get; set; }

    /// <summary>سفارشِ مرتبط (اختیاری) — از صفحهٔ سفارش‌ها پر می‌شود.</summary>
    public Guid? OrderId { get; set; }
}

/// <summary>به‌روزرسانیِ درخواست توسطِ پشتیبانی — <c>PATCH /api/v1/admin/installations/{id}</c>.</summary>
public sealed class UpdateInstallationInput
{
    public InstallationStatus Status { get; set; } = InstallationStatus.Pending;

    /// <summary>زمانِ قطعیِ نصب؛ اگر خالی باشد، زمانِ دلخواهِ مشتری می‌مانَد.</summary>
    public DateTime? ScheduledAt { get; set; }

    [MaxLength(120)] public string? TechnicianName { get; set; }

    [MaxLength(1200)] public string? SupportNote { get; set; }

    /// <summary>اگر تغییرِ وضعیت را مشتری خواسته باشد.</summary>
    public bool Cancel { get; set; }
}

/// <summary>خلاصهٔ کارتِ «نصب» در پیشخوانِ مشتری.</summary>
public sealed record InstallationSummaryViewModel(
    int Pending,
    int Scheduled,
    int InProgress,
    int Completed,
    int Canceled)
{
    public int Active => Pending + Scheduled + InProgress;
}
