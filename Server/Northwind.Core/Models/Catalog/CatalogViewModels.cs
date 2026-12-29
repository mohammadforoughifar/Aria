using System.ComponentModel.DataAnnotations;
using Northwind.Core.Models.Common;
using Northwind.Data.Enums;

namespace Northwind.Core.Models.Catalog;

/* ============================== دسته‌ها ============================== */

/// <summary>
/// دستهٔ محصولات = «خانوادهٔ ماژول‌ها» (مثلاً مالی و حسابداری). قیمت‌گذاریِ
/// امکاناتِ جانبی (کاربرِ اضافه، شرکتِ اضافه، نسخهٔ موبایل) رویِ خودِ دسته
/// تعریف می‌شود و هنگامِ خرید به قیمتِ پایهٔ هر ماژول اضافه می‌گردد.
/// </summary>
public sealed record CategoryViewModel(
    Guid Id, string Name, string Slug, string? Description, string Icon, int ProductCount,
    CategoryPricingViewModel Pricing);

/// <summary>قیمت‌هایِ امکاناتِ جانبیِ یک دسته — همان چیزی که مدیر در پنل تنظیم می‌کند.</summary>
public sealed record CategoryPricingViewModel(
    decimal PricePerUserToman,
    decimal PricePerExtraCompanyToman,
    /// <summary>قیمتِ نسخهٔ اندروید.</summary>
    decimal PriceAndroidToman,
    /// <summary>قیمتِ نسخهٔ iOS.</summary>
    decimal PriceIosToman,
    int UsersIncluded,
    int CompaniesIncluded,
    int MaxUsers,
    int MaxExtraCompanies,
    bool AllowMultiCompany,
    bool AllowMobileAddons,
    decimal? PackageWebPriceToman = null,
    decimal? PackageAndroidPriceToman = null,
    decimal? PackageIosPriceToman = null,
    decimal? CloudWebPriceToman = null,
    decimal? CloudAndroidPriceToman = null,
    decimal? CloudIosPriceToman = null,
    int LocalDefaultPlatform = 1,
    int CloudDefaultPlatform = 1);

/// <summary>بدنهٔ ساخت/ویرایشِ دسته — <c>POST /api/categories</c>، <c>PUT /api/categories/{id}</c>.</summary>
public sealed class CategoryInput
{
    [Required(ErrorMessage = "نامِ دسته لازم است.")]
    [MaxLength(120, ErrorMessage = "نامِ دسته حداکثر ۱۲۰ نویسه است.")]
    public string Name { get; set; } = "";

    [MaxLength(140)]
    public string Slug { get; set; } = "";

    [MaxLength(600)]
    public string? Description { get; set; }

    [MaxLength(400, ErrorMessage = "نشانی یا کلیدِ آیکون حداکثر ۴۰۰ نویسه است.")]
    public string Icon { get; set; } = "automation";

    /// <summary>
    /// ترتیبِ نمایش. <c>null</c> یعنی «دست نزن» — کلاینتی که این فیلد را
    /// نمی‌فرستد نباید ترتیبِ دسته را صفر کند.
    /// </summary>
    public int? SortOrder { get; set; }

    // Null means an older client did not send package configuration.
    public bool? PackagePricingConfigured { get; set; }
    [Range(typeof(decimal), "0", "10000000000")]
    public decimal? PackageWebPriceToman { get; set; }
    [Range(typeof(decimal), "0", "10000000000")]
    public decimal? PackageAndroidPriceToman { get; set; }
    [Range(typeof(decimal), "0", "10000000000")]
    public decimal? PackageIosPriceToman { get; set; }
    [Range(typeof(decimal), "0", "10000000000")]
    public decimal? CloudWebPriceToman { get; set; }
    [Range(typeof(decimal), "0", "10000000000")]
    public decimal? CloudAndroidPriceToman { get; set; }
    [Range(typeof(decimal), "0", "10000000000")]
    public decimal? CloudIosPriceToman { get; set; }
    // Default platform per delivery type (1, 2 or 4); null keeps the stored value.
    public int? LocalDefaultPlatform { get; set; }
    public int? CloudDefaultPlatform { get; set; }

    /* ---------------- قیمت‌گذاریِ امکاناتِ جانبی (پنلِ مدیر) ---------------- */

    /// <summary>قیمتِ هر کاربرِ اضافه بر کاربرانِ شاملِ قیمتِ پایه.</summary>
    [Range(0, 10_000_000_000, ErrorMessage = "قیمتِ هر کاربر باید بین ۰ و ۱۰ میلیارد تومان باشد.")]
    public decimal PricePerUserToman { get; set; }

    /// <summary>قیمتِ هر شرکتِ اضافه.</summary>
    [Range(0, 10_000_000_000, ErrorMessage = "قیمتِ هر شرکتِ اضافه باید بین ۰ و ۱۰ میلیارد تومان باشد.")]
    public decimal PricePerExtraCompanyToman { get; set; }

    /// <summary>قیمتِ نسخهٔ اندروید (دورِ ۶۲: جدا از iOS).</summary>
    [Range(0, 10_000_000_000, ErrorMessage = "قیمتِ نسخهٔ اندروید باید بین ۰ و ۱۰ میلیارد تومان باشد.")]
    public decimal PriceAndroidToman { get; set; }

    /// <summary>قیمتِ نسخهٔ iOS (دورِ ۶۲: جدا از اندروید).</summary>
    [Range(0, 10_000_000_000, ErrorMessage = "قیمتِ نسخهٔ iOS باید بین ۰ و ۱۰ میلیارد تومان باشد.")]
    public decimal PriceIosToman { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "تعداد کاربر شامل قیمت پایه باید حداقل ۱ باشد.")]
    public int UsersIncluded { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "تعدادِ شرکتِ شاملِ قیمتِ پایه بین ۱ و ۱۰۰ است.")]
    public int CompaniesIncluded { get; set; } = 1;

    [Range(1, int.MaxValue, ErrorMessage = "مقدار قدیمی سقف کاربر نامعتبر است.")]
    public int MaxUsers { get; set; } = 50;

    [Range(0, 100, ErrorMessage = "سقفِ شرکتِ اضافه بین ۰ و ۱۰۰ است.")]
    public int MaxExtraCompanies { get; set; } = 10;

    public bool AllowMultiCompany { get; set; } = true;
    public bool AllowMobileAddons { get; set; } = true;
}

/* ============================== محصولات ============================== */

/// <summary>سطرِ فهرست — سبک، برایِ صفحهٔ کاتالوگ.</summary>
public sealed record ProductListItemViewModel(
    Guid Id, string Slug, string Name, string Tagline, ProductType Type,
    string Platform, string Version, decimal BasePriceToman, decimal RatingAvg, int RatingCount,
    int Popularity, string? HeroImage, string AccentColor, bool IsFeatured, bool IsActive,
    DateTime CreatedAt, string? CategoryName, string? CategorySlug, int PlanCount,
    string? CategoryIcon = null,
    // تخفیفِ کمپین رویِ قیمتِ پایه — صفر یعنی کمپینی رویِ این محصول نیست.
    int DiscountPercent = 0, decimal FinalPriceToman = 0,
    string? CampaignTitle = null, DateTime? CampaignEndsAt = null,
    // سکوهایِ محصول (دورِ ۶۲) — صفحهٔ نرم‌افزارها فقط سکوهایِ موجود را نشان می‌دهد
    IReadOnlyList<string>? Platforms = null,
    decimal CloudBasePriceToman = 0);

/// <summary>صفحهٔ جزئیات — همه‌چیز، بدونِ درخواستِ دوم.</summary>
public sealed record ProductDetailViewModel(
    Guid Id, string Slug, string Name, string Tagline, string Description,
    ProductType Type, Audience Audience, string Platform, string Version, decimal BasePriceToman,
    decimal RatingAvg, int RatingCount, int Popularity, string AccentColor,
    string? HeroImage, bool IsActive, bool IsFeatured, int TrialDays, DateTime CreatedAt,
    Guid CategoryId, string CategoryName, string CategorySlug,
    IReadOnlyList<string> Features, IReadOnlyList<string> SystemRequirements,
    IReadOnlyList<string> Gallery, string? DemoVideoUrl,
    IReadOnlyList<PlanViewModel> Plans,
    IReadOnlyList<ProductVersionViewModel> Versions,
    IReadOnlyList<ReviewViewModel> Reviews,
    string? CategoryIcon = null,
    // تخفیفِ کمپین رویِ قیمتِ پایه و هر طرح
    int DiscountPercent = 0, decimal FinalPriceToman = 0,
    string? CampaignTitle = null, DateTime? CampaignEndsAt = null,
    /// <summary>پکِ سازمانی است؟ (دستهٔ bundles)</summary>
    bool IsBundle = false,
    /// <summary>نحوهٔ تخفیفِ پک: <c>WholePack</c> یا <c>MemberModules</c>.</summary>
    string? BundleDiscountMode = null,
    /// <summary>
    /// سکوهایِ انتخابی به نامِ لاتین — مثلِ <c>["Windows","Web"]</c>. برایِ
    /// نمایشِ چیپ/آیکون در فروشگاه و پیش‌پرکردنِ فرمِ پنل (دورِ ۵۸).
    /// </summary>
    IReadOnlyList<string>? Platforms = null,
    /* -------------------------- فروشِ ابری (دورِ ۵۶) -------------------------- */
    /// <summary>این محصول به‌صورتِ اشتراکِ ابری هم فروخته می‌شود؟</summary>
    bool CloudEnabled = false,
    decimal CloudMonthlyPriceToman = 0,
    decimal CloudAnnualPriceToman = 0,
    decimal CloudBasePriceToman = 0);

public sealed class ProductInput
{
    [Required(ErrorMessage = "نامِ محصول لازم است.")]
    [MaxLength(160)]
    public string Name { get; set; } = "";

    [MaxLength(140)]
    public string Slug { get; set; } = "";

    [MaxLength(240)]
    public string Tagline { get; set; } = "";

    [Required(ErrorMessage = "توضیحات لازم است.")]
    public string Description { get; set; } = "";

    public ProductType Type { get; set; } = ProductType.Module;
    public Audience Audience { get; set; } = Audience.Both;

    /// <summary>
    /// سکوهایِ محصول — چند انتخابی (ویندوز / وب / اندروید / iOS). فهرستِ
    /// نام‌هایِ لاتین از پنل می‌آید، مثلِ <c>["Windows","Web"]</c>.
    /// </summary>
    public List<string> Platforms { get; set; } = new() { "Windows" };

    /// <summary>
    /// شکلِ قدیمیِ تک‌سکویی. اگر <see cref="Platforms"/> خالی باشد، همین متن
    /// تجزیه می‌شود (سازگاری با کلاینت‌هایِ قبلی).
    /// </summary>
    [MaxLength(40)] public string? Platform { get; set; }

    [MaxLength(32)] public string Version { get; set; } = "1.0.0";

    [Range(typeof(decimal), "0", "9999999999999999.99", ErrorMessage = "قیمت باید بینِ صفر و ۱۰^۱۶ تومان باشد.")]
    public decimal BasePriceToman { get; set; }

    [MaxLength(16)] public string AccentColor { get; set; } = "#1E3A8A";
    [MaxLength(400)] public string? HeroImage { get; set; }

    public bool IsFeatured { get; set; }
    public bool IsActive { get; set; } = true;

    [Range(0, 365)] public int TrialDays { get; set; } = 14;

    /* -------------------------- فروشِ ابری (دورِ ۵۶) --------------------------
       قیمت‌ها فقط از پنل می‌آیند؛ کلاینت هیچ عددی را تعیین نمی‌کند. اگر
       CloudEnabled خاموش باشد، گزینهٔ ابری در صفحهٔ محصول دیده نمی‌شود.       */
    public bool CloudEnabled { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99",
        ErrorMessage = "قیمتِ ابریِ ماهانه باید بینِ صفر و ۱۰^۱۶ تومان باشد.")]
    public decimal CloudMonthlyPriceToman { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99",
        ErrorMessage = "قیمتِ ابریِ سالانه باید بینِ صفر و ۱۰^۱۶ تومان باشد.")]
    public decimal CloudAnnualPriceToman { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99", ErrorMessage = "قیمتِ پایهٔ ابری باید بینِ صفر و ۱۰^۱۶ تومان باشد.")]
    public decimal CloudBasePriceToman { get; set; }
    public int Popularity { get; set; }

    public List<string> Features { get; set; } = new();
    public List<string> SystemRequirements { get; set; } = new();
    public List<string> Gallery { get; set; } = new();

    [MaxLength(400)] public string? DemoVideoUrl { get; set; }

    [Required(ErrorMessage = "دستهٔ محصول لازم است.")]
    public Guid CategoryId { get; set; }
}

/* ============================== طرح‌ها ============================== */

public sealed record PlanViewModel(
    Guid Id, string Name, PlanTier Tier, BillingType BillingType,
    decimal PriceToman, int Seats, string? Description, bool IsPopular, int LicenseMonths,
    /// <summary>قیمتِ نهاییِ این طرح پس از تخفیفِ کمپین (سرور حساب کرده — کلاینت ضرب نمی‌کند).</summary>
    decimal FinalPriceToman = 0, int DiscountPercent = 0);

/// <summary>طرحِ کامل با ویژگی‌ها — برایِ صفحهٔ مقایسه.</summary>
public sealed record PlanDetailViewModel(
    Guid Id, Guid ProductId, string Name, PlanTier Tier, BillingType BillingType,
    decimal PriceToman, int Seats, string? Description, bool IsPopular,
    int LicenseMonths, IReadOnlyList<string> Features);

public sealed class PlanInput
{
    [Required(ErrorMessage = "نامِ طرح لازم است.")]
    [MaxLength(120)]
    public string Name { get; set; } = "";

    public PlanTier Tier { get; set; } = PlanTier.SingleUser;
    public BillingType BillingType { get; set; } = BillingType.OneTime;

    [Range(typeof(decimal), "0", "9999999999999999.99", ErrorMessage = "قیمت باید بینِ صفر و ۱۰^۱۶ تومان باشد.")]
    public decimal PriceToman { get; set; }

    [Range(1, 10000)] public int Seats { get; set; } = 1;

    [MaxLength(600)] public string? Description { get; set; }

    public bool IsPopular { get; set; }

    [Range(0, 120)] public int LicenseMonths { get; set; } = 12;

    public List<string> Features { get; set; } = new();
    public int SortOrder { get; set; }
}

/* ============================== نسخه‌ها ============================== */

public sealed record ProductVersionViewModel(
    Guid Id, string Version, DateTime ReleasedAt, string Notes,
    string? InstallerUrl, int SizeMb, string Platform);

public sealed class ProductVersionInput
{
    [Required(ErrorMessage = "شمارهٔ نسخه لازم است.")]
    [MaxLength(32)]
    public string Version { get; set; } = "";

    public DateTime ReleasedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(4000)] public string Notes { get; set; } = "";
    [MaxLength(400)] public string? InstallerUrl { get; set; }
    [Range(0, 100000)] public int SizeMb { get; set; }
    [MaxLength(40)] public string Platform { get; set; } = "Windows";
}

/* ============================== دیدگاه‌ها ============================== */

public sealed record ReviewViewModel(
    Guid Id, Guid ProductId, string? ProductName, string AuthorName, string? AuthorCompany,
    int Rating, string Title, string Body, ReviewStatus Status, DateTime CreatedAt);

public sealed class ReviewInput
{
    [Required(ErrorMessage = "محصول لازم است.")]
    public Guid ProductId { get; set; }

    [Range(1, 5, ErrorMessage = "امتیاز باید بین ۱ تا ۵ باشد.")]
    public int Rating { get; set; } = 5;

    [Required(ErrorMessage = "عنوانِ دیدگاه لازم است.")]
    [MaxLength(200)]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "متنِ دیدگاه لازم است.")]
    [MaxLength(4000)]
    public string Body { get; set; } = "";
}

/// <summary>تغییرِ وضعیتِ دیدگاه توسطِ مدیر — <c>PATCH /api/admin/reviews/{id}/status</c>.</summary>
public sealed class ReviewStatusInput
{
    public ReviewStatus Status { get; set; } = ReviewStatus.Approved;
}
