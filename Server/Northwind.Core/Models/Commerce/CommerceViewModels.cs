using System.ComponentModel.DataAnnotations;
using Northwind.Data.Enums;

namespace Northwind.Core.Models.Commerce;

/* ================================ سبد ================================ */

public sealed record CartItemViewModel(
    Guid Id, Guid PlanId, int Quantity, Guid ProductId, string ProductName,
    string ProductSlug, string PlanName, PlanTier Tier, BillingType BillingType,
    string AccentColor, decimal UnitPriceToman, decimal LineTotalToman,
    // پیکربندیِ ماژول (صفحهٔ نرم‌افزارها) — برایِ مسیرِ طرحِ قیمت، مقدارهایِ پایه
    int Users = 1, int ExtraCompanies = 0, bool IncludeAndroid = false, bool IncludeIos = false,
    string? ConfigurationSummary = null,
    string? CategoryIcon = null, string? CategorySlug = null, string? CategoryName = null,
    // تخفیفِ کمپین (مناسبتی). UnitPriceToman همان قیمتِ نهاییِ پرداختی است و
    // BaseUnitPriceToman قیمتِ پیش از تخفیف؛ صفر یعنی تخفیفی رویِ این ردیف نیست.
    decimal BaseUnitPriceToman = 0, decimal LineBaseTotalToman = 0,
    int DiscountPercent = 0, decimal LineDiscountToman = 0,
    string? CampaignTitle = null, DateTime? CampaignEndsAt = null,
    /// <summary>دورهٔ ابری: ۰ لوکال، ۱ ماهانه، ۱۲ سالانه (دورِ ۵۶).</summary>
    int CloudMonths = 0,
    /// <summary>برچسبِ آمادهٔ ابری؛ خالی یعنی نصبِ لوکال.</summary>
    string? CloudLabel = null,
    /// <summary>سکوهایِ همین محصول (دورِ ۶۲) — پنجرهٔ ویرایش فقط سکوهایِ موجود را نشان می‌دهد.</summary>
    IReadOnlyList<string>? Platforms = null,
    // ریزِ قیمتِ همین ردیف (دورِ ۶۳) — همان عددهایی که UnitPriceToman را می‌سازند،
    // تا سبد و فرمِ ویرایش هرگز دو قیمتِ متفاوت نشان ندهند. پیش از تخفیفِ کمپین.
    decimal BaseToman = 0, decimal UsersToman = 0, decimal CompaniesToman = 0,
    decimal AndroidToman = 0, decimal IosToman = 0,
    int IncludedUsers = 1, string PricingOrigin = "Legacy", bool RequiresReconfiguration = false);

/// <summary>
/// سبدِ خرید. معنایِ اعداد عمداً صریح است تا هیچ‌جا دوباره‌شماری نشود:
/// <list type="bullet">
///   <item><c>SubtotalToman</c> = جمعِ قیمت‌هایِ <b>پیش از تخفیف</b>؛</item>
///   <item><c>CampaignDiscountToman</c> = تخفیفِ کمپین‌هایِ مناسبتی رویِ ردیف‌ها؛</item>
///   <item><c>DiscountToman</c> = تخفیفِ <b>کدِ</b> تخفیف، که رویِ باقی‌ماندهٔ پس از کمپین حساب می‌شود؛</item>
///   <item><c>TotalToman</c> = Subtotal − Campaign − Code + Tax.</item>
/// </list>
/// </summary>
public sealed record CategoryCapacityChargeView(Guid CategoryId, string CategoryName,
    int IncludedUsers, int PreviousCapacity, int ResultingCapacity, int AdditionalUsers,
    decimal PricePerUserToman, decimal AmountToman, bool RequiresReview);

public sealed record CartCategoryUpgradeView(Guid Id, Guid CategoryId, string CategoryName, int RequestedUsers, bool RequiresReconfiguration);

public sealed record PackageCartProductView(Guid Id, string Name);
public sealed record PackagePlatformPriceView(int Platform, decimal AmountToman, bool AlreadyPurchased);
public sealed record PackageProductPriceView(Guid ProductId, string Name, decimal AmountToman, bool AlreadyPurchased);
public sealed record PackageAddonPriceView(string Key, int Included, int Previous, int Requested, int Resulting, int Additional, decimal RateToman, decimal AmountToman);
/// <summary>Pre-tax, pre-discount quote; not an order or permission to pay.</summary>
public sealed record PackageCartQuoteView(bool OwnershipUnknown, IReadOnlyList<PackagePlatformPriceView> Platforms,
    IReadOnlyList<PackageProductPriceView> Products, IReadOnlyList<PackageAddonPriceView> Addons,
    decimal PlatformTotalToman, decimal ProductTotalToman, decimal AddonTotalToman, decimal SubtotalToman);
public sealed record PackageCartSelectionView(Guid Id, Guid CategoryId, string CategoryName, int Platforms,
    int Users, int Companies, IReadOnlyList<PackageCartProductView> Products, bool RequiresReconfiguration, bool HasCategoryConflict,
    PackageCartQuoteView? Quote = null, string? QuoteError = null, int DeliveryType = 1);

public sealed class PackageCartSelectionInput
{
    [MaxLength(64)] public string? SessionKey { get; set; }
    [Range(1, 7)] public int Platforms { get; set; }
    [Range(1, int.MaxValue)] public int Users { get; set; }
    [Range(1, int.MaxValue)] public int Companies { get; set; }
    [Range(1, 2)] public int DeliveryType { get; set; } = 1; // 1=نصبی, 2=ابری
    [Required, MinLength(1), MaxLength(1000)] public List<Guid> ProductIds { get; set; } = new();
}

public sealed class CartCategoryUpgradeInput
{
    [Range(1, int.MaxValue, ErrorMessage = "تعداد کاربران باید حداقل ۱ باشد.")]
    public int RequestedUsers { get; set; }
}

public sealed record CartViewModel(
    Guid Id, IReadOnlyList<CartItemViewModel> Items, int ItemCount,
    decimal SubtotalToman, decimal DiscountToman, decimal TaxToman, decimal TotalToman,
    string? DiscountCode, string Currency,
    decimal CampaignDiscountToman = 0, string? CampaignTitle = null,
    bool CampaignStacksWithCodes = true,
    /// <summary>هزینهٔ نصب و راه‌اندازیِ لوکال — یک‌بار بر فاکتور، و جزوِ مبلغِ مشمولِ مالیات.</summary>
    decimal InstallationFeeToman = 0,
    IReadOnlyList<CategoryCapacityChargeView>? CategoryCapacities = null,
    IReadOnlyList<CartCategoryUpgradeView>? CapacityUpgrades = null,
    IReadOnlyList<PackageCartSelectionView>? Packages = null);

/// <summary>
/// افزودن به سبد، دو مسیر دارد:
///   ۱) <b>طرحِ قیمت</b> (مسیرِ قدیمی): <c>PlanId</c>؛
///   ۲) <b>پیکربندیِ ماژول</b> (صفحهٔ نرم‌افزارها): <c>ProductId</c> به‌همراهِ
///      تعدادِ کاربر، شرکتِ اضافه و نسخه‌هایِ موبایل. قیمتِ واحد را سرور
///      از رویِ تنظیماتِ دسته حساب می‌کند، نه از ورودیِ کلاینت.
/// </summary>
public sealed class AddToCartInput
{
    /// <summary>طرحِ قیمت — برایِ مسیرِ قدیمی.</summary>
    public Guid? PlanId { get; set; }

    /// <summary>ماژول — برایِ مسیرِ پیکربندی.</summary>
    public Guid? ProductId { get; set; }

    [Range(1, 99, ErrorMessage = "تعداد باید بین ۱ و ۹۹ باشد.")]
    public int Quantity { get; set; } = 1;

    /// <summary>
    /// خریدِ نسخهٔ ابری: ۰ = نصبِ لوکال (پیش‌فرض)، ۱ = اشتراکِ ماهانه،
    /// ۱۲ = اشتراکِ سالانه. فقط برایِ محصولی معنا دارد که در پنل
    /// <c>CloudEnabled</c> داشته باشد؛ وگرنه سرور خطایِ روشن می‌دهد.
    /// </summary>
    public int CloudMonths { get; set; }

    /* ------------------------- پیکربندیِ ماژول ------------------------- */

    /// <summary>تعدادِ کاربر برایِ هر شرکت (شاملِ کاربرِ قیمتِ پایه).</summary>
    [Range(1, int.MaxValue, ErrorMessage = "تعداد کاربر باید حداقل ۱ باشد.")]
    public int Users { get; set; } = 1;

    /// <summary>تعدادِ شرکتِ اضافه بر شرکتِ اصلی.</summary>
    [Range(0, 100, ErrorMessage = "تعدادِ شرکتِ اضافه بین ۰ و ۱۰۰ است.")]
    public int ExtraCompanies { get; set; }

    /// <summary>نسخهٔ اندروید (قیمتِ جدا).</summary>
    public bool IncludeAndroid { get; set; }

    /// <summary>نسخهٔ iOS (قیمتِ جدا).</summary>
    public bool IncludeIos { get; set; }

    /// <summary>کلیدِ سبدِ مهمان؛ برایِ کاربرِ واردشده لازم نیست.</summary>
    [MaxLength(64)] public string? SessionKey { get; set; }
}

public sealed class UpdateCartItemInput
{
    [Range(0, 99, ErrorMessage = "تعداد باید بین ۰ و ۹۹ باشد. صفر یعنی حذف.")]
    public int Quantity { get; set; } = 1;
}

public sealed class ApplyDiscountInput
{
    [Required(ErrorMessage = "کدِ تخفیف لازم است.")]
    [MaxLength(64)]
    public string Code { get; set; } = "";

    [MaxLength(64)] public string? SessionKey { get; set; }
}

/* ============================== تسویه‌حساب ============================== */

public sealed class CheckoutRecoveryInput
{
    public Guid RequestId { get; set; }
    [MaxLength(64)] public string SessionKey { get; set; } = "";
}
public sealed record CheckoutRecoveryView(CheckoutResultViewModel? Result);

public sealed class CheckoutInput
{
    public Guid RequestId { get; set; }
    [Required(ErrorMessage = "کلیدِ سبد لازم است.")]
    [MaxLength(64)]
    public string SessionKey { get; set; } = "";

    [MaxLength(64)] public string? DiscountCode { get; set; }

    /// <summary>Displayed total; checked against the freshly calculated server total, never used as a price.</summary>
    public decimal? ExpectedTotalToman { get; set; }

    [MaxLength(32)] public string PaymentMethod { get; set; } = "card";

    [MaxLength(120)] public string? CardName { get; set; }
    [MaxLength(32)] public string? CardNumber { get; set; }

    [Required(ErrorMessage = "نامِ صورتحساب لازم است.")]
    [MaxLength(200)]
    public string BillingName { get; set; } = "";

    [MaxLength(200)] public string? BillingCompany { get; set; }

    [Required(ErrorMessage = "ایمیلِ صورتحساب لازم است.")]
    [EmailAddress(ErrorMessage = "ایمیلِ صورتحساب معتبر نیست.")]
    [MaxLength(256)]
    public string BillingEmail { get; set; } = "";

    [MaxLength(32)] public string? BillingMobile { get; set; }
    [MaxLength(80)] public string? BillingCountry { get; set; }

    /// <summary>شناسهٔ مالیاتی/اقتصادی برایِ فاکتورِ رسمی.</summary>
    [MaxLength(32)] public string? VatId { get; set; }
    [MaxLength(2000)] public string? Notes { get; set; }

    public AccountType AccountType { get; set; } = AccountType.Individual;

    [MaxLength(32)] public string? EconomicCode { get; set; }
    [MaxLength(32)] public string? NationalId { get; set; }
    [MaxLength(200)] public string? CompanyName { get; set; }
}

/* --------------------- ثبتِ سفارشِ دستی توسطِ مدیر ---------------------
   گاهی فروش با تلفن، حواله یا مراجعهٔ حضوری بسته می‌شود. مدیر همان سفارش را
   از پنل ثبت می‌کند: مشتریِ موجود را انتخاب می‌کند، اقلام را می‌چیند (با همان
   موتورِ قیمتِ سایت یا با مبلغِ توافقی) و مشخص می‌کند پرداخت انجام شده یا نه. */

/// <summary>بدنهٔ <c>POST /api/v1/admin/orders</c>.</summary>
public sealed class ManualOrderInput
{
    public Guid RequestId { get; set; }
    [Required(ErrorMessage = "انتخابِ مشتری لازم است.")]
    public Guid UserId { get; set; }

    [MinLength(1, ErrorMessage = "دستِ‌کم یک قلم لازم است.")]
    public List<ManualOrderLineInput> Items { get; set; } = new();

    [MaxLength(64)] public string? DiscountCode { get; set; }

    /// <summary>اگر روشن باشد، پرداخت ثبت و فاکتور «پرداخت‌شده» صادر می‌شود.</summary>
    public bool MarkPaid { get; set; } = true;

    /// <summary>روشِ پرداخت برایِ رکورد: cash / pos / transfer / manual.</summary>
    [MaxLength(32)] public string PaymentMethod { get; set; } = "manual";

    /// <summary>شمارهٔ پیگیری/حواله (اختیاری).</summary>
    [MaxLength(64)] public string? TransactionRef { get; set; }

    public DateTime? PaidAt { get; set; }

    [MaxLength(2000)] public string? Notes { get; set; }

    /* اگر خالی بمانند، از حسابِ مشتری پر می‌شوند. */
    [MaxLength(200)] public string? BillingName { get; set; }
    [MaxLength(200)] public string? BillingCompany { get; set; }
    [MaxLength(256)] public string? BillingEmail { get; set; }
}

/// <summary>یک قلمِ سفارشِ دستی.</summary>
/// <summary>
/// پیکربندیِ یک ردیفِ موجودِ سبد — همان سه انتخابِ صفحهٔ نرم‌افزارها:
/// تعدادِ کاربر، شرکتِ اضافه و نسخهٔ موبایل. پیش‌فرض «نسخهٔ دسکتاپ» است
/// (یک کاربر، بدونِ شرکتِ اضافه، بدونِ موبایل). قیمت را سرور از تنظیماتِ
/// دسته حساب می‌کند؛ هیچ مبلغی از کلاینت پذیرفته نمی‌شود.
/// </summary>
public sealed class CartLineConfigInput
{
    [Range(1, int.MaxValue, ErrorMessage = "تعداد کاربر باید حداقل ۱ باشد.")]
    public int Users { get; set; } = 1;

    [Range(0, 100, ErrorMessage = "شرکتِ اضافه باید بین ۰ و ۱۰۰ باشد.")]
    public int ExtraCompanies { get; set; }

    /// <summary>نسخهٔ اندروید (قیمتِ جدا).</summary>
    public bool IncludeAndroid { get; set; }

    /// <summary>نسخهٔ iOS (قیمتِ جدا).</summary>
    public bool IncludeIos { get; set; }
}

public sealed class ManualOrderLineInput
{
    [Required(ErrorMessage = "انتخابِ ماژول لازم است.")]
    public Guid ProductId { get; set; }

    /// <summary>طرحِ قیمت؛ اگر خالی باشد ارزان‌ترین طرحِ ماژول انتخاب می‌شود.</summary>
    public Guid? PlanId { get; set; }

    [Range(1, 99, ErrorMessage = "تعداد بین ۱ و ۹۹ است.")]
    public int Quantity { get; set; } = 1;

    /// <summary>کاربر برایِ هر شرکت (شاملِ کاربرِ قیمتِ پایه).</summary>
    [Range(1, int.MaxValue, ErrorMessage = "تعداد کاربر باید حداقل ۱ باشد.")]
    public int Users { get; set; } = 1;

    [Range(0, 100, ErrorMessage = "شرکتِ اضافه بین ۰ و ۱۰۰ است.")]
    public int ExtraCompanies { get; set; }

    public bool IncludeAndroid { get; set; }

    public bool IncludeIos { get; set; }

    /// <summary>
    /// دورهٔ ابریِ همین قلم در سفارشِ دستی: ۰ = لوکال، ۱ = ماهانه، ۱۲ = سالانه.
    /// خالی‌بودن یعنی لوکال.
    /// </summary>
    public int CloudMonths { get; set; }

    /// <summary>
    /// مبلغِ واحدِ توافقی (تومان). خالی یعنی «با موتورِ قیمتِ سایت حساب کن»؛
    /// صفر یعنی «رایگان/هدیه».
    /// </summary>
    [Range(0, 10_000_000_000, ErrorMessage = "مبلغِ واحد معتبر نیست.")]
    public decimal? UnitPriceToman { get; set; }
}

/// <summary>نتیجهٔ تسویه — سفارشِ ساخته‌شده و وضعیتِ پرداخت.</summary>
public sealed record CheckoutResultViewModel(
    OrderViewModel Order, bool PaymentSucceeded, string? Message);

/* =============================== سفارش =============================== */

public sealed record OrderItemViewModel(
    Guid Id, Guid ProductId, Guid PlanId, string ProductName, string PlanName,
    BillingType BillingType, decimal UnitPriceToman, int Quantity, decimal LineTotalToman,
    // پیکربندیِ خریداری‌شده (کاربر، شرکتِ اضافه، اندروید/iOS) + متنِ آمادهٔ نمایش
    int Users = 1, int ExtraCompanies = 0, bool IncludeAndroid = false, bool IncludeIos = false,
    string? Configuration = null,
    // عکسِ لحظه‌ایِ تخفیفِ کمپین — تاریخچهٔ کارتابلِ مشتری و مدیر
    decimal UnitPriceBeforeDiscountToman = 0, int DiscountPercent = 0,
    decimal DiscountToman = 0, string? CampaignTitle = null,
    /// <summary>دورهٔ ابری در لحظهٔ خرید: ۰ لوکال، ۱ ماهانه، ۱۲ سالانه.</summary>
    int CloudMonths = 0);

public sealed record OrderViewModel(
    Guid Id, string OrderNumber, Guid UserId, string? CustomerName, string? CustomerEmail,
    string? CustomerCompany, OrderStatus Status, decimal SubtotalToman, decimal DiscountToman,
    decimal TaxToman, decimal TotalToman, string Currency, string? DiscountCode, DateTime PlacedAt,
    string? BillingName, string? BillingCompany, string? BillingEmail, string? BillingCountry,
    string? Notes, IReadOnlyList<OrderItemViewModel> Items,
    PaymentViewModel? Payment, InvoiceViewModel? Invoice,
    decimal CampaignDiscountToman = 0,
    /// <summary>هزینهٔ نصب و راه‌اندازیِ ثبت‌شده در همین سفارش.</summary>
    decimal InstallationFeeToman = 0,
    IReadOnlyList<CategoryCapacityChargeView>? CategoryCapacities = null);

public sealed class UpdateOrderStatusInput
{
    public OrderStatus Status { get; set; } = OrderStatus.Paid;
    [MaxLength(400)] public string? Note { get; set; }
}

/* =============================== پرداخت =============================== */

public sealed record PaymentViewModel(
    Guid Id, Guid OrderId, string Provider, string Method, decimal AmountToman,
    PaymentStatus Status, string? TransactionRef, DateTime? PaidAt);

/* =============================== فاکتور =============================== */

public sealed record InvoiceViewModel(
    Guid Id, string InvoiceNumber, Guid OrderId, InvoiceStatus Status,
    DateTime IssuedAt, DateTime? DueAt, decimal TotalToman, decimal TaxToman,
    OrderViewModel? Order = null);

/* =============================== لایسنس =============================== */

public sealed record LicenseViewModel(
    Guid Id, string LicenseKey, Guid UserId, string? UserName, string? UserEmail,
    Guid ProductId, string ProductName, string ProductSlug, string? PlanName,
    int Seats, int ActivationsUsed, LicenseStatus Status, DateTime IssuedAt, DateTime? ExpiresAt);

/// <summary>عملیاتِ رویِ لایسنس: <c>renew</c>، <c>revoke</c>، <c>activate</c>.</summary>
public sealed class LicenseActionInput
{
    [Required(ErrorMessage = "نوعِ عملیات لازم است.")]
    [RegularExpression("^(renew|revoke|activate)$", ErrorMessage = "عملیات باید renew، revoke یا activate باشد.")]
    public string Action { get; set; } = "renew";

    [Range(0, 120)] public int Months { get; set; } = 12;
}

/* ============================== دریافت‌ها ============================== */

public sealed record DownloadViewModel(
    Guid Id, Guid ProductId, string ProductName, string ProductSlug, Guid? VersionId,
    string Version, string Kind, string FileName, int SizeMb, DateTime DownloadedAt,
    bool RequiresLicense, Guid? UserId = null);

public sealed record AvailableVersionViewModel(
    Guid Id, string Version, DateTime ReleasedAt, string Platform, int SizeMb,
    string FileName, string? InstallerUrl, string Notes);

public sealed record AvailableDownloadViewModel(
    Guid ProductId, string ProductName, string ProductSlug, string AccentColor,
    bool Licensed, IReadOnlyList<AvailableVersionViewModel> Versions);

public sealed class RecordDownloadInput
{
    [Required] public Guid ProductId { get; set; }
    public Guid? VersionId { get; set; }
    [MaxLength(32)] public string Kind { get; set; } = "installer";
}

/* ============================= تخفیف ============================= */

public sealed record DiscountCodeViewModel(
    Guid Id, string Code, string? Description, int PercentOff, int MaxRedemptions,
    int TimesRedeemed, DateTime? ExpiresAt, bool IsActive, DateTime CreatedAt);

public sealed class DiscountCodeInput
{
    [Required(ErrorMessage = "کدِ تخفیف لازم است.")]
    [MaxLength(64)]
    public string Code { get; set; } = "";

    [MaxLength(400)] public string? Description { get; set; }

    [Range(1, 100, ErrorMessage = "درصدِ تخفیف باید بین ۱ و ۱۰۰ باشد.")]
    public int PercentOff { get; set; }

    /// <summary>سقفِ استفاده؛ صفر یعنی بی‌نهایت.</summary>
    [Range(0, 1000000)] public int MaxRedemptions { get; set; } = 100;

    public DateTime? ExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
}
