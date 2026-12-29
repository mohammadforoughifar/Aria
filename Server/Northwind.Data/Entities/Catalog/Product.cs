using Northwind.Data.Common;
using Northwind.Data.Enums;

namespace Northwind.Data.Entities.Catalog;

/// <summary>یک نرم‌افزارِ قابلِ فروش.</summary>
public class Product : EntityBase
{
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string Description { get; set; } = "";

    public ProductType Type { get; set; } = ProductType.Module;
    public Audience Audience { get; set; } = Audience.Both;

    /// <summary>
    /// برچسبِ خوانایِ سکوها (مثلِ «ویندوز، وب»). از <see cref="Platforms"/>
    /// ساخته و نگه داشته می‌شود تا فهرست‌ها و جاهایِ ساده بدونِ تغییر بخوانند.
    /// </summary>
    public string Platform { get; set; } = "Windows";

    /// <summary>
    /// سکوهایِ واقعیِ محصول — پرچمی: ویندوز، وب، اندروید، iOS و هر ترکیبی از
    /// این‌ها. مرجعِ درست همین است؛ <see cref="Platform"/> فقط نمایش است.
    /// </summary>
    public PlatformKind Platforms { get; set; } = PlatformKind.Windows;
    public string Version { get; set; } = "1.0.0";

    /// <summary>قیمتِ پایه به تومان — عددِ صحیح، چون تومان واحدِ خرد ندارد.</summary>
    public decimal BasePriceToman { get; set; }

    public string AccentColor { get; set; } = "#1E3A8A";
    public string? HeroImage { get; set; }

    public bool IsFeatured { get; set; }
    public bool IsActive { get; set; } = true;
    public int TrialDays { get; set; } = 14;

    /// <summary>امتیازِ محبوبیت برایِ مرتب‌سازیِ «پرفروش‌ترین».</summary>
    public int Popularity { get; set; }

    /// <summary>ویژگی‌ها — در SQL Server به‌صورتِ ستونِ JSON ذخیره می‌شود.</summary>
    public List<string> Features { get; set; } = new();

    /// <summary>نیازمندی‌هایِ سیستم — ستونِ JSON.</summary>
    public List<string> Requirements { get; set; } = new();

    /// <summary>آدرسِ تصاویرِ گالری — ستونِ JSON.</summary>
    public List<string> Gallery { get; set; } = new();

    public string? DemoVideoUrl { get; set; }

    /* ---------------------- فروشِ ابری (دورِ ۵۶) ----------------------
       همان محصول می‌تواند به‌جایِ نصبِ لوکال، به‌صورتِ سرویسِ ابری
       (اشتراکِ ماهانه/سالانه) خریداری شود. قیمت‌ها از پنلِ مدیریت می‌آیند و
       هر عددی جداگانه است؛ خاموش‌بودنِ کلید یعنی این محصول فقط لوکال فروخته
       می‌شود و گزینهٔ ابری در صفحهٔ محصول دیده نمی‌شود.                */

    public bool CloudEnabled { get; set; }

    /// <summary>قیمتِ اشتراکِ ابری برایِ یک ماه (تومان).</summary>
    public decimal CloudMonthlyPriceToman { get; set; }

    /// <summary>قیمتِ اشتراکِ ابری برایِ یک سال (تومان) — معمولاً با تخفیف.</summary>
    public decimal CloudAnnualPriceToman { get; set; }

    /// <summary>قیمتِ پایهٔ محصول در بستهٔ ابری (تومان) — جدا از قیمتِ نصبی.</summary>
    public decimal CloudBasePriceToman { get; set; }

    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>نحوهٔ شرکتِ این پک در کمپین‌هایِ تخفیف (بی‌اثر برایِ ماژول‌هایِ معمولی).</summary>
    public BundleDiscountMode BundleDiscountMode { get; set; } = BundleDiscountMode.WholePack;

    /// <summary>ماژول‌هایِ داخلِ این پک — فقط برایِ محصولاتِ دستهٔ <c>bundles</c> معنا دارد.</summary>
    public ICollection<BundleItem> BundleItems { get; set; } = new List<BundleItem>();

    public ICollection<Plan> Plans { get; set; } = new List<Plan>();
    public ICollection<ProductVersion> Versions { get; set; } = new List<ProductVersion>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}
