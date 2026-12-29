// مدل‌هایِ JSON که API نسخهٔ ۱ برمی‌گرداند.
//
// چرا جدا از قراردادهایِ صفحه‌ها (Northwind.Client.Contracts)؟
//   قراردادهایِ مشترک برایِ پشتهٔ قدیمی نوشته شده‌اند (شناسه‌ها رشته، مبلغ‌ها int).
//   نسخهٔ ۱ شناسه‌ها را Guid و مبلغ‌ها را decimal می‌فرستد. این‌جا همان شکلِ
//   واقعیِ پاسخ‌ها آمده تا هیچ تبدیلی در مسیرِ نمایش گم نشود.
//
// enum‌ها از قراردادهایِ مشترک قرض گرفته شده‌اند چون نامِ مقادیرشان یکی است و
// سرور آن‌ها را به‌صورتِ رشته می‌فرستد؛ این‌طور نگاشتِ دستی لازم نیست.

using Northwind.Client.Contracts;

namespace Northwind.Client.Services.V1;

/* ------------------------------ پیمایش ------------------------------ */

public sealed record V1PageMeta(int Page, int PageSize, int TotalCount, int TotalPages);

public sealed record V1Paged<T>(IReadOnlyList<T> Items, V1PageMeta Meta);

/* ------------------------------- کاتالوگ ------------------------------ */

public sealed record V1Category(
    Guid Id, string Name, string Slug, string? Description, string Icon, int ProductCount,
    V1CategoryPricing? Pricing = null);

public sealed record V1CategoryPricing(
    decimal PricePerUserToman, decimal PricePerExtraCompanyToman,
    decimal PriceAndroidToman, decimal PriceIosToman,
    int UsersIncluded, int CompaniesIncluded, int MaxUsers, int MaxExtraCompanies,
    bool AllowMultiCompany, bool AllowMobileAddons,
    decimal? PackageWebPriceToman = null, decimal? PackageAndroidPriceToman = null, decimal? PackageIosPriceToman = null,
    decimal? CloudWebPriceToman = null, decimal? CloudAndroidPriceToman = null, decimal? CloudIosPriceToman = null,
    int LocalDefaultPlatform = 1, int CloudDefaultPlatform = 1);

public sealed record V1Plan(
    Guid Id, string Name, PlanTier Tier, BillingType BillingType,
    decimal PriceToman, int Seats, string? Description, bool IsPopular, int LicenseMonths,
    decimal FinalPriceToman = 0, int DiscountPercent = 0);

public sealed record V1ProductVersion(
    Guid Id, string Version, DateTime ReleasedAt, string Notes,
    string? InstallerUrl, int SizeMb, string Platform);

public sealed record V1Review(
    Guid Id, Guid ProductId, string? ProductName, string AuthorName, string? AuthorCompany,
    int Rating, string Title, string Body, ReviewStatus Status, DateTime CreatedAt);

public sealed record V1ProductListItem(
    Guid Id, string Slug, string Name, string Tagline, ProductType Type,
    string Platform, string Version, decimal BasePriceToman, decimal RatingAvg, int RatingCount,
    int Popularity, string? HeroImage, string AccentColor, bool IsFeatured, bool IsActive,
    DateTime CreatedAt, string? CategoryName, string? CategorySlug, int PlanCount,
    string? CategoryIcon = null,
    int DiscountPercent = 0, decimal FinalPriceToman = 0,
    string? CampaignTitle = null, DateTime? CampaignEndsAt = null,
    IReadOnlyList<string>? Platforms = null,
    decimal CloudBasePriceToman = 0);

public sealed record V1ProductDetail(
    Guid Id, string Slug, string Name, string Tagline, string Description,
    ProductType Type, Audience Audience, string Platform, string Version,
    decimal BasePriceToman, decimal RatingAvg, int RatingCount, int Popularity,
    string AccentColor, string? HeroImage, bool IsActive, bool IsFeatured, int TrialDays,
    DateTime CreatedAt, Guid CategoryId, string CategoryName, string CategorySlug,
    IReadOnlyList<string> Features, IReadOnlyList<string> SystemRequirements,
    IReadOnlyList<string> Gallery, string? DemoVideoUrl,
    IReadOnlyList<V1Plan> Plans, IReadOnlyList<V1ProductVersion> Versions,
    IReadOnlyList<V1Review> Reviews,
    string? CategoryIcon = null,
    int DiscountPercent = 0, decimal FinalPriceToman = 0,
    string? CampaignTitle = null, DateTime? CampaignEndsAt = null,
    bool IsBundle = false, string? BundleDiscountMode = null,
    bool CloudEnabled = false, decimal CloudMonthlyPriceToman = 0, decimal CloudAnnualPriceToman = 0,
    IReadOnlyList<string>? Platforms = null,
    decimal CloudBasePriceToman = 0);

/* -------------------------------- سبد -------------------------------- */

public sealed record V1CartItem(
    Guid Id, Guid PlanId, int Quantity, Guid ProductId, string ProductName,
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
    decimal BaseToman = 0, decimal UsersToman = 0, decimal CompaniesToman = 0,
    decimal AndroidToman = 0, decimal IosToman = 0,
    int IncludedUsers = 1, string PricingOrigin = "Legacy", bool RequiresReconfiguration = false);

public sealed record V1CategoryCapacityCharge(Guid CategoryId, string CategoryName,
    int IncludedUsers, int PreviousCapacity, int ResultingCapacity, int AdditionalUsers,
    decimal PricePerUserToman, decimal AmountToman, bool RequiresReview);

public sealed record V1CartCategoryUpgrade(Guid Id, Guid CategoryId, string CategoryName, int RequestedUsers, bool RequiresReconfiguration);

public sealed record V1PackageCartProduct(Guid Id, string Name);
public sealed record V1PackagePlatformPrice(int Platform, decimal AmountToman, bool AlreadyPurchased);
public sealed record V1PackageProductPrice(Guid ProductId, string Name, decimal AmountToman, bool AlreadyPurchased);
public sealed record V1PackageAddonPrice(string Key, int Included, int Previous, int Requested, int Resulting, int Additional, decimal RateToman, decimal AmountToman);
public sealed record V1PackageCartQuote(bool OwnershipUnknown, IReadOnlyList<V1PackagePlatformPrice> Platforms,
    IReadOnlyList<V1PackageProductPrice> Products, IReadOnlyList<V1PackageAddonPrice> Addons,
    decimal PlatformTotalToman, decimal ProductTotalToman, decimal AddonTotalToman, decimal SubtotalToman);
public sealed record V1PackageCartSelection(Guid Id, Guid CategoryId, string CategoryName, int Platforms, int Users, int Companies, IReadOnlyList<V1PackageCartProduct> Products, bool RequiresReconfiguration, bool HasCategoryConflict, V1PackageCartQuote? Quote = null, string? QuoteError = null, int DeliveryType = 1);

public sealed record V1Cart(
    Guid Id, IReadOnlyList<V1CartItem> Items, int ItemCount,
    decimal SubtotalToman, decimal DiscountToman, decimal TaxToman, decimal TotalToman,
    string? DiscountCode, string Currency,
    decimal CampaignDiscountToman = 0, string? CampaignTitle = null,
    decimal InstallationFeeToman = 0,
    IReadOnlyList<V1CategoryCapacityCharge>? CategoryCapacities = null,
    IReadOnlyList<V1CartCategoryUpgrade>? CapacityUpgrades = null,
    IReadOnlyList<V1PackageCartSelection>? Packages = null);

public sealed record V1Payment(
    Guid Id, Guid OrderId, string Provider, string Method, decimal AmountToman,
    PaymentStatus Status, string? TransactionRef, DateTime? PaidAt);

public sealed record V1Invoice(
    Guid Id, string InvoiceNumber, Guid OrderId, InvoiceStatus Status,
    DateTime IssuedAt, DateTime? DueAt, decimal TotalToman, decimal TaxToman,
    /// <summary>سفارشِ کاملِ پشتِ فاکتور — فقط در جزئیات پر می‌شود (اقلام + هزینهٔ نصب).</summary>
    V1Order? Order = null);

public sealed record V1OrderItem(
    Guid Id, Guid ProductId, Guid PlanId, string ProductName, string PlanName,
    BillingType BillingType, decimal UnitPriceToman, int Quantity, decimal LineTotalToman,
    int Users = 1, int ExtraCompanies = 0, bool IncludeAndroid = false, bool IncludeIos = false,
    string? Configuration = null,
    decimal UnitPriceBeforeDiscountToman = 0, int DiscountPercent = 0,
    decimal DiscountToman = 0, string? CampaignTitle = null, int CloudMonths = 0);

public sealed record V1Order(
    Guid Id, string OrderNumber, Guid UserId, string? CustomerName, string? CustomerEmail,
    string? CustomerCompany, OrderStatus Status, decimal SubtotalToman, decimal DiscountToman,
    decimal TaxToman, decimal TotalToman, string Currency, string? DiscountCode, DateTime PlacedAt,
    string? BillingName, string? BillingCompany, string? BillingEmail, string? BillingCountry,
    string? Notes, IReadOnlyList<V1OrderItem> Items, V1Payment? Payment, V1Invoice? Invoice,
    decimal CampaignDiscountToman = 0, decimal InstallationFeeToman = 0,
    IReadOnlyList<V1CategoryCapacityCharge>? CategoryCapacities = null);

public sealed record V1CheckoutResult(V1Order Order, bool PaymentSucceeded, string? Message);

/* -------------------------------- محتوا ------------------------------- */

public sealed record V1Settings(
    string SiteName, string SupportEmail, string SalesEmail, string SupportPhone,
    string HeroHeadline, string HeroSubheading, int TaxRateBps, int TrialDays,
    bool MaintenanceMode, string Announcement, string? LogoUrl = null, string SupportHours = "",
    bool InstallationFeeEnabled = false, decimal InstallationFeeToman = 0,
    string OfficeAddress = "", string? OfficeMapUrl = null,
    AboutPageDto? About = null, IReadOnlyList<AgencyDto>? Agencies = null, SocialLinksDto? SocialLinks = null, string? SiteRules = null);

public sealed record V1Testimonial(
    Guid Id, string AuthorName, string AuthorRole, string Company, string Quote, int Rating,
    TestimonialKind Kind = TestimonialKind.Text,
    string? MediaUrl = null,
    string? PosterUrl = null,
    int? DurationSeconds = null,
    int SortOrder = 0,
    bool IsPublished = true,
    TestimonialStatus Status = TestimonialStatus.Approved,
    Guid? UserId = null,
    string? AuthorEmail = null,
    DateTime? CreatedAt = null,
    string? AuthorAvatarUrl = null,
    Guid? ProductId = null,
    string? ProductName = null);

public sealed record V1Faq(Guid Id, string Question, string Answer);

public sealed record V1Article(
    Guid Id, string Slug, string Title, string Excerpt, string Body,
    string? Category, bool IsPublished, DateTime PublishedAt, int ReadMinutes);

/* -------------------------------- خطا -------------------------------- */

/// <summary>بدنهٔ خطایِ استانداردِ نسخهٔ ۱: <c>{ code, message, status, traceId }</c>.</summary>
public sealed record V1Error(
    string? Code, string? Message, int Status, string? TraceId,
    IDictionary<string, string[]>? Errors = null,
    int? RetryAfterSeconds = null);

public sealed record V1MobileCodeRequestResult(string Message, int CooldownSeconds, int ExpiresInSeconds, string? DevCode = null);

public sealed record V1ForgotPasswordRequestResult(
    string Message, int CooldownSeconds, int ExpiresInSeconds, string? DevCode = null);

public sealed record V1ResetPasswordResult(string Message);

/* ------------------------------ حساب کاربری ----------------------------- */

public sealed record V1User(
    Guid Id, string Email, string FullName, Role Role,
    string? Company, string? Phone, string? Country,
    DateTime CreatedAt, DateTime? LastLoginAt, string? AvatarUrl = null, bool PhoneVerified = false);

/// <summary>پاسخِ ورود/ثبت‌نام: کاربر و توکنِ دسترسی.</summary>
public sealed record V1AuthResult(V1User User, string Token, DateTime ExpiresAt);

public sealed record V1License(
    Guid Id, string LicenseKey, Guid UserId, string? UserName, string? UserEmail,
    Guid ProductId, string ProductName, string ProductSlug, string? PlanName,
    int Seats, int ActivationsUsed, LicenseStatus Status, DateTime IssuedAt, DateTime? ExpiresAt);

public sealed record V1AvailableVersion(
    Guid Id, string Version, DateTime ReleasedAt, string Platform, int SizeMb,
    string FileName, string? InstallerUrl, string Notes);

public sealed record V1AvailableDownload(
    Guid ProductId, string ProductName, string ProductSlug, string AccentColor,
    bool Licensed, IReadOnlyList<V1AvailableVersion> Versions);

public sealed record V1Download(
    Guid Id, Guid ProductId, string ProductName, string ProductSlug, Guid? VersionId,
    string Version, string Kind, string FileName, int SizeMb, DateTime DownloadedAt,
    bool RequiresLicense);

public sealed record V1TicketMessage(
    Guid Id, Guid TicketId, string AuthorName, bool IsStaff, string Body, DateTime CreatedAt);

public sealed record V1Ticket(
    Guid Id, string Reference, Guid UserId, string? UserName, string? ProductName,
    string Subject, string Category, TicketPriority Priority, TicketStatus Status,
    string? Environment, DateTime CreatedAt, DateTime UpdatedAt, int MessageCount);

public sealed record V1TicketDetail(
    Guid Id, string Reference, Guid UserId, string? UserName, Guid? ProductId, string? ProductName,
    string Subject, string Category, TicketPriority Priority, TicketStatus Status,
    string? Environment, DateTime CreatedAt, DateTime UpdatedAt,
    IReadOnlyList<V1TicketMessage> Messages);

public sealed record V1RevenuePoint(string Label, decimal TotalToman);

public sealed record V1CustomerOverview(
    int OrderCount, int ActiveLicenses, int ExpiringLicenses, int OpenTickets,
    decimal TotalSpentToman, int AvailableDownloads, decimal OutstandingInvoicesToman,
    IReadOnlyList<V1Order> RecentOrders,
    IReadOnlyList<V1License> ExpiringLicensesList,
    IReadOnlyList<V1RevenuePoint> SpendSeries);

public sealed record V1Notification(
    Guid Id, Guid UserId, string Title, string? Body, string Kind, bool IsRead,
    DateTime CreatedAt, string? Link);

/* ------------------------------ خطایِ اعتبارسنجی ------------------------------ */

/* ============================== موج ۳: مدیر ============================== */

/// <summary>یک ردیف از «۱۰ محصولِ پرفروش» در نمایِ کلیِ مدیر.</summary>
public sealed record V1TopProduct(
    Guid ProductId, string Name, string Slug, int UnitsSold, decimal RevenueToman, string AccentColor);

/// <summary>نمایِ کلیِ پنلِ مدیریت — <c>GET /api/v1/admin/overview</c>.</summary>
public sealed record V1AdminOverview(
    int TotalProducts, int TotalCustomers, int OpenTickets, int PendingReviews,
    int ActiveLicenses, int ExpiringLicenses,
    decimal RevenueThisMonthToman, decimal RevenueLastMonthToman,
    IReadOnlyList<V1RevenuePoint> RevenueSeries,
    IReadOnlyList<V1TopProduct> TopProducts,
    IReadOnlyList<V1Order> RecentOrders,
    IReadOnlyList<V1Ticket> RecentTickets);

/// <summary>کاربر در فهرستِ مدیران — <c>GET /api/v1/admin/customers</c>.</summary>
public sealed record V1Customer(
    Guid Id, string Email, string FullName, Role Role, string? Company, string? Country,
    DateTime CreatedAt, int OrderCount, decimal TotalSpentToman, int LicenseCount,
    string? AvatarUrl = null, string? Phone = null);

/// <summary>کدِ تخفیف — <c>/api/v1/admin/discounts</c>.</summary>
public sealed record V1Discount(
    Guid Id, string Code, string? Description, int PercentOff, int MaxRedemptions,
    int TimesRedeemed, DateTime? ExpiresAt, bool IsActive, DateTime CreatedAt);

/// <summary>هدفِ کمپین (محصول یا دسته).</summary>
public sealed record V1CampaignTarget(
    Guid? ProductId, Guid? CategoryId, string Name, string? Slug, bool IsBundle);

/// <summary>کمپینِ تخفیفِ مناسبتی — <c>/api/v1/admin/campaigns</c>.</summary>
public sealed record V1Campaign(
    Guid Id, string Title, string? Occasion, int PercentOff, decimal? MaxDiscountPerUnitToman,
    DateTime StartsAt, DateTime EndsAt, bool IsActive, bool IncludesBundles, bool StackWithCodes,
    string? Note, DateTime CreatedAt, string Status,
    IReadOnlyList<V1CampaignTarget> Targets, IReadOnlyList<string> Conflicts);

/// <summary>کمپینِ فعال در ویترین.</summary>
public sealed record V1ActiveCampaign(
    Guid Id, string Title, string? Occasion, int PercentOff,
    DateTime StartsAt, DateTime EndsAt, bool IncludesBundles,
    IReadOnlyList<Guid> ProductIds, IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<string> CategorySlugs, string? TopProductSlug);

/// <summary>ردیفِ گزارشِ فروشِ یک کمپین.</summary>
public sealed record V1CampaignReportRow(
    Guid CampaignId, string Title, string? Occasion, int PercentOff,
    bool IsActive, DateTime StartsAt, DateTime EndsAt, string? SnapshotTitle,
    int OrderCount, int UnitCount, decimal GrossToman, decimal DiscountToman, decimal NetToman,
    DateTime? LastSaleAt, bool IsDeleted);

public sealed record V1CampaignReport(
    IReadOnlyList<V1CampaignReportRow> Rows,
    int CampaignCount, int OrderCount, int UnitCount,
    decimal GrossToman, decimal DiscountToman, decimal NetToman,
    DateTime? FirstSaleAt, DateTime? LastSaleAt, decimal NonCampaignNetToman);

/// <summary>ترکیبِ پکِ سازمانی.</summary>
public sealed record V1BundleModule(Guid ProductId, string Name, string Slug, decimal PriceToman, int Quantity);

public sealed record V1Bundle(Guid ProductId, string Mode, IReadOnlyList<V1BundleModule> Items);

/// <summary>درخواستِ دمو — <c>GET /api/v1/admin/demo-requests</c>.</summary>
public sealed record V1DemoRequest(
    Guid Id, string Name, string Email, string? Company, DemoRequestStatus Status, DateTime CreatedAt,
    string? Topic = null, Guid? ProductId = null, string? ProductName = null,
    string? CompanySize = null, string? Phone = null, string? Message = null);

/// <summary>پیامِ فرمِ تماس — <c>GET /api/v1/admin/contact-messages</c>.</summary>
public sealed record V1ContactMessage(
    Guid Id, string Name, string Email, string? Company, string Topic, string Message,
    bool IsRead, DateTime CreatedAt);

/// <summary>بدنهٔ ۴۰۰ اعتبارسنجی: فیلد‌به‌فیلد.</summary>
public sealed record V1ValidationProblem(
    string? Code, string? Message, int Status, IDictionary<string, string[]>? Errors);

/* ------------------------- وضعیتِ پایگاه‌داده ------------------------- */

/// <summary>پاسخِ api/v1/admin/system/database.</summary>
public sealed class V1DatabaseStatus
{
    public string? Provider { get; set; }
    public string? Location { get; set; }
    public long SizeBytes { get; set; }
    public bool Reachable { get; set; }

    /// <summary>کلیدِ تنظیماتی که رشتهٔ اتصال از آن خوانده شد.</summary>
    public string? ConnectionSource { get; set; }

    /// <summary>نامِ سرور (بدونِ رمز).</summary>
    public string? Server { get; set; }

    /// <summary>نامِ پایگاه‌داده.</summary>
    public string? Database { get; set; }

    public V1DatabaseCounts? Counts { get; set; }
}

public sealed class V1DatabaseCounts
{
    public int Products { get; set; }
    public int Categories { get; set; }
    public int Users { get; set; }
    public int Orders { get; set; }
    public int Licenses { get; set; }
    public int Articles { get; set; }
}

/* ---------------------- پیکربندی و قیمتِ ماژول ---------------------- */

public sealed record V1ModulePrice(
    decimal BaseToman, decimal UsersToman, decimal CompaniesToman,
    decimal AndroidToman, decimal IosToman, decimal TotalToman,
    int Users, int ExtraCompanies, bool IncludeAndroid, bool IncludeIos,
    int IncludedUsers, int IncludedCompanies);

public sealed record V1ModuleQuoteLine(
    Guid ProductId, string ProductName, string ProductSlug,
    string CategoryId, string CategoryName, string CategorySlug,
    string AccentColor, V1ModulePrice Price, string Summary);

public sealed record V1ModuleQuote(
    IReadOnlyList<V1ModuleQuoteLine> Lines, int ModuleCount, decimal TotalToman, string Currency);

/* --------------------- نصب و راه‌اندازی (دورِ ۱۷) --------------------- */

public sealed record V1InstallableProduct(
    Guid ProductId, string ProductName, string ProductSlug, string? ProductImage,
    string AccentColor, string Platform,
    InstallationStatus? LastRequestStatus, DateTime? LastRequestedAt,
    string? CategoryIcon = null, string? CategorySlug = null);

public sealed record V1Installation(
    Guid Id, Guid ProductId, string ProductName, string ProductSlug, string? ProductImage,
    string? OrderNumber, InstallationMethod Method, InstallationStatus Status,
    DateTime? PreferredAt, DateTime? ScheduledAt, string? Address, string? City, string? Phone,
    string? Notes, string? SupportNote, string? TechnicianName, DateTime? CompletedAt,
    DateTime CreatedAt, string? CustomerName, string? CustomerEmail,
    string StatusText, string MethodText,
    string? CategoryIcon = null, string? CategorySlug = null,
    string? CustomerAvatarUrl = null);

public sealed record V1InstallationSummary(
    int Pending, int Scheduled, int InProgress, int Completed, int Canceled);

/* ----------------------- درخواستِ آموزش (دورِ ۶۴) ----------------------- */

public sealed record V1TrainingRequest(
    Guid Id, string RequestNumber, Guid? UserId, string FullName, string Phone,
    string? Email, string? Company, string? City, string Topic,
    Guid? ProductId, string? ProductName, string? ProductSlug,
    TrainingMode Mode, TrainingLevel Level, int Participants,
    DateTime? PreferredAt, TrainingTimeSlot TimeSlot, string? Notes,
    TrainingStatus Status, DateTime? ScheduledAt, string? TrainerName,
    string? AdminNote,
    DateTime? ContactedAt, DateTime? CompletedAt, bool CanceledByCustomer,
    DateTime CreatedAt, string StatusLabel);

public sealed record V1TrainingSummary(
    int New, int Contacted, int Scheduled, int Completed, int Canceled, int Open, int Mine);

/* ============================ پیامک (دورِ ۴۱) ============================ */

public sealed record V1SmsSettings(
    bool Enabled, string Provider, bool HasApiKey, string ApiKeyMasked,
    string SenderNumber, string AdminNumber, DateTime? UpdatedAt, bool SdkSendEnabled = false);

public sealed record V1SmsTemplate(
    Guid Id, string Key, string Title, string Audience, string PatternCode,
    string Body, string TokenHint, bool IsActive, DateTime? UpdatedAt);

public sealed record V1SmsLog(
    Guid Id, string To, string TemplateKey, string TemplateTitle,
    string? PatternCode, string? Body, string Status, string? Error,
    string? ProviderMessageId, string? Reference, DateTime CreatedAt);

public sealed record V1SmsTestResult(bool Success, bool Skipped, string Message, string? ProviderMessageId);

/* ============================ چت‌بات (دورِ ۷۲) ============================ */

public sealed record V1ChatReply(
    Guid ConversationId, string Answer, string Source, bool Matched,
    string? LinkUrl = null, string? LinkLabel = null,
    IReadOnlyList<string>? Suggestions = null);

public sealed record V1ChatWelcome(bool Enabled, string Welcome);

public sealed record V1ChatbotSettings(
    bool Enabled, bool HasApiKey, string ApiKeyMasked,
    string BaseUrl, string Model, string Welcome, DateTime? UpdatedAt);

public sealed record V1ChatConversation(
    Guid Id, string? UserName, string? GuestName, string? PageUrl,
    int UserMessageCount, int UnansweredCount, DateTime LastActivityAt, DateTime CreatedAt);

public sealed record V1ChatMessage(
    Guid Id, string Role, string Body, string? Source, string? LinkUrl, DateTime CreatedAt);

public sealed record V1ChatConversationDetail(
    Guid Id, string? UserName, string? GuestName, string? PageUrl,
    DateTime CreatedAt, IReadOnlyList<V1ChatMessage> Messages);
