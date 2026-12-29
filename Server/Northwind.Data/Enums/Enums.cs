namespace Northwind.Data.Enums;

// ترتیبِ اعضا عیناً همان ترتیبِ قراردادهای اشتراکیِ کلاینت است،
// چون روی سیم به‌صورتِ عدد سریال می‌شوند و هر جابه‌جایی معنا را عوض می‌کند.

public enum Role { Admin, Customer }

public enum ProductType { Module, DesktopApp, AddOn }

public enum PlanTier { SingleUser, MultiUser, Enterprise }

public enum BillingType { OneTime, Annual }

public enum OrderStatus { Pending, Paid, Processing, Completed, Refunded, Cancelled }

public enum PaymentStatus { Pending, Succeeded, Failed, Refunded }

public enum LicenseStatus { Active, Expired, Revoked }

public enum TicketStatus { Open, InProgress, WaitingCustomer, Resolved, Closed }

public enum TicketPriority { Low, Normal, High, Critical }

public enum ReviewStatus { Pending, Approved, Rejected }

public enum InvoiceStatus { Draft, Issued, Paid, Void }

public enum Audience { B2B, B2C, Both }

public enum AccountType { Individual, Organization }

/// <summary>
/// سکویی که محصول رویِ آن اجرا می‌شود. یک محصول می‌تواند چند سکو داشته باشد
/// (مثلاً هم ویندوز هم وب)، پس این enum پرچمی است و در پایگاه‌داده به‌صورتِ
/// یک عدد بیتی ذخیره می‌شود. اعداد عمداً ۱، ۲، ۴، ۸ هستند تا ترکیب‌ها
/// یکتا بمانند و «همه» = ۱۵ باشد (دورِ ۵۸).
/// </summary>
[Flags]
public enum PlatformKind
{
    None = 0,
    Windows = 1,
    Web = 2,
    Android = 4,
    Ios = 8,
    All = Windows | Web | Android | Ios
}

public enum DemoRequestStatus { New, Contacted, Qualified, Closed }

/* --------- چگونگی و وضعیتِ نصب توسطِ تیمِ پشتیبانی (دورِ ۱۷) --------- */

/// <summary>نصب حضوری (کارشناس سرِ سیستمِ مشتری) یا آنلاین (راه‌دوری).</summary>
public enum InstallationMethod { InPerson, Online }

/* --------- نوعِ تجربهٔ مشتری: متن، صدا یا ویدیو (دورِ ۳۱) --------- */

/// <summary>نوعِ محتوایِ «تجربهٔ مشتری»؛ مدیر در پنل انتخاب می‌کند.</summary>
public enum TestimonialKind { Text, Audio, Video }

/// <summary>
/// وضعیتِ بازبینیِ تجربه: مشتری که از پنلِ خودش می‌فرستد «در انتظار» است،
/// مدیر آن را تأیید یا رد می‌کند. تجربه‌ای که مدیر خودش ثبت کند از ابتدا
/// تأییدشده است.
/// </summary>
public enum TestimonialStatus { Pending, Approved, Rejected }

/// <summary>چرخهٔ کارِ یک درخواستِ نصب.</summary>
public enum InstallationStatus
{
    Pending,      // ثبت شده، منتظرِ هماهنگی
    Scheduled,    // زمان قطعی شده
    InProgress,   // کارشناس در حالِ نصب است
    Completed,    // نصب و راه‌اندازی تمام شد
    Canceled      // لغو شد (توسطِ مشتری یا پشتیبانی)
}

/// <summary>
/// پکِ سازمانی چطور تخفیف بگیرد:
/// <c>WholePack</c> = درصدِ کمپین رویِ قیمتِ خودِ پک؛
/// <c>MemberModules</c> = درصدِ مؤثر از رویِ کمپین‌هایِ ماژول‌هایِ داخلِ پک
/// (وزن‌دار بر پایهٔ قیمتِ هر ماژول) حساب و رویِ قیمتِ پک اعمال می‌شود.
/// </summary>
public enum BundleDiscountMode { WholePack, MemberModules }

/// <summary>
/// چرخهٔ کارِ یک درخواستِ آموزش: ثبت → تماس → زمان‌بندی → برگزاری/لغو.
/// </summary>
public enum TrainingStatus
{
    New,          // تازه ثبت شد، منتظرِ تماس
    Contacted,    // با مشتری صحبت شد، منتظرِ قطعی‌شدنِ زمان/قیمت
    Scheduled,    // زمان و مدرس قطعی شد
    Completed,    // دوره برگزار شد
    Canceled      // لغو شد (توسطِ مشتری یا آکادمی)
}

/// <summary>شکلِ برگزاریِ دوره.</summary>
public enum TrainingMode
{
    Online,     // آنلاینِ زنده
    InPerson,   // حضوری در محلِ مشتری
    Recorded    // ویدیوهایِ ضبط‌شده
}

/// <summary>سطحِ دوره.</summary>
public enum TrainingLevel { Beginner, Intermediate, Advanced, Manager }

/// <summary>نوعِ تحویلِ بسته: نصبی روی سیستمِ مشتری یا ابری.</summary>
public enum PackageDeliveryType { Local = 1, Cloud = 2 }

/// <summary>وضعیتِ دسترسیِ بستهٔ خریداری‌شدهٔ کاربر.</summary>
public enum PackageEntitlementStatus { Active = 1, ReviewRequired = 2 }

/// <summary>بازهٔ ساعتیِ دلخواه برایِ برگزاری.</summary>
public enum TrainingTimeSlot { Morning, Afternoon, Evening }
