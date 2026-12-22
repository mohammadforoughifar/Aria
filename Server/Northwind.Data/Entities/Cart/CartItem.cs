using Northwind.Data.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;

namespace Northwind.Data.Entities.Cart;

/// <summary>
/// یک ردیفِ سبدِ خرید. سبد برایِ کاربرِ مهمان با <see cref="SessionKey"/> و برایِ
/// کاربرِ واردشده با <see cref="UserId"/> شناخته می‌شود.
/// </summary>
public class CartItem : EntityBase
{
    public string SessionKey { get; set; } = "";
    public Guid? UserId { get; set; }

    public Guid PlanId { get; set; }
    public Plan? Plan { get; set; }

    public int Quantity { get; set; } = 1;

    /// <summary>How the item was selected; old ambiguous rows remain Legacy.</summary>
    public CartPricingOrigin PricingOrigin { get; set; } = CartPricingOrigin.Legacy;

    /* -------------------- پیکربندیِ ماژول در سبد --------------------
       مشتری رویِ صفحهٔ نرم‌افزارها تعدادِ کاربر، شرکتِ اضافه و نسخهٔ موبایل
       را انتخاب می‌کند. همان انتخاب‌ها این‌جا می‌مانند تا سبد، تسویه و فاکتور
       دقیقاً همان چیزی را نشان دهند که خریدار چیده است.                     */

    /// <summary>تعدادِ کاربر برایِ هر شرکت (پیش‌فرض: ۱).</summary>
    public int Users { get; set; } = 1;

    /// <summary>تعدادِ شرکتِ اضافه بر شرکتِ اصلی.</summary>
    public int ExtraCompanies { get; set; }

    /// <summary>نسخهٔ اندروید در این قلم خریداری شده است؟ (قیمتِ جدا)</summary>
    public bool IncludeAndroid { get; set; }

    /// <summary>نسخهٔ iOS در این قلم خریداری شده است؟ (قیمتِ جدا)</summary>
    public bool IncludeIos { get; set; }

    /// <summary>
    /// قیمتِ واحدِ محاسبه‌شده برایِ همین پیکربندی. اگر خالی باشد، ردیف از مسیرِ
    /// قدیمیِ طرح‌هایِ قیمت آمده و قیمتش از <c>Plan.PriceToman</c> خوانده می‌شود.
    /// </summary>
    public decimal? ConfiguredUnitPriceToman { get; set; }

    /// <summary>
    /// دورهٔ خریدِ ابری به ماه: ۰ = نصبِ لوکال (پیش‌فرض)، ۱ = اشتراکِ ماهانه،
    /// ۱۲ = اشتراکِ سالانه. هر مقدارِ دیگری نامعتبر است و در سرویس رد می‌شود.
    /// </summary>
    public int CloudMonths { get; set; }
}
