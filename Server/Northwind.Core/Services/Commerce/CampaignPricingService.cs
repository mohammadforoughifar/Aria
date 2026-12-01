using Microsoft.EntityFrameworkCore;
using Northwind.Core.Services.Common;
using Northwind.Core.Text;
using Northwind.Data.Entities.Commerce;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Commerce;

/// <summary>کالایی که برایش تخفیف پرسیده می‌شود.</summary>
/// <param name="ProductId">شناسهٔ محصول.</param>
/// <param name="CategoryId">شناسهٔ دستهٔ محصول.</param>
/// <param name="UnitPriceToman">قیمتِ واحد <b>پیش از</b> تخفیف (تومان).</param>
/// <param name="IsBundle">آیا پکِ سازمانی است (دستهٔ bundles)؟</param>
public sealed record CampaignProductRef(
    Guid ProductId, Guid CategoryId, decimal UnitPriceToman, bool IsBundle = false);

/// <summary>
/// نتیجهٔ تخفیف برایِ یک کالا — همان چیزی که سبد، تسویه، فاکتور و صفحه‌ها
/// باید نشان دهند. اگر تخفیفی نباشد <see cref="None"/> برمی‌گردد.
/// </summary>
public sealed record CampaignQuote(
    Guid? CampaignId,
    string? Title,
    string? Occasion,
    int PercentOff,
    decimal BaseUnitPriceToman,
    decimal UnitPriceToman,
    decimal DiscountPerUnitToman,
    DateTime? EndsAt,
    /// <summary>درصدِ دقیق (بدونِ گِرد) — برایِ حساب‌کردنِ همان تخفیف رویِ قیمت‌هایِ دیگرِ همین کالا (طرح‌ها).</summary>
    decimal ExactPercent = 0m,
    /// <summary>سقفِ تخفیفِ هر واحد که کمپین گذاشته بود.</summary>
    decimal? MaxDiscountPerUnitToman = null)
{
    public static CampaignQuote None(decimal baseUnitPriceToman = 0m) =>
        new(null, null, null, 0, baseUnitPriceToman, baseUnitPriceToman, 0m, null);

    public bool HasDiscount => DiscountPerUnitToman > 0m;

    /// <summary>
    /// قیمتِ نهاییِ یک قیمتِ دیگر از همین کالا (مثلاً طرحِ ۲۴ماهه) با همان
    /// درصد و همان قاعدهٔ گِرد. تنها راهِ مجاز برایِ نمایشِ قیمتِ طرح‌ها.
    /// </summary>
    public decimal NetOf(decimal basePriceToman)
    {
        if (!HasDiscount || basePriceToman <= 0m) return basePriceToman;

        var discount = basePriceToman * (ExactPercent / 100m);
        if (MaxDiscountPerUnitToman is { } cap && cap > 0m && discount > cap) discount = cap;

        var net = Money.FloorTo(basePriceToman - discount, 1000m);
        return net < 0m ? 0m : net;
    }
}

/// <summary>
/// تنها مرجعِ محاسبهٔ تخفیفِ کمپین در کلِ سیستم. هیچ‌جایِ دیگر نباید درصد را
/// دستی حساب کند؛ وگرنه سبد و فاکتور و صفحهٔ محصول عددهایِ متفاوت می‌دهند.
/// </summary>
public interface ICampaignPricingService
{
    Task<CampaignQuote> QuoteAsync(CampaignProductRef product, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, CampaignQuote>> QuoteManyAsync(
        IEnumerable<CampaignProductRef> products, CancellationToken ct = default);

    /// <summary>کمپین‌هایِ فعال در همین لحظه — برایِ نوار/نشانِ مناسبتی.</summary>
    Task<IReadOnlyList<DiscountCampaign>> ActiveCampaignsAsync(CancellationToken ct = default);
}

public sealed class CampaignPricingService : ICampaignPricingService
{
    /// <summary>گامِ گِردِ قیمتِ نهایی — تصمیمِ محصولیِ دورِ ۴۸: ۱٬۰۰۰ تومان، به سودِ مشتری.</summary>
    private const decimal RoundStep = 1000m;

    private readonly NorthwindDbContext _db;

    /* عکسِ لحظه‌ایِ کمپین‌هایِ فعال برایِ طولِ عمرِ همین درخواست (Scoped). */
    private List<DiscountCampaign>? _active;

    public CampaignPricingService(NorthwindDbContext db) => _db = db;

    public async Task<IReadOnlyList<DiscountCampaign>> ActiveCampaignsAsync(CancellationToken ct = default)
        => await LoadActiveAsync(ct);

    public async Task<CampaignQuote> QuoteAsync(CampaignProductRef product, CancellationToken ct = default)
    {
        var many = await QuoteManyAsync(new[] { product }, ct);
        return many.TryGetValue(product.ProductId, out var q) ? q : CampaignQuote.None(product.UnitPriceToman);
    }

    public async Task<IReadOnlyDictionary<Guid, CampaignQuote>> QuoteManyAsync(
        IEnumerable<CampaignProductRef> products, CancellationToken ct = default)
    {
        var list = products.ToList();
        var result = new Dictionary<Guid, CampaignQuote>();
        if (list.Count == 0) return result;

        var active = await LoadActiveAsync(ct);

        foreach (var p in list)
            result[p.ProductId] = active.Count == 0
                ? CampaignQuote.None(p.UnitPriceToman)
                : await QuoteOneAsync(p, active, ct);

        return result;
    }

    /* ------------------------------ درونی ------------------------------ */

    private async Task<CampaignQuote> QuoteOneAsync(
        CampaignProductRef p, List<DiscountCampaign> active, CancellationToken ct)
    {
        var winner = BestCampaignFor(p.ProductId, p.CategoryId, p.IsBundle, active);

        if (winner is null || p.UnitPriceToman <= 0m)
            return CampaignQuote.None(p.UnitPriceToman);

        var percentOfPrice = winner.PercentOff / 100m;
        var percentForDisplay = winner.PercentOff;

        /* پکِ سازمانی در حالتِ MemberModules: درصد از رویِ کمپینِ ماژول‌هایِ
           داخلش (وزن‌دار با قیمتِ هر ماژول) حساب می‌شود؛ اگر پک عضو نداشته
           باشد یا هیچ عضوی کمپین نگیرد، درصدِ خودِ پک می‌ماند. */
        if (p.IsBundle && await DiscountModeOfAsync(p.ProductId, ct) == BundleDiscountMode.MemberModules)
        {
            var weighted = await WeightedMemberPercentAsync(p.ProductId, active, ct);
            if (weighted is { } w && w > 0m)
            {
                percentOfPrice = w / 100m;
                percentForDisplay = (int)Math.Round(w);
            }
        }

        percentForDisplay = Math.Clamp(percentForDisplay, 1, 90);

        var exactDiscount = p.UnitPriceToman * percentOfPrice;

        // سقفِ اختیاریِ تخفیفِ هر واحد — جلویِ تخفیفِ نجومی رویِ پک‌هایِ گران.
        if (winner.MaxDiscountPerUnitToman is { } cap && cap > 0m && exactDiscount > cap)
            exactDiscount = cap;

        var net = Money.FloorTo(p.UnitPriceToman - exactDiscount, RoundStep);
        if (net < 0m) net = 0m;

        var discount = p.UnitPriceToman - net;
        if (discount <= 0m) return CampaignQuote.None(p.UnitPriceToman);

        // نام/مناسبت همان‌جا که از دیتابیس خوانده می‌شود فارسی می‌شود تا کارتِ
        // محصول، سبد و فاکتور یک متنِ واحد و فارسی نشان دهند.
        return new CampaignQuote(
            winner.Id, PersianTitles.Display(winner.Title), PersianTitles.Display(winner.Occasion), percentForDisplay,
            p.UnitPriceToman, net, discount, winner.EndsAt,
            percentOfPrice * 100m, winner.MaxDiscountPerUnitToman);
    }

    /// <summary>
    /// اگر چند کمپین یک کالا را بپوشانند، <b>بالاترین درصد</b> برنده است (به سودِ
    /// مشتری)؛ در درصدِ برابر، هدفِ دقیق‌تر مقدم است: محصول ← دسته ← پک.
    /// </summary>
    private static DiscountCampaign? BestCampaignFor(
        Guid productId, Guid categoryId, bool isBundle, List<DiscountCampaign> active)
    {
        DiscountCampaign? winner = null;
        var winnerRank = -1;

        foreach (var c in active)
        {
            var hitsProduct = c.Targets.Any(t => t.ProductId == productId);
            var hitsCategory = c.Targets.Any(t => t.CategoryId == categoryId);
            var hitsBundle = isBundle && c.IncludesBundles;

            if (!hitsProduct && !hitsCategory && !hitsBundle) continue;

            var rank = hitsProduct ? 2 : hitsCategory ? 1 : 0;

            if (winner is null || c.PercentOff > winner.PercentOff
                || (c.PercentOff == winner.PercentOff && rank > winnerRank))
            {
                winner = c;
                winnerRank = rank;
            }
        }

        return winner;
    }

    /// <summary>درصدِ مؤثرِ ماژول‌هایِ داخلِ یک پک، وزن‌دار با قیمتِ پایهٔ هر ماژول.</summary>
    private async Task<decimal?> WeightedMemberPercentAsync(
        Guid bundleProductId, List<DiscountCampaign> active, CancellationToken ct)
    {
        var members = await _db.BundleItems.AsNoTracking()
            .Where(b => b.BundleProductId == bundleProductId)
            .Select(b => new
            {
                b.ModuleProductId,
                b.Quantity,
                BasePrice = b.ModuleProduct!.BasePriceToman,
                b.ModuleProduct.CategoryId
            })
            .ToListAsync(ct);

        if (members.Count == 0) return null;

        decimal weightedSum = 0m, weightSum = 0m;

        foreach (var m in members)
        {
            var weight = Math.Max(1m, m.BasePrice) * Math.Max(1, m.Quantity);
            var best = BestCampaignFor(m.ModuleProductId, m.CategoryId, false, active);
            var percent = best?.PercentOff ?? 0;

            weightedSum += weight * percent;
            weightSum += weight;
        }

        return weightSum <= 0m ? null : Math.Round(weightedSum / weightSum, 4);
    }

    private async Task<BundleDiscountMode> DiscountModeOfAsync(Guid productId, CancellationToken ct)
        => await _db.Products.AsNoTracking()
            .Where(p => p.Id == productId)
            .Select(p => p.BundleDiscountMode)
            .FirstOrDefaultAsync(ct);

    private async Task<List<DiscountCampaign>> LoadActiveAsync(CancellationToken ct)
    {
        if (_active is not null) return _active;

        var now = DateTime.UtcNow;

        _active = await _db.DiscountCampaigns.AsNoTracking()
            .Include(c => c.Targets)
            .Where(c => c.IsActive && c.StartsAt <= now && c.EndsAt >= now)
            .OrderByDescending(c => c.PercentOff)
            .ToListAsync(ct);

        return _active;
    }
}
