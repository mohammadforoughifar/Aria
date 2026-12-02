using System.ComponentModel.DataAnnotations;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Support;
using Northwind.Data.Enums;

namespace Northwind.Core.Models.Content;

/* =============================== مقاله =============================== */

public sealed record ArticleViewModel(
    Guid Id, string Slug, string Title, string Excerpt, string Body,
    string? Category, bool IsPublished, DateTime PublishedAt, int ReadMinutes);

public sealed class ArticleInput
{
    [Required(ErrorMessage = "عنوانِ مقاله لازم است.")]
    [MaxLength(240)]
    public string Title { get; set; } = "";

    [MaxLength(160)] public string Slug { get; set; } = "";

    [Required(ErrorMessage = "خلاصهٔ مقاله لازم است.")]
    [MaxLength(600)]
    public string Excerpt { get; set; } = "";

    [Required(ErrorMessage = "متنِ مقاله لازم است.")]
    public string Body { get; set; } = "";

    [MaxLength(80)] public string? Category { get; set; }
    public bool IsPublished { get; set; } = true;
    [Range(1, 120)] public int ReadMinutes { get; set; } = 4;
}

/* ============================== نقلِ‌قول ============================== */

public sealed record TestimonialViewModel(
    Guid Id, string AuthorName, string AuthorRole, string Company, string Quote, int Rating,
    TestimonialKind Kind = TestimonialKind.Text,
    string? MediaUrl = null,
    string? PosterUrl = null,
    int? DurationSeconds = null,
    int SortOrder = 0,
    bool IsPublished = true,
    /// <summary>وضعیتِ بازبینی؛ برایِ نمایشِ «در انتظار» در پنل.</summary>
    TestimonialStatus Status = TestimonialStatus.Approved,
    /// <summary>صاحبِ تجربه، اگر مشتری خودش فرستاده باشد.</summary>
    Guid? UserId = null,
    /// <summary>ایمیلِ صاحبِ تجربه (برایِ پنلِ مدیر)؛ تهی برایِ تجربه‌هایِ دستی.</summary>
    string? AuthorEmail = null,
    /// <summary>تاریخِ ثبت — برایِ نمایش در پنل‌ها.</summary>
    DateTime? CreatedAt = null,
    /// <summary>تصویرِ پروفایلِ صاحبِ تجربه؛ تهی ⇒ تصویرِ پیش‌فرضِ سایت.</summary>
    string? AuthorAvatarUrl = null,
    /// <summary>محصولِ مرتبط؛ تهی = تجربهٔ عمومیِ صفحهٔ اصلی.</summary>
    Guid? ProductId = null,
    /// <summary>نامِ محصول (برایِ نمایش در پنلِ مدیر).</summary>
    string? ProductName = null);

/// <summary>
/// تجربه‌ای که خودِ مشتری از پنلِ خودش می‌فرستد. نام/شرکت از پروفایلِ خودش
/// برداشته می‌شود؛ وضعیت همیشه «در انتظارِ تأیید» است.
/// </summary>
public sealed class CustomerTestimonialInput
{
    public TestimonialKind Kind { get; set; } = TestimonialKind.Text;

    [MaxLength(1000)]
    public string Quote { get; set; } = "";

    [MaxLength(400)]
    public string? MediaUrl { get; set; }

    [MaxLength(400)]
    public string? PosterUrl { get; set; }

    public int? DurationSeconds { get; set; }
}

/// <summary>تأیید/ردِ تجربه توسطِ مدیر.</summary>
public sealed class TestimonialStatusInput
{
    public TestimonialStatus Status { get; set; } = TestimonialStatus.Approved;
}

/// <summary>«این تجربه در سکشنِ صفحهٔ اصلی دیده شود یا نه».</summary>
public sealed class TestimonialPublishInput
{
    public bool IsPublished { get; set; } = true;
}

/// <summary>ورودیِ مدیر برایِ ساخت/ویرایشِ تجربهٔ مشتری (متن، صدا یا ویدیو).</summary>
public sealed class TestimonialInput
{
    /// <summary>
    /// محصولی که این تجربه دربارهٔ آن است (اختیاری). با انتخابِ محصول، تجربه در
    /// پایینِ صفحهٔ همان محصول هم دیده می‌شود.
    /// </summary>
    public Guid? ProductId { get; set; }

    [Required(ErrorMessage = "نامِ مشتری لازم است.")]
    [MaxLength(160)]
    public string AuthorName { get; set; } = "";

    [MaxLength(160)] public string AuthorRole { get; set; } = "";

    [MaxLength(200)] public string Company { get; set; } = "";

    /// <summary>متنِ تجربه؛ برایِ نوعِ «متن» اجباری است (در سرویس بررسی می‌شود).</summary>
    [MaxLength(1000)]
    public string Quote { get; set; } = "";

    /// <summary>متن، صدا یا ویدیو.</summary>
    public TestimonialKind Kind { get; set; } = TestimonialKind.Text;

    /// <summary>نشانیِ فایلِ صدا/ویدیو که با فرمِ بارگذاری ساخته می‌شود.</summary>
    [MaxLength(400)]
    public string? MediaUrl { get; set; }

    [MaxLength(400)]
    public string? PosterUrl { get; set; }

    /// <summary>مدت بر حسبِ ثانیه؛ تهی = نامعلوم.</summary>
    public int? DurationSeconds { get; set; }

    public int SortOrder { get; set; }

    public bool IsPublished { get; set; } = true;

    [Range(1, 5, ErrorMessage = "امتیاز بینِ ۱ تا ۵ است.")]
    public int Rating { get; set; } = 5;

    /// <summary>
    /// اگر تجربه به یک مشتریِ ثبت‌شده تعلق دارد، شناسه‌اش این‌جاست؛ در آن
    /// صورت در پنلِ خودِ مشتری هم دیده می‌شود. تهی = تجربهٔ دستیِ مدیر.
    /// </summary>
    public Guid? UserId { get; set; }
}

/* ============================ پرسش‌هایِ پرتکرار ============================ */

public sealed record FaqViewModel(Guid Id, string Question, string Answer);

public sealed class FaqInput
{
    [Required(ErrorMessage = "پرسش لازم است.")]
    [MaxLength(400)]
    public string Question { get; set; } = "";

    [Required(ErrorMessage = "پاسخ لازم است.")]
    [MaxLength(4000)]
    public string Answer { get; set; } = "";

    public int SortOrder { get; set; }
}

/* ============================== تنظیمات ============================== */

public sealed record SiteSettingsViewModel(
    string SiteName, string SupportEmail, string SalesEmail, string SupportPhone,
    string HeroHeadline, string HeroSubheading, int TaxRateBps, int TrialDays,
    bool MaintenanceMode, string Announcement,
    /// <summary>نشانیِ لوگویِ بارگذاری‌شده (زیرِ /files)؛ خالی = لوگویِ پیش‌فرض.</summary>
    string? LogoUrl = null,
    /// <summary>ساعت‌هایِ پاسخ‌گویی؛ هر خط «عنوان: ساعت».</summary>
    string SupportHours = "",
    /// <summary>هزینهٔ نصبِ نسخهٔ لوکال روشن است؟ (دورِ ۵۶)</summary>
    bool InstallationFeeEnabled = false,
    /// <summary>مبلغِ هزینهٔ نصب به تومان.</summary>
    decimal InstallationFeeToman = 0);

public sealed class SiteSettingsInput
{
    [Required] [MaxLength(160)] public string SiteName { get; set; } = "";
    [EmailAddress] [MaxLength(256)] public string SupportEmail { get; set; } = "";
    [EmailAddress] [MaxLength(256)] public string SalesEmail { get; set; } = "";
    [MaxLength(32)] public string SupportPhone { get; set; } = "";
    [MaxLength(240)] public string HeroHeadline { get; set; } = "";
    [MaxLength(600)] public string HeroSubheading { get; set; } = "";

    [Range(0, 10000, ErrorMessage = "نرخِ مالیات باید بین ۰ و ۱۰۰ درصد باشد.")]
    public int TaxRateBps { get; set; } = 900;

    [Range(0, 365)] public int TrialDays { get; set; } = 14;
    public bool MaintenanceMode { get; set; }
    [MaxLength(400)] public string? Announcement { get; set; }

    /// <summary>نشانیِ لوگو؛ با «حذف» در پنل، تهی می‌شود و لوگویِ پیش‌فرض برمی‌گردد.</summary>
    [MaxLength(400)] public string? LogoUrl { get; set; }

    /// <summary>ساعت‌هایِ پاسخ‌گویی؛ هر خط «عنوان: ساعت».</summary>
    [MaxLength(600)] public string SupportHours { get; set; } = "";

    /* -------------------- هزینهٔ نصبِ نسخهٔ لوکال (دورِ ۵۶) -------------------- */

    /// <summary>کلیدِ فعال/غیرفعالِ هزینهٔ نصب؛ خاموش یعنی هیچ فاکتوری آن را نمی‌گیرد.</summary>
    public bool InstallationFeeEnabled { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99",
        ErrorMessage = "هزینهٔ نصب باید بینِ صفر و ۱۰^۱۶ تومان باشد.")]
    public decimal InstallationFeeToman { get; set; }
}

/* ============================== داشبورد ============================== */

public sealed record RevenuePointViewModel(string Label, decimal TotalToman);

public sealed record TopProductViewModel(
    Guid ProductId, string Name, string Slug, int UnitsSold, decimal RevenueToman, string AccentColor);

/// <summary>خلاصهٔ پنلِ مدیر — <c>GET /api/admin/overview</c>.</summary>
public sealed record AdminOverviewViewModel(
    int TotalProducts, int TotalCustomers, int OpenTickets, int PendingReviews,
    int ActiveLicenses, int ExpiringLicenses,
    decimal RevenueThisMonthToman, decimal RevenueLastMonthToman,
    IReadOnlyList<RevenuePointViewModel> RevenueSeries,
    IReadOnlyList<TopProductViewModel> TopProducts,
    IReadOnlyList<OrderViewModel> RecentOrders,
    IReadOnlyList<TicketViewModel> RecentTickets);

/// <summary>خلاصهٔ پورتالِ مشتری — <c>GET /api/account/overview</c>.</summary>
public sealed record CustomerOverviewViewModel(
    int OrderCount, int ActiveLicenses, int ExpiringLicenses, int OpenTickets,
    decimal TotalSpentToman, int AvailableDownloads, decimal OutstandingInvoicesToman,
    IReadOnlyList<OrderViewModel> RecentOrders,
    IReadOnlyList<LicenseViewModel> ExpiringLicensesList,
    IReadOnlyList<RevenuePointViewModel> SpendSeries);
