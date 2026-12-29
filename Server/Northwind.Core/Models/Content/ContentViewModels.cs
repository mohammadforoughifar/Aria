using System.ComponentModel.DataAnnotations;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Support;
using Northwind.Data.Enums;
using Northwind.Core.Validation;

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
    bool InstallationFeeEnabled = false,
    decimal InstallationFeeToman = 0,
    /// <summary>نشانیِ دفترِ شرکت؛ مستقل از داده‌هایِ نمونه و فهرستِ نمایندگی‌ها.</summary>
    string OfficeAddress = "",
    /// <summary>نشانیِ تصویرِ نقشهٔ دفتر (زیرِ /files).</summary>
    string? OfficeMapUrl = null,
    /// <summary>محتوایِ کاملِ صفحهٔ «دربارهٔ ما»؛ تهی یعنی محتوایِ پیش‌فرض.</summary>
    AboutPageViewModel? About = null,
    /// <summary>فهرستِ نمایندگی‌ها برای صفحهٔ «نمایندگی‌ها»؛ تهی یعنی فهرستِ پیش‌فرض.</summary>
    IReadOnlyList<AgencyViewModel>? Agencies = null, SocialLinksViewModel? SocialLinks = null, string? SiteRules = null);

/// <summary>نشانی‌های اختیاری شبکه‌های اجتماعی؛ فقط لینک کامل HTTP یا HTTPS.</summary>
public sealed record SocialLinksViewModel(string Instagram = "", string Telegram = "", string WhatsApp = "", string LinkedIn = "", string YouTube = "", string Aparat = "", string X = "");

public sealed class SocialLinksInput : IValidatableObject
{
    [MaxLength(500)] public string? Instagram { get; set; }
    [MaxLength(500)] public string? Telegram { get; set; }
    [MaxLength(500)] public string? WhatsApp { get; set; }
    [MaxLength(500)] public string? LinkedIn { get; set; }
    [MaxLength(500)] public string? YouTube { get; set; }
    [MaxLength(500)] public string? Aparat { get; set; }
    [MaxLength(500)] public string? X { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        foreach (var (name, value) in new[] { (nameof(Instagram), Instagram), (nameof(Telegram), Telegram),
            (nameof(WhatsApp), WhatsApp), (nameof(LinkedIn), LinkedIn), (nameof(YouTube), YouTube),
            (nameof(Aparat), Aparat), (nameof(X), X) })
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
                string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
                yield return new ValidationResult("نشانی شبکه اجتماعی باید یک لینک کامل http یا https باشد.", new[] { name });
        }
    }
}

/* ======================== محتوایِ صفحهٔ دربارهٔ ما ======================== */

public sealed record AboutStatViewModel(
    string Value, string Label, string Icon, string Hint, string Tone);

public sealed record AboutPrincipleViewModel(string Icon, string Title, string Text);

public sealed record AboutMilestoneViewModel(string Year, string Title, string Text);

/// <summary>
/// همهٔ متن‌ها و فهرست‌هایِ صفحهٔ «دربارهٔ ما». این شیء به‌صورتِ JSON در
/// همان رکوردِ تکیِ SiteSettings نگه داشته می‌شود تا مدیر بتواند کلِ صفحه را
/// از بخشِ تنظیماتِ سایت ویرایش کند، بدونِ آنکه برای هر بخش جدولِ جدا لازم باشد.
/// </summary>
public sealed record AboutPageViewModel(
    string HeroEyebrow, string HeroEyebrowAccent,
    string HeroTitle, string HeroTitleAccent, string HeroSubtitle,
    string StoryEyebrow, string StoryTitle, string StoryBody,
    IReadOnlyList<AboutStatViewModel> Stats,
    string PrinciplesEyebrow, string PrinciplesTitle,
    IReadOnlyList<AboutPrincipleViewModel> Principles,
    string TimelineEyebrow, string TimelineTitle,
    IReadOnlyList<AboutMilestoneViewModel> Milestones,
    string CtaTitle, string CtaSubtitle);

/* ============================ نمایندگی‌ها ============================ */

/// <summary>
/// یک نمایندگی در صفحهٔ «نمایندگی‌ها». فهرست کامل به‌صورت JSON در همان
/// رکورد تکی SiteSettings نگه داشته می‌شود تا مدیر همه را از تنظیمات سایت
/// ویرایش کند، بدون جدول جدا و بدون تغییر کد.
/// </summary>
public sealed record AgencyViewModel(
    string City, string Name, string Manager, string Phone, string Email,
    string Address, IReadOnlyList<string> Services, bool IsActive = true);

public sealed class SiteSettingsInput
{
    [Required] [MaxLength(160)] public string SiteName { get; set; } = "";
    /* خالی‌گذاشتنِ ایمیل‌ها مجاز است (فیلد اختیاری)؛ اگر چیزی نوشته شد، باید
       ایمیلِ معتبر باشد. EmailAddressAttribute رشتهٔ تهی را نامعتبر می‌دانست و
       ذخیرهٔ تنظیمات را با ۴۰۰ِ بی‌توضیح می‌شکست. */
    [OptionalEmail] [MaxLength(256)] public string SupportEmail { get; set; } = "";
    [OptionalEmail] [MaxLength(256)] public string SalesEmail { get; set; } = "";
    [MaxLength(32)] public string SupportPhone { get; set; } = "";
    [MaxLength(240)] public string HeroHeadline { get; set; } = "";
    [MaxLength(600)] public string HeroSubheading { get; set; } = "";

    [Range(0, 10000, ErrorMessage = "نرخِ مالیات باید بین ۰ و ۱۰۰ درصد باشد.")]
    public int TaxRateBps { get; set; } = 1000;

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

    /// <summary>
    /// محتوایِ صفحهٔ «دربارهٔ ما». تهی بودن یعنی کلاینتِ قدیمی این بخش را
    /// نفرستاده و مقدارِ قبلی نباید پاک شود.
    /// </summary>
    public AboutPageInput? About { get; set; }

    /// <summary>
    /// فهرستِ نمایندگی‌ها. تهی بودن یعنی کلاینتِ قدیمی این بخش را نفرستاده و
    /// مقدارِ قبلی نباید پاک شود؛ فهرستِ خالیِ عمدی یعنی «نماینده‌ای نیست».
    /// </summary>
    public List<AgencyInput>? Agencies { get; set; }

    /// <summary>نشانیِ دفترِ شرکت، همان‌طور که مدیر در تنظیماتِ سایت وارد می‌کند.</summary>
    [MaxLength(600)] public string OfficeAddress { get; set; } = "";

    /// <summary>نشانیِ تصویرِ نقشهٔ بارگذاری‌شده.</summary>
    [MaxLength(400)] public string? OfficeMapUrl { get; set; }

    // null means omitted by an older client; empty explicitly clears the published text.
    [MaxLength(30000)] public string? SiteRules { get; set; }

    // null means omitted by an older client; an object with empty fields clears links.
    public SocialLinksInput? SocialLinks { get; set; }
}

/// <summary>ورودیِ محتوایِ صفحهٔ دربارهٔ ما؛ اعتبارسنجی رویِ خودِ بخش‌هاست.</summary>
public sealed class AboutPageInput
{
    [MaxLength(160)] public string HeroEyebrow { get; set; } = "";
    [MaxLength(80)] public string HeroEyebrowAccent { get; set; } = "";
    [MaxLength(240)] public string HeroTitle { get; set; } = "";
    [MaxLength(120)] public string HeroTitleAccent { get; set; } = "";
    [MaxLength(1000)] public string HeroSubtitle { get; set; } = "";

    [MaxLength(120)] public string StoryEyebrow { get; set; } = "";
    [MaxLength(240)] public string StoryTitle { get; set; } = "";
    [MaxLength(6000)] public string StoryBody { get; set; } = "";

    public List<AboutStatInput> Stats { get; set; } = new();

    [MaxLength(120)] public string PrinciplesEyebrow { get; set; } = "";
    [MaxLength(240)] public string PrinciplesTitle { get; set; } = "";
    public List<AboutPrincipleInput> Principles { get; set; } = new();

    [MaxLength(120)] public string TimelineEyebrow { get; set; } = "";
    [MaxLength(240)] public string TimelineTitle { get; set; } = "";
    public List<AboutMilestoneInput> Milestones { get; set; } = new();

    [MaxLength(240)] public string CtaTitle { get; set; } = "";
    [MaxLength(600)] public string CtaSubtitle { get; set; } = "";
}

public sealed class AboutStatInput
{
    [MaxLength(80)] public string Value { get; set; } = "";
    [MaxLength(120)] public string Label { get; set; } = "";
    [MaxLength(40)] public string Icon { get; set; } = "";
    [MaxLength(160)] public string Hint { get; set; } = "";
    [MaxLength(20)] public string Tone { get; set; } = "brand";
}

public sealed class AboutPrincipleInput
{
    [MaxLength(40)] public string Icon { get; set; } = "";
    [MaxLength(160)] public string Title { get; set; } = "";
    [MaxLength(1000)] public string Text { get; set; } = "";
}

public sealed class AboutMilestoneInput
{
    [MaxLength(40)] public string Year { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(1000)] public string Text { get; set; } = "";
}

/// <summary>ورودیِ یک نمایندگی؛ اعتبارسنجی نهایی در AgenciesContentCodec انجام می‌شود.</summary>
public sealed class AgencyInput
{
    [MaxLength(120)] public string City { get; set; } = "";
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(160)] public string Manager { get; set; } = "";
    [MaxLength(64)] public string Phone { get; set; } = "";
    [MaxLength(256)] public string Email { get; set; } = "";
    [MaxLength(500)] public string Address { get; set; } = "";
    public List<string> Services { get; set; } = new();
    public bool IsActive { get; set; } = true;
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