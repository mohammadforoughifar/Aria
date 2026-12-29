// قراردادهای مشترک بین کلاینت و سرور.
// این تایپ‌ها همان چیزی هستند که API برمی‌گرداند و کلاینت مصرف می‌کند؛
// با System.Text.Json سریالایز می‌شوند و در دو سمت یکی‌اند.
// نکته: مبالغ همیشه به «تومانِ کامل» (عددِ صحیح) هستند و تبدیل به ریال/ارقام
// فارسی فقط در لایهٔ نمایش انجام می‌شود.

namespace Northwind.Client.Contracts;

public enum Role { Admin, Customer }
public enum ProductType { Module, DesktopApp, AddOn }
public enum PlanTier { SingleUser, MultiUser, Enterprise }
public enum BillingType { OneTime, Annual }
public enum OrderStatus { Pending, Paid, Processing, Completed, Refunded, Cancelled }
public enum PaymentStatus { Pending, Succeeded, Failed, Refunded }
public enum LicenseStatus { Active, Expired, Revoked }

/// <summary>نصبِ حضوری یا آنلاین (راه‌دوری).</summary>
public enum InstallationMethod { InPerson, Online }

/// <summary>چرخهٔ کارِ درخواستِ نصب، هم‌شماره با سرور.</summary>
public enum InstallationStatus { Pending, Scheduled, InProgress, Completed, Canceled }
public enum TicketStatus { Open, InProgress, WaitingCustomer, Resolved, Closed }
public enum TicketPriority { Low, Normal, High, Critical }
public enum ReviewStatus { Pending, Approved, Rejected }
public enum InvoiceStatus { Draft, Issued, Paid, Void }

public sealed record PagedMeta(int Page, int PageSize, int TotalCount, int TotalPages);
public sealed record Paged<T>(IReadOnlyList<T> Items, PagedMeta Meta)
{
    public static Paged<T> Empty(int pageSize = 12) => new(Array.Empty<T>(), new PagedMeta(1, pageSize, 0, 1));
}

/* ------------------------------- Identity ------------------------------- */

public sealed record UserDto(
    string Id, string Email, string FullName, Role Role,
    string? Company, string? Phone, string? Country,
    DateTime CreatedAt, DateTime? LastLoginAt,
    /// <summary>نشانیِ تصویرِ پروفایل؛ خالی = نمایشِ حروفِ اولِ نام.</summary>
    string? AvatarUrl = null, bool PhoneVerified = false);

/* ------------------------------- Catalog -------------------------------- */

/// <summary>قیمت‌هایِ امکاناتِ جانبیِ یک دسته — همان چیزی که مدیر در پنل می‌گذارد.</summary>
public sealed record CategoryPricingDto(
    decimal PricePerUserToman, decimal PricePerExtraCompanyToman,
    /// <summary>قیمتِ نسخهٔ اندروید (دورِ ۶۲: جدا از iOS).</summary>
    decimal PriceAndroidToman,
    /// <summary>قیمتِ نسخهٔ iOS.</summary>
    decimal PriceIosToman,
    int UsersIncluded, int CompaniesIncluded, int MaxUsers, int MaxExtraCompanies,
    bool AllowMultiCompany, bool AllowMobileAddons,
    decimal? PackageWebPriceToman = null, decimal? PackageAndroidPriceToman = null, decimal? PackageIosPriceToman = null,
    decimal? CloudWebPriceToman = null, decimal? CloudAndroidPriceToman = null, decimal? CloudIosPriceToman = null,
    int LocalDefaultPlatform = 1, int CloudDefaultPlatform = 1)
{
    public static readonly CategoryPricingDto Free = new(0, 0, 0, 0, 1, 1, 50, 10, true, true);
}

/// <summary>دستهٔ ماژول‌ها با قیمت‌گذاریِ امکاناتِ جانبی.</summary>
public sealed record CategoryDto(
    string Id, string Name, string Slug, string? Description, string Icon, int ProductCount,
    CategoryPricingDto? Pricing = null);

public sealed record PlanDto(
    string Id, string Name, PlanTier Tier, BillingType BillingType,
    decimal PriceToman, int Seats, string? Description, bool IsPopular,
    int LicenseMonths = 12,
    /// <summary>قیمتِ نهاییِ این طرح پس از تخفیفِ کمپین (سرور حساب کرده).</summary>
    decimal FinalPriceToman = 0, int DiscountPercent = 0);

public sealed record ProductVersionDto(
    string Id, string Version, DateTime ReleasedAt, string Notes,
    string? InstallerUrl, int SizeMb, string Platform);

public sealed record ReviewDto(
    string Id, string ProductId, string? ProductName, string AuthorName, string? AuthorCompany,
    int Rating, string Title, string Body, ReviewStatus Status, DateTime CreatedAt);

public sealed record ProductListItemDto(
    string Id, string Slug, string Name, string Tagline, ProductType Type,
    string Platform, string Version, decimal BasePriceToman, decimal RatingAvg, int RatingCount,
    int Popularity, string? HeroImage, string AccentColor, bool IsFeatured, bool IsActive,
    DateTime CreatedAt, string? CategoryName, string? CategorySlug, int PlanCount,
    string? CategoryIcon = null,
    // تخفیفِ کمپین (مناسبت) رویِ قیمتِ پایه — صفر یعنی کمپینی رویِ این محصول نیست
    int DiscountPercent = 0, decimal FinalPriceToman = 0,
    string? CampaignTitle = null, DateTime? CampaignEndsAt = null,
    // سکوهایِ محصول («Windows»، «Web»، «Android»، «Ios») — دورِ ۶۲
    IReadOnlyList<string>? Platforms = null,
    decimal CloudBasePriceToman = 0);

public sealed record ProductDetailDto(
    string Id, string Slug, string Name, string Tagline, string Description,
    ProductType Type, Audience Audience, string Platform, string Version, decimal BasePriceToman,
    decimal RatingAvg, int RatingCount, int Popularity, string AccentColor,
    string? HeroImage, bool IsActive,
    bool IsFeatured, int TrialDays, DateTime CreatedAt,
    string CategoryId, string CategoryName, string CategorySlug,
    IReadOnlyList<string> Features, IReadOnlyList<string> SystemRequirements,
    IReadOnlyList<string> Gallery, string? DemoVideoUrl,
    IReadOnlyList<PlanDto> Plans, IReadOnlyList<ProductVersionDto> Versions,
    IReadOnlyList<ReviewDto> Reviews,
    string? CategoryIcon = null,
    int DiscountPercent = 0, decimal FinalPriceToman = 0,
    string? CampaignTitle = null, DateTime? CampaignEndsAt = null,
    bool IsBundle = false, string? BundleDiscountMode = null,
    /* -------------------------- فروشِ ابری (دورِ ۵۶) -------------------------- */
    bool CloudEnabled = false,
    decimal CloudMonthlyPriceToman = 0,
    decimal CloudAnnualPriceToman = 0,
    /// <summary>
    /// سکوهایِ محصول به نامِ لاتین، مثلِ <c>["Windows","Web"]</c>. یک محصول
    /// می‌تواند چند سکو داشته باشد (دورِ ۵۸).
    /// </summary>
    IReadOnlyList<string>? Platforms = null,
    decimal CloudBasePriceToman = 0)
{
    /// <summary>آیا این محصول گزینهٔ ابریِ قابلِ خرید دارد؟</summary>
    public bool HasCloudOption => CloudEnabled
        && (CloudMonthlyPriceToman > 0 || CloudAnnualPriceToman > 0);
}

/* ------------------------------- Commerce ------------------------------- */

public sealed record CartItemDto(
    string Id, string PlanId, int Quantity, string ProductId, string ProductName,
    string ProductSlug, string PlanName, PlanTier Tier, BillingType BillingType,
    string AccentColor, decimal UnitPriceToman, decimal LineTotalToman,
    int Users = 1, int ExtraCompanies = 0, bool IncludeAndroid = false, bool IncludeIos = false,
    string? ConfigurationSummary = null,
    string? CategoryIcon = null, string? CategorySlug = null, string? CategoryName = null,
    decimal BaseUnitPriceToman = 0, decimal LineBaseTotalToman = 0,
    int DiscountPercent = 0, decimal LineDiscountToman = 0,
    string? CampaignTitle = null, DateTime? CampaignEndsAt = null,
    int CloudMonths = 0, string? CloudLabel = null,
    IReadOnlyList<string>? Platforms = null,
    // ریزِ قیمتِ همین ردیف (دورِ ۶۳) — پیش از تخفیفِ کمپین
    decimal BaseToman = 0, decimal UsersToman = 0, decimal CompaniesToman = 0,
    decimal AndroidToman = 0, decimal IosToman = 0,
    int IncludedUsers = 1, string PricingOrigin = "Legacy", bool RequiresReconfiguration = false);

/// <summary>
/// سبد. Subtotal جمعِ قیمت‌هایِ پیش از تخفیف است؛ CampaignDiscountToman تخفیفِ
/// کمپین‌هایِ مناسبتی؛ DiscountToman تخفیفِ کد (رویِ باقی‌ماندهٔ پس از کمپین).
/// </summary>
public sealed record CategoryCapacityChargeDto(string CategoryId, string CategoryName,
    int IncludedUsers, int PreviousCapacity, int ResultingCapacity, int AdditionalUsers,
    decimal PricePerUserToman, decimal AmountToman, bool RequiresReview);

public sealed record CartCategoryUpgradeDto(string Id, string CategoryId, string CategoryName, int RequestedUsers, bool RequiresReconfiguration);

public sealed record PackageCartProductDto(string Id, string Name);
public sealed record PackagePlatformPriceDto(int Platform, decimal AmountToman, bool AlreadyPurchased);
public sealed record PackageProductPriceDto(string ProductId, string Name, decimal AmountToman, bool AlreadyPurchased);
public sealed record PackageAddonPriceDto(string Key, int Included, int Previous, int Requested, int Resulting, int Additional, decimal RateToman, decimal AmountToman);
public sealed record PackageCartQuoteDto(bool OwnershipUnknown, IReadOnlyList<PackagePlatformPriceDto> Platforms,
    IReadOnlyList<PackageProductPriceDto> Products, IReadOnlyList<PackageAddonPriceDto> Addons,
    decimal PlatformTotalToman, decimal ProductTotalToman, decimal AddonTotalToman, decimal SubtotalToman);
public sealed record PackageCartSelectionDto(string Id, string CategoryId, string CategoryName, int Platforms,
    int Users, int Companies, IReadOnlyList<PackageCartProductDto> Products, bool RequiresReconfiguration, bool HasCategoryConflict,
    PackageCartQuoteDto? Quote = null, string? QuoteError = null, int DeliveryType = 1);

public sealed record CartDto(
    string Id, IReadOnlyList<CartItemDto> Items, int ItemCount,
    decimal SubtotalToman, decimal DiscountToman, decimal TaxToman, decimal TotalToman,
    string? DiscountCode, string Currency,
    decimal CampaignDiscountToman = 0, string? CampaignTitle = null,
    decimal InstallationFeeToman = 0,
    IReadOnlyList<CategoryCapacityChargeDto>? CategoryCapacities = null,
    IReadOnlyList<CartCategoryUpgradeDto>? CapacityUpgrades = null,
    IReadOnlyList<PackageCartSelectionDto>? Packages = null);

public sealed record OrderItemDto(
    string Id, string ProductId, string PlanId, string ProductName, string PlanName,
    BillingType BillingType, decimal UnitPriceToman, int Quantity, decimal LineTotalToman,
    int Users = 1, int ExtraCompanies = 0, bool IncludeAndroid = false, bool IncludeIos = false,
    string? Configuration = null,
    decimal UnitPriceBeforeDiscountToman = 0, int DiscountPercent = 0,
    decimal DiscountToman = 0, string? CampaignTitle = null,
    int CloudMonths = 0);

public sealed record OrderDto(
    string Id, string OrderNumber, string UserId, string? CustomerName, string? CustomerEmail,
    string? CustomerCompany, OrderStatus Status, decimal SubtotalToman, decimal DiscountToman,
    decimal TaxToman, decimal TotalToman, string Currency, string? DiscountCode, DateTime PlacedAt,
    string? BillingName, string? BillingCompany, string? BillingEmail, string? BillingCountry,
    string? Notes, IReadOnlyList<OrderItemDto> Items, PaymentDto? Payment, InvoiceDto? Invoice,
    decimal CampaignDiscountToman = 0, decimal InstallationFeeToman = 0,
    IReadOnlyList<CategoryCapacityChargeDto>? CategoryCapacities = null);

public sealed record PaymentDto(
    string Id, string OrderId, string Provider, string Method, decimal AmountToman,
    PaymentStatus Status, string? TransactionRef, DateTime? PaidAt);

public sealed record InvoiceDto(
    string Id, string InvoiceNumber, string OrderId, InvoiceStatus Status,
    DateTime IssuedAt, DateTime? DueAt, decimal TotalToman, decimal TaxToman, OrderDto? Order);

public sealed record LicenseDto(
    string Id, string LicenseKey, string UserId, string? UserName, string? UserEmail,
    string ProductId, string ProductName, string ProductSlug, string? PlanName,
    int Seats, int ActivationsUsed, LicenseStatus Status, DateTime IssuedAt, DateTime? ExpiresAt);

public sealed record DownloadDto(
    string Id, string ProductId, string ProductName, string ProductSlug, string? VersionId,
    string Version, string Kind, string FileName, int SizeMb, DateTime DownloadedAt, bool RequiresLicense,
    string? UserId = null);

public sealed record AvailableVersionDto(
    string Id, string Version, DateTime ReleasedAt, string Platform, int SizeMb,
    string FileName, string? InstallerUrl, string Notes);

public sealed record AvailableDownloadDto(
    string ProductId, string ProductName, string ProductSlug, string AccentColor,
    bool Licensed, IReadOnlyList<AvailableVersionDto> Versions);

public sealed record DiscountCodeDto(
    string Id, string Code, string? Description, int PercentOff, int MaxRedemptions,
    int TimesRedeemed, DateTime? ExpiresAt, bool IsActive, DateTime CreatedAt);

/* --------------------------- کمپینِ تخفیف --------------------------- */

/// <summary>هدفِ کمپین: یا محصول یا دسته.</summary>
public sealed record CampaignTargetDto(
    string? ProductId, string? CategoryId, string Name, string? Slug, bool IsBundle);

/// <summary>کمپینِ تخفیفِ مناسبتی — <c>/api/v1/admin/campaigns</c>.</summary>
public sealed record CampaignDto(
    string Id, string Title, string? Occasion, int PercentOff, decimal? MaxDiscountPerUnitToman,
    DateTime StartsAt, DateTime EndsAt, bool IsActive, bool IncludesBundles, bool StackWithCodes,
    string? Note, DateTime CreatedAt, string Status,
    IReadOnlyList<CampaignTargetDto> Targets, IReadOnlyList<string> Conflicts)
{
    public bool IsRunning => Status == "active";
    public string StatusLabel => Status switch
    {
        "active" => "در حال اجرا",
        "scheduled" => "زمان‌بندی‌شده",
        "expired" => "پایان‌یافته",
        _ => "خاموش"
    };
}

/// <summary>بدنهٔ ساخت/ویرایشِ کمپین.</summary>
public sealed record CampaignInputDto(
    string Title, string? Occasion, int PercentOff, decimal? MaxDiscountPerUnitToman,
    DateTime StartsAt, DateTime EndsAt, bool IsActive, bool IncludesBundles, bool StackWithCodes,
    string? Note, IReadOnlyList<string> ProductIds, IReadOnlyList<string> CategoryIds);

/// <summary>کمپینِ فعال در ویترین — برایِ نوار/نشانِ مناسبتی.</summary>
public sealed record ActiveCampaignDto(
    string Id, string Title, string? Occasion, int PercentOff,
    DateTime StartsAt, DateTime EndsAt, bool IncludesBundles,
    IReadOnlyList<string> ProductIds, IReadOnlyList<string> CategoryIds,
    IReadOnlyList<string> CategorySlugs, string? TopProductSlug)
{
    /// <summary>پیوندِ «مشاهدهٔ تخفیف‌ها» — تک‌محصول ← صفحهٔ محصول، وگرنه فهرست.</summary>
    public string LinkUrl => !string.IsNullOrWhiteSpace(TopProductSlug)
        ? $"/products/{TopProductSlug}"
        : CategorySlugs.Count == 1 ? $"/catalog?cat={CategorySlugs[0]}" : "/catalog";
}

/* ----------------------- گزارشِ فروشِ کمپین‌ها ----------------------- */

public sealed record CampaignReportRowDto(
    string CampaignId, string Title, string? Occasion, int PercentOff,
    bool IsActive, DateTime StartsAt, DateTime EndsAt, string? SnapshotTitle,
    int OrderCount, int UnitCount, decimal GrossToman, decimal DiscountToman, decimal NetToman,
    DateTime? LastSaleAt, bool IsDeleted);

public sealed record CampaignReportDto(
    IReadOnlyList<CampaignReportRowDto> Rows,
    int CampaignCount, int OrderCount, int UnitCount,
    decimal GrossToman, decimal DiscountToman, decimal NetToman,
    DateTime? FirstSaleAt, DateTime? LastSaleAt, decimal NonCampaignNetToman);

/// <summary>ترکیبِ پکِ سازمانی + حالتِ تخفیفش.</summary>
public sealed record BundleModuleDto(string ProductId, string Name, string Slug, decimal PriceToman, int Quantity);

public sealed record BundleDto(string ProductId, string Mode, IReadOnlyList<BundleModuleDto> Items);

/* ------------------------------- Support -------------------------------- */

public sealed record TicketMessageDto(
    string Id, string TicketId, string AuthorName, bool IsStaff, string Body, DateTime CreatedAt);

public sealed record TicketDto(
    string Id, string Reference, string UserId, string? UserName, string? ProductName,
    string Subject, string Category, TicketPriority Priority, TicketStatus Status,
    string? Environment, DateTime CreatedAt, DateTime UpdatedAt, int MessageCount);

public sealed record TicketDetailDto(
    string Id, string Reference, string UserId, string? UserName, string? ProductId, string? ProductName,
    string Subject, string Category, TicketPriority Priority, TicketStatus Status,
    string? Environment, DateTime CreatedAt, DateTime UpdatedAt,
    IReadOnlyList<TicketMessageDto> Messages);

/* ------------------------------ Dashboard ------------------------------- */

public sealed record CustomerDto(
    string Id, string Email, string FullName, Role Role, string? Company, string? Phone,
    string? Country, DateTime CreatedAt, DateTime? LastLoginAt,
    int OrderCount, decimal TotalSpentToman, int LicenseCount,
    /// <summary>تصویرِ پروفایل؛ تهی = تصویرِ پیش‌فرضِ سایت.</summary>
    string? AvatarUrl = null);

/* ---------------------- محتوایِ صفحهٔ دربارهٔ ما ---------------------- */

public sealed record AboutStatDto(
    string Value, string Label, string Icon, string Hint, string Tone);

public sealed record AboutPrincipleDto(string Icon, string Title, string Text);

public sealed record AboutMilestoneDto(string Year, string Title, string Text);

/// <summary>محتوایِ قابلِ مدیریتِ صفحهٔ «دربارهٔ ما» در تنظیماتِ سایت.</summary>
public sealed record AboutPageDto(
    string HeroEyebrow, string HeroEyebrowAccent,
    string HeroTitle, string HeroTitleAccent, string HeroSubtitle,
    string StoryEyebrow, string StoryTitle, string StoryBody,
    IReadOnlyList<AboutStatDto> Stats,
    string PrinciplesEyebrow, string PrinciplesTitle,
    IReadOnlyList<AboutPrincipleDto> Principles,
    string TimelineEyebrow, string TimelineTitle,
    IReadOnlyList<AboutMilestoneDto> Milestones,
    string CtaTitle, string CtaSubtitle);

/* --------------------------- نمایندگی‌ها --------------------------- */

/// <summary>یک نمایندگی در صفحهٔ «نمایندگی‌ها»؛ از تنظیماتِ سایت خوانده می‌شود.</summary>
public sealed record AgencyDto(
    string City, string Name, string Manager, string Phone, string Email,
    string Address, IReadOnlyList<string> Services, bool IsActive = true);

public sealed record SocialLinksDto(string Instagram = "", string Telegram = "", string WhatsApp = "", string LinkedIn = "", string YouTube = "", string Aparat = "", string X = "");

public sealed record SiteSettingsDto(
    string SiteName, string SupportEmail, string SalesEmail, string SupportPhone,
    string HeroHeadline, string HeroSubheading, int TaxRateBps, int TrialDays,
    bool MaintenanceMode, string Announcement,
    /// <summary>نشانیِ لوگویِ بارگذاری‌شده (مثلِ <c>/files/…</c>)؛ تهی = لوگویِ پیش‌فرض.</summary>
    string? LogoUrl = null,
    /// <summary>ساعت‌هایِ پاسخ‌گویی؛ هر خط «عنوان: ساعت».</summary>
    string SupportHours = "",
    bool InstallationFeeEnabled = false,
    decimal InstallationFeeToman = 0,
    /// <summary>نشانیِ دفترِ شرکت؛ از تنظیماتِ سایت می‌آید، نه از داده‌هایِ نمونه.</summary>
    string OfficeAddress = "",
    /// <summary>نشانیِ تصویرِ نقشهٔ بارگذاری‌شده (زیرِ /files).</summary>
    string? OfficeMapUrl = null,
    /// <summary>محتوایِ صفحهٔ «دربارهٔ ما»؛ تهی یعنی محتوایِ پیش‌فرض.</summary>
    AboutPageDto? About = null,
    /// <summary>فهرستِ نمایندگی‌ها؛ تهی یعنی فهرستِ پیش‌فرض.</summary>
    IReadOnlyList<AgencyDto>? Agencies = null, SocialLinksDto? SocialLinks = null, string? SiteRules = null);

/// <summary>نوعِ تجربهٔ مشتری — همان مقادیرِ سمتِ سرور (رشته‌ای سریال می‌شود).</summary>
public enum TestimonialKind { Text, Audio, Video }

/// <summary>وضعیتِ بازبینی: تجربهٔ ارسالیِ مشتری تا تأییدِ مدیر «در انتظار» است.</summary>
public enum TestimonialStatus { Pending, Approved, Rejected }

/// <summary>
/// یک تجربهٔ مشتری: متن، فایلِ صوتی یا فایلِ ویدیویی. همه‌چیز از پنلِ مدیر
/// می‌آید؛ صفحهٔ اصلی هیچ محتوایِ سخت‌نویسی‌شده ندارد.
/// </summary>
public sealed record TestimonialDto(
    string Id, string AuthorName, string AuthorRole, string Company, string Quote, int Rating,
    TestimonialKind Kind = TestimonialKind.Text,
    string? MediaUrl = null,
    string? PosterUrl = null,
    int? DurationSeconds = null,
    int SortOrder = 0,
    bool IsPublished = true,
    TestimonialStatus Status = TestimonialStatus.Approved,
    string? UserId = null,
    string? AuthorEmail = null,
    DateTime? CreatedAt = null,
    string? AuthorAvatarUrl = null,
    /// <summary>محصولِ مرتبط؛ تهی = تجربهٔ عمومیِ صفحهٔ اصلی.</summary>
    string? ProductId = null,
    /// <summary>نامِ محصولِ مرتبط (برایِ پنلِ مدیر).</summary>
    string? ProductName = null)
{
    /// <summary>مدت به شکلِ «۲:۰۵» برایِ نمایش رویِ کارت.</summary>
    public string DurationLabel => DurationSeconds is > 0
        ? $"{DurationSeconds / 60}:{DurationSeconds % 60:00}"
        : "";
}

/// <summary>تجربه‌ای که مشتری از پنلِ خودش می‌فرستد (نام/شرکت از پروفایل).</summary>
public sealed record CustomerTestimonialInput(
    TestimonialKind Kind,
    string Quote,
    string? MediaUrl,
    string? PosterUrl,
    int? DurationSeconds);

/// <summary>ساختِ مشتری از پنلِ مدیر.</summary>
public sealed record NewCustomerInput(
    string FullName, string Email, string Password, string? Company, string? Phone);

/// <summary>ورودیِ فرمِ مدیر برایِ ساخت/ویرایشِ تجربهٔ مشتری.</summary>
public sealed record TestimonialInput(
    string? Id,
    TestimonialKind Kind,
    string AuthorName,
    string AuthorRole,
    string Company,
    string Quote,
    int Rating,
    string? MediaUrl,
    string? PosterUrl,
    int? DurationSeconds,
    int SortOrder,
    bool IsPublished,
    string? UserId = null,
    /// <summary>محصولِ مرتبط؛ با انتخابِ محصول، تجربه پایینِ صفحهٔ همان محصول هم می‌آید.</summary>
    string? ProductId = null);
public sealed record FaqDto(string Id, string Question, string Answer);

public sealed record RevenuePointDto(string Label, decimal TotalToman);
public sealed record TopProductDto(string ProductId, string Name, string Slug, int UnitsSold, decimal RevenueToman, string AccentColor);

/// <summary>وضعیتِ پایگاه‌دادهٔ سرور: کجا ذخیره می‌شود و هم‌اکنون چه چیزی در آن است.</summary>
public sealed record DatabaseStatusDto(
    string Provider, string? Location, long SizeBytes, bool Reachable,
    int Products, int Categories, int Users, int Orders, int Licenses, int Articles,
    string? ConnectionSource = null);

public sealed record AdminOverviewDto(
    int TotalProducts, int TotalCustomers, int OpenTickets, int PendingReviews,
    int ActiveLicenses, int ExpiringLicenses,
    decimal RevenueThisMonthToman, decimal RevenueLastMonthToman,
    IReadOnlyList<RevenuePointDto> RevenueSeries,
    IReadOnlyList<TopProductDto> TopProducts,
    IReadOnlyList<OrderDto> RecentOrders,
    IReadOnlyList<TicketDto> RecentTickets);

public sealed record CustomerOverviewDto(
    int OrderCount, int ActiveLicenses, int ExpiringLicenses, int OpenTickets,
    decimal TotalSpentToman, int AvailableDownloads, decimal OutstandingInvoicesToman,
    IReadOnlyList<OrderDto> RecentOrders,
    IReadOnlyList<LicenseDto> ExpiringLicensesList,
    IReadOnlyList<RevenuePointDto> SpendSeries);

/* ============================== نیازمندیِ جدید ============================== */

/// <summary>مخاطبِ محصول: سازمانی (B2B)، شخصی (B2C) یا هر دو.</summary>
public enum Audience { B2B, B2C, Both }

/// <summary>نوعِ حساب در ثبت‌نام: حقیقی یا حقوقی.</summary>
public enum AccountType { Individual, Organization }

public sealed record NotificationDto(
    string Id, string UserId, string Title, string? Body,
    string Kind, bool IsRead, DateTime CreatedAt, string? Link);

public sealed record ArticleDto(
    string Id, string Slug, string Title, string Excerpt, string Body,
    string? Category, bool IsPublished, DateTime PublishedAt, int ReadMinutes);

/// <summary>درخواستِ دمو / مشاورهٔ سازمانی.</summary>
public sealed record DemoRequestDto(
    string Id, string? ProductId, string? ProductName, string Name, string Email,
    string? Company, string? CompanySize, string? Phone, string? Message,
    DemoRequestStatus Status, DateTime CreatedAt, string? Topic = null);

public enum DemoRequestStatus { New, Contacted, Qualified, Closed }

/// <summary>پیامِ فرمِ تماس با ما.</summary>
public sealed record ContactMessageDto(
    string Id, string Name, string Email, string? Company, string Topic,
    string Message, bool IsRead, DateTime CreatedAt);

/// <summary>طرحِ قیمت با جزئیاتِ کامل برای صفحهٔ مقایسه.</summary>
public sealed record PlanDetailDto(
    string Id, string ProductId, string Name, PlanTier Tier, BillingType BillingType,
    decimal PriceToman, int Seats, string? Description, bool IsPopular,
    int LicenseMonths, IReadOnlyList<string> Features);

/// <summary>ورودیِ تسویه‌حساب با فیلدهای فاکتورِ رسمی.</summary>
public sealed record CheckoutDto(
    string SessionKey, string? DiscountCode, string PaymentMethod,
    string? CardName, string? CardNumber,
    string BillingName, string? BillingCompany, string BillingEmail, string? BillingCountry,
    string? VatId, string? Notes,
    AccountType AccountType, string? EconomicCode, string? NationalId, string? CompanyName);

/// <summary>ورودیِ ایجادِ تیکتِ پشتیبانی.</summary>
public sealed record NewTicketInput(string? ProductId, string Subject, string Category,
    TicketPriority Priority, string? Environment, string Message);

/// <summary>ورودیِ ثبتِ دیدگاه روی محصول.</summary>
public sealed record NewReviewInput(string ProductId, int Rating, string Title, string Body);

/// <summary>ورودیِ ساخت/ویرایشِ مقالهٔ وبلاگ.</summary>
public sealed record ArticleInput(
    string? Id, string Title, string Slug, string Excerpt, string Body,
    string? Category, bool IsPublished, int ReadMinutes);

/// <summary>تغییرِ وضعیتِ درخواستِ دمو توسط مدیر.</summary>
public sealed record DemoStatusInput(DemoRequestStatus Status);

/* ------------------------ پیکربندی و قیمت‌گذاریِ ماژول ------------------------ */

/// <summary>ریزِ محاسبهٔ قیمتِ یک ماژول (همه از سرور می‌آید).</summary>
public sealed record ModulePriceDto(
    decimal BaseToman, decimal UsersToman, decimal CompaniesToman,
    decimal AndroidToman, decimal IosToman, decimal TotalToman,
    int Users, int ExtraCompanies, bool IncludeAndroid, bool IncludeIos,
    int IncludedUsers, int IncludedCompanies);

/// <summary>یک ردیفِ قیمت‌گذاری‌شده: کدام ماژول، با چه پیکربندی و چه مبلغی.</summary>
public sealed record ModuleQuoteLineDto(
    string ProductId, string ProductName, string ProductSlug,
    string CategoryId, string CategoryName, string CategorySlug,
    string AccentColor, ModulePriceDto Price, string Summary);

/// <summary>جمعِ انتخاب‌هایِ مشتری در صفحهٔ نرم‌افزارها.</summary>
public sealed record ModuleQuoteDto(
    IReadOnlyList<ModuleQuoteLineDto> Lines, int ModuleCount, decimal TotalToman, string Currency);

/// <summary>انتخابِ مشتری برایِ یک ماژول؛ به سرور فرستاده می‌شود تا قیمت بدهد.</summary>
public sealed class ModuleSelectionDto
{
    public string ProductId { get; set; } = "";
    public int Users { get; set; } = 1;
    public int ExtraCompanies { get; set; }

    /// <summary>نسخهٔ اندروید (قیمتِ جدا).</summary>
    public bool IncludeAndroid { get; set; }

    /// <summary>نسخهٔ iOS (قیمتِ جدا).</summary>
    public bool IncludeIos { get; set; }

    /// <summary>
    /// خریدِ ابری: ۰ = نصبِ لوکال (پیش‌فرض)، ۱ = اشتراکِ ماهانه، ۱۲ = سالانه.
    /// قیمت را سرور از خودِ محصول می‌خواند، نه از این‌جا.
    /// </summary>
    public int CloudMonths { get; set; }
}

/* --------------------- نصب و راه‌اندازی (دورِ ۱۷) ---------------------
   نرم‌افزار از سایت دانلود نمی‌شود؛ مشتری درخواستِ نصب می‌دهد و تیمِ پشتیبانی
   حضوری یا آنلاین نصب و راه‌اندازی می‌کند.                                  */

public sealed record InstallableProductDto(
    string ProductId, string ProductName, string ProductSlug, string? ProductImage,
    string AccentColor, string Platform,
    InstallationStatus? LastRequestStatus, DateTime? LastRequestedAt,
    string? CategoryIcon = null, string? CategorySlug = null);

public sealed record InstallationDto(
    string Id, string ProductId, string ProductName, string ProductSlug, string? ProductImage,
    string? OrderNumber, InstallationMethod Method, InstallationStatus Status,
    DateTime? PreferredAt, DateTime? ScheduledAt, string? Address, string? City, string? Phone,
    string? Notes, string? SupportNote, string? TechnicianName, DateTime? CompletedAt,
    DateTime CreatedAt, string? CustomerName, string? CustomerEmail,
    string StatusText, string MethodText,
    string? CategoryIcon = null, string? CategorySlug = null,
    /// <summary>تصویرِ پروفایلِ مشتری (فهرستِ مدیر)؛ تهی ⇒ تصویرِ پیش‌فرض.</summary>
    string? CustomerAvatarUrl = null);

public sealed record InstallationSummaryDto(
    int Pending, int Scheduled, int InProgress, int Completed, int Canceled)
{
    public int Active => Pending + Scheduled + InProgress;
}

/// <summary>بدنهٔ ثبتِ درخواستِ نصب از سمتِ مشتری.</summary>
public sealed class CreateInstallationDto
{
    public string ProductId { get; set; } = "";
    public InstallationMethod Method { get; set; } = InstallationMethod.Online;
    public DateTime? PreferredAt { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Phone { get; set; }
    public string? Notes { get; set; }
    public string? OrderId { get; set; }
}

/// <summary>بدنهٔ زمان‌بندی/تغییرِ وضعیت از سمتِ پشتیبانی.</summary>
public sealed class UpdateInstallationDto
{
    public InstallationStatus Status { get; set; } = InstallationStatus.Pending;
    public DateTime? ScheduledAt { get; set; }
    public string? TechnicianName { get; set; }
    public string? SupportNote { get; set; }
    public bool Cancel { get; set; }
}

/* ===================== درخواستِ آموزش (دورِ ۶۴) =====================
   آکادمی: مشتری از صفحهٔ «آموزش» برایِ یک دوره درخواست می‌دهد و آکادمی
   تماس، زمان‌بندی و برگزاری را از پنلِ «درخواست‌ها» انجام می‌دهد. ترتیبِ
   اعضا عیناً با <c>TrainingRequestViewModel</c> سمتِ سرور هم‌شمار است. */

/// <summary>شیوهٔ برگزاری — هم‌شمار با <c>TrainingMode</c> سرور.</summary>
public enum TrainingMode { Online, InPerson, Recorded }

public enum TrainingLevel { Beginner, Intermediate, Advanced, Manager }

public enum TrainingTimeSlot { Morning, Afternoon, Evening }

public enum TrainingStatus { New, Contacted, Scheduled, Completed, Canceled }

public sealed record TrainingRequestDto(
    string Id,
    string RequestNumber,
    string? UserId,
    string FullName,
    string Phone,
    string? Email,
    string? Company,
    string? City,
    string Topic,
    string? ProductId,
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
    /// <summary>یادداشتِ داخلیِ آکادمی — برایِ مشتری همیشه تهی است.</summary>
    string? AdminNote,
    DateTime? ContactedAt,
    DateTime? CompletedAt,
    bool CanceledByCustomer,
    DateTime CreatedAt,
    string StatusLabel)
{
    /// <summary>فقط تا پیش از زمان‌بندی، لغو از سمتِ مشتری ممکن است.</summary>
    public bool CanCancel => Status is TrainingStatus.New or TrainingStatus.Contacted;
}

public sealed record TrainingSummaryDto(
    int New, int Contacted, int Scheduled, int Completed, int Canceled, int Open, int Mine)
{
    /// <summary>کارِ بازِ آکادمی: جدید + تماس‌گرفته (زمان‌بندی‌شده دیگر کارِ اجرایی است).</summary>
    public int NeedsAttention => New + Contacted;
}

/// <summary>بدنهٔ فرمِ «درخواستِ دوره» — از صفحهٔ آموزش، با یا بدونِ ورود.</summary>
public sealed class CreateTrainingRequestDto
{
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? Company { get; set; }
    public string? City { get; set; }
    public string Topic { get; set; } = "";
    public string? ProductId { get; set; }
    public TrainingMode Mode { get; set; } = TrainingMode.Online;
    public TrainingLevel Level { get; set; } = TrainingLevel.Beginner;
    public int Participants { get; set; } = 1;
    public DateTime? PreferredAt { get; set; }
    public TrainingTimeSlot TimeSlot { get; set; } = TrainingTimeSlot.Morning;
    public string? Notes { get; set; }
}

/// <summary>بدنهٔ مدیریتِ درخواست از پنلِ آکادمی.</summary>
public sealed class UpdateTrainingRequestDto
{
    public TrainingStatus Status { get; set; } = TrainingStatus.New;
    public DateTime? ScheduledAt { get; set; }
    public string? TrainerName { get; set; }
    public string? AdminNote { get; set; }
    public bool Cancel { get; set; }
}

/* ------------------ ثبتِ سفارشِ دستی توسطِ مدیر (دورِ ۱۸) ------------------ */

public sealed class ManualOrderDto
{
    public Guid RequestId { get; set; }
    public string UserId { get; set; } = "";
    public List<ManualOrderLineDto> Items { get; set; } = new();
    public string? DiscountCode { get; set; }
    public bool MarkPaid { get; set; } = true;
    public string PaymentMethod { get; set; } = "manual";
    public string? TransactionRef { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? Notes { get; set; }
    public string? BillingName { get; set; }
    public string? BillingCompany { get; set; }
    public string? BillingEmail { get; set; }
}

public sealed class ManualOrderLineDto
{
    public string ProductId { get; set; } = "";
    public string? PlanId { get; set; }
    public int Quantity { get; set; } = 1;
    public int Users { get; set; } = 1;
    public int ExtraCompanies { get; set; }
    public bool IncludeAndroid { get; set; }
    public bool IncludeIos { get; set; }
    /// <summary>null یعنی «با موتورِ قیمتِ سایت حساب کن».</summary>
    public decimal? UnitPriceToman { get; set; }
}

/* ======================== پیامک (پنلِ مدیر — دورِ ۴۱) ======================== */

/// <summary>تنظیماتِ پیامک؛ کلیدِ API فقط ماسک‌شده می‌آید (متنِ کامل هرگز به مرورگر نمی‌رود).</summary>
public sealed record SmsSettingsDto(
    bool Enabled, string Provider, bool HasApiKey, string ApiKeyMasked,
    string SenderNumber, string AdminNumber, DateTime? UpdatedAt, bool SdkSendEnabled = false);

/// <summary>یک الگویِ پیامک — متن و «کدِ الگو» را مدیر از پنل ست می‌کند.</summary>
public sealed record SmsTemplateDto(
    string Id, string Key, string Title, string Audience, string PatternCode,
    string Body, string TokenHint, bool IsActive, DateTime? UpdatedAt)
{
    public bool IsCustomer => Audience == "customer";
    public string AudienceText => IsCustomer ? "مشتری" : "مدیر";
}

public sealed record SmsLogDto(
    string Id, string To, string TemplateKey, string TemplateTitle,
    string? PatternCode, string? Body, string Status, string? Error,
    string? ProviderMessageId, string? Reference, DateTime CreatedAt)
{
    public string StatusText => Status switch
    {
        "sent" => "فرستاده شد",
        "failed" => "ناموفق",
        "skipped" => "رد شد",
        _ => "در صف"
    };
}

public sealed record SmsTestResultDto(bool Success, bool Skipped, string Message, string? ProviderMessageId);

/* ============================== چت‌بات (دورِ ۷۲) ============================== */

/// <summary>پاسخِ چت‌بات به یک پرسش — همه‌چیزِ لازم برایِ رندرِ حبابِ پاسخ.</summary>
public sealed record ChatReplyDto(
    string ConversationId, string Answer, string Source, bool Matched,
    string? LinkUrl = null, string? LinkLabel = null,
    IReadOnlyList<string>? Suggestions = null);

/// <summary>تنظیماتِ چت‌بات در پنلِ مدیر؛ کلیدِ API فقط ماسک‌شده برمی‌گردد.</summary>
public sealed record ChatbotSettingsDto(
    bool Enabled, bool HasApiKey, string ApiKeyMasked,
    string BaseUrl, string Model, string Welcome, DateTime? UpdatedAt);

public sealed record ChatConversationDto(
    string Id, string? UserName, string? GuestName, string? PageUrl,
    int UserMessageCount, int UnansweredCount, DateTime LastActivityAt, DateTime CreatedAt)
{
    public string DisplayName => !string.IsNullOrWhiteSpace(UserName) ? UserName! :
        !string.IsNullOrWhiteSpace(GuestName) ? GuestName! : "مهمان";
}

public sealed record ChatMessageDto(
    string Id, string Role, string Body, string? Source, string? LinkUrl, DateTime CreatedAt)
{
    public bool IsUser => Role == "user";
}

public sealed record ChatConversationDetailDto(
    string Id, string? UserName, string? GuestName, string? PageUrl,
    DateTime CreatedAt, IReadOnlyList<ChatMessageDto> Messages);
