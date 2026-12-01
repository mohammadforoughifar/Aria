using Northwind.Data.Common;

namespace Northwind.Data.Entities.Commerce;

/// <summary>
/// کمپینِ تخفیف به مناسبت‌هایِ مختلف (یلدا، نوروز، بلک‌فرایدی، سالگرد و…).
///
/// تفاوتِ آن با <see cref="DiscountCode"/> عمدی است:
/// <list type="bullet">
///   <item>کدِ تخفیف «کلِ سبد» را می‌گیرد و مشتری باید کد را وارد کند؛</item>
///   <item>کمپین رویِ «کالاهایِ مشخص» (محصول یا دسته) می‌نشیند، خودکار اعمال
///         می‌شود و بازهٔ زمانیِ شروع و پایان دارد.</item>
/// </list>
/// اگر چند کمپین یک کالا را بپوشانند، <b>بالاترین درصد</b> برنده است (به سودِ
/// مشتری) — نگاه کنید به <c>CampaignPricingService</c>.
/// </summary>
public class DiscountCampaign : EntityBase
{
    /// <summary>نامِ کمپین که به مشتری هم نشان داده می‌شود، مثلِ «یلدایِ ۱۴۰۴».</summary>
    public string Title { get; set; } = "";

    /// <summary>مناسبت — متنِ آزادِ مدیر برایِ گزارش‌گیری، مثلِ «یلدا» یا «بلک‌فرایدی».</summary>
    public string? Occasion { get; set; }

    /// <summary>درصدِ تخفیف، ۱ تا ۹۰.</summary>
    public int PercentOff { get; set; }

    /// <summary>
    /// سقفِ تخفیفِ هر واحد به تومان؛ <c>null</c> یعنی بی‌سقف.
    /// برایِ پک‌هایِ گران جلویِ تخفیفِ نجومی را می‌گیرد.
    /// </summary>
    public decimal? MaxDiscountPerUnitToman { get; set; }

    /// <summary>شروعِ اعتبار (UTC).</summary>
    public DateTime StartsAt { get; set; } = DateTime.UtcNow;

    /// <summary>پایانِ اعتبار (UTC).</summary>
    public DateTime EndsAt { get; set; } = DateTime.UtcNow.AddDays(7);

    public bool IsActive { get; set; } = true;

    /// <summary>آیا پک‌هایِ سازمانی (دستهٔ <c>bundles</c>) هم خودکار شامل شوند؟</summary>
    public bool IncludesBundles { get; set; } = true;

    /// <summary>
    /// اجازهٔ جمع‌شدن با کدِ تخفیف. پیش‌فرض روشن است: اول درصدِ کمپین رویِ کالا،
    /// بعد کدِ تخفیف رویِ مبلغِ باقی‌مانده (تصمیمِ محصولی، دورِ ۴۸).
    /// </summary>
    public bool StackWithCodes { get; set; } = true;

    /// <summary>یادداشتِ داخلیِ مدیر — به مشتری نشان داده نمی‌شود.</summary>
    public string? Note { get; set; }

    public ICollection<DiscountCampaignTarget> Targets { get; set; } = new List<DiscountCampaignTarget>();
}

/// <summary>
/// هدفِ کمپین: یا یک محصول، یا یک دسته — دقیقاً یکی از دو شناسه پر است.
/// </summary>
public class DiscountCampaignTarget : EntityBase
{
    public Guid CampaignId { get; set; }
    public DiscountCampaign? Campaign { get; set; }

    public Guid? ProductId { get; set; }
    public Guid? CategoryId { get; set; }
}
