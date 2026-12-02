using Northwind.Data.Common;
using Northwind.Data.Enums;

namespace Northwind.Data.Entities.Commerce;

/// <summary>
/// ردیفِ سفارش. نامِ محصول و طرح عمداً تکرار (denormalized) شده‌اند تا فاکتورِ قدیمی
/// با تغییرِ نامِ محصول در آینده عوض نشود — رفتارِ استانداردِ اسنادِ مالی.
/// </summary>
public class OrderItem : EntityBase
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }

    public Guid ProductId { get; set; }
    public Guid PlanId { get; set; }

    public string ProductName { get; set; } = "";
    public string PlanName { get; set; } = "";

    public BillingType BillingType { get; set; }

    /// <summary>قیمتِ واحد <b>پیش از</b> تخفیفِ کمپین — برایِ نمایشِ «قیمتِ خط‌خورده» و گزارش.</summary>
    public decimal UnitPriceBeforeDiscountToman { get; set; }

    /// <summary>درصدِ تخفیفِ کمپین در لحظهٔ خرید (قفل‌شده؛ صفر = بدونِ کمپین).</summary>
    public int DiscountPercent { get; set; }

    /// <summary>مبلغِ تخفیفِ کمپین برایِ کلِ این ردیف (تعداد × تخفیفِ واحد).</summary>
    public decimal DiscountToman { get; set; }

    /// <summary>نامِ کمپین در لحظهٔ خرید؛ اگر کمپین بعداً حذف/تغییر کند، تاریخچه دست‌نخورده می‌ماند.</summary>
    public string? CampaignTitle { get; set; }

    /// <summary>شناسهٔ کمپین (برایِ گزارش‌هایِ «هر کمپین چقدر فروخت»).</summary>
    public Guid? CampaignId { get; set; }

    /// <summary>قیمتِ واحدِ نهاییِ پرداختیِ مشتری (پس از تخفیفِ کمپین).</summary>
    public decimal UnitPriceToman { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal LineTotalToman { get; set; }

    /* پیکربندیِ خریداری‌شده — برایِ فاکتور، گزارش و پشتیبانی. */
    public int Users { get; set; } = 1;
    public int ExtraCompanies { get; set; }
    /// <summary>نسخهٔ اندروید خریداری شد؟ (قیمتش جدا از iOS بود)</summary>
    public bool IncludeAndroid { get; set; }

    /// <summary>نسخهٔ iOS خریداری شد؟ (قیمتش جدا از اندروید بود)</summary>
    public bool IncludeIos { get; set; }

    /// <summary>دورهٔ ابری به ماه در لحظهٔ خرید: ۰ = لوکال، ۱ = ماهانه، ۱۲ = سالانه.</summary>
    public int CloudMonths { get; set; }
}
