using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Common;
using Northwind.Core.Text;
using Northwind.Data.Entities.Commerce;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Commerce;

public interface ICampaignService
{
    Task<PagedViewModel<CampaignViewModel>> ListAsync(ListQuery query, CancellationToken ct = default);
    Task<CampaignViewModel> GetAsync(Guid id, CancellationToken ct = default);
    Task<CampaignViewModel> CreateAsync(CampaignInput input, CancellationToken ct = default);
    Task<CampaignViewModel> UpdateAsync(Guid id, CampaignInput input, CancellationToken ct = default);
    Task<CampaignViewModel> SetActiveAsync(Guid id, bool active, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>کمپین‌هایِ همین لحظه فعال — برایِ ویترین.</summary>
    Task<IReadOnlyList<ActiveCampaignViewModel>> ActiveAsync(CancellationToken ct = default);

    /// <summary>گزارشِ «هر کمپین چقدر فروخت» از رویِ ردیف‌هایِ سفارش.</summary>
    Task<CampaignReportViewModel> ReportAsync(CancellationToken ct = default);
}

public sealed class CampaignService : ICampaignService
{
    private readonly NorthwindDbContext _db;

    public CampaignService(NorthwindDbContext db) => _db = db;

    public async Task<PagedViewModel<CampaignViewModel>> ListAsync(ListQuery query, CancellationToken ct = default)
    {
        query.Normalize();

        var total = await _db.DiscountCampaigns.CountAsync(ct);
        var rows = await _db.DiscountCampaigns.AsNoTracking()
            .Include(c => c.Targets)
            .OrderByDescending(c => c.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .ToListAsync(ct);

        var conflicts = await ConflictsAsync(rows, ct);
        var names = await TargetNamesAsync(rows, ct);

        var items = rows.Select(c => ToViewModel(c, names, conflicts.GetValueOrDefault(c.Id))).ToList();
        var pages = (int)Math.Ceiling(total / (double)query.PageSize);
        return new PagedViewModel<CampaignViewModel>(items,
            new PagedMetaViewModel(query.Page, query.PageSize, total, pages == 0 ? 1 : pages));
    }

    public async Task<CampaignViewModel> GetAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await LoadAsync(id, ct);
        var names = await TargetNamesAsync(new[] { entity }, ct);
        var conflicts = await ConflictsAsync(new[] { entity }, ct);
        return ToViewModel(entity, names, conflicts.GetValueOrDefault(id));
    }

    public async Task<CampaignViewModel> CreateAsync(CampaignInput input, CancellationToken ct = default)
    {
        Validate(input);

        if (await _db.DiscountCampaigns.AnyAsync(c => c.Title == input.Title.Trim(), ct))
            throw new ConflictException("کمپینی با این نام از قبل هست.", "campaign_exists");

        var entity = new DiscountCampaign
        {
            Title = input.Title.Trim(),
            Occasion = Nullify(input.Occasion),
            PercentOff = input.PercentOff,
            MaxDiscountPerUnitToman = input.MaxDiscountPerUnitToman,
            StartsAt = input.StartsAt.ToUniversalTime(),
            EndsAt = input.EndsAt.ToUniversalTime(),
            IsActive = input.IsActive,
            IncludesBundles = input.IncludesBundles,
            StackWithCodes = input.StackWithCodes,
            Note = Nullify(input.Note)
        };

        await ApplyTargetsAsync(entity, input, ct);

        _db.DiscountCampaigns.Add(entity);
        await _db.SaveChangesAsync(ct);

        return await GetAsync(entity.Id, ct);
    }

    public async Task<CampaignViewModel> UpdateAsync(Guid id, CampaignInput input, CancellationToken ct = default)
    {
        Validate(input);

        var entity = await LoadAsync(id, ct);

        if (await _db.DiscountCampaigns.AnyAsync(c => c.Title == input.Title.Trim() && c.Id != id, ct))
            throw new ConflictException("کمپینی با این نام از قبل هست.", "campaign_exists");

        entity.Title = input.Title.Trim();
        entity.Occasion = Nullify(input.Occasion);
        entity.PercentOff = input.PercentOff;
        entity.MaxDiscountPerUnitToman = input.MaxDiscountPerUnitToman;
        entity.StartsAt = input.StartsAt.ToUniversalTime();
        entity.EndsAt = input.EndsAt.ToUniversalTime();
        entity.IsActive = input.IsActive;
        entity.IncludesBundles = input.IncludesBundles;
        entity.StackWithCodes = input.StackWithCodes;
        entity.Note = Nullify(input.Note);
        entity.UpdatedAt = DateTime.UtcNow;

        await ApplyTargetsAsync(entity, input, ct);

        await _db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CampaignViewModel> SetActiveAsync(Guid id, bool active, CancellationToken ct = default)
    {
        var entity = await LoadAsync(id, ct);
        entity.IsActive = active;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await LoadAsync(id, ct);
        _db.DiscountCampaigns.Remove(entity);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ActiveCampaignViewModel>> ActiveAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        var rows = await _db.DiscountCampaigns.AsNoTracking()
            .Include(c => c.Targets)
            .Where(c => c.IsActive && c.StartsAt <= now && c.EndsAt >= now)
            .OrderByDescending(c => c.PercentOff)
            .ToListAsync(ct);

        /* نشانی‌ها برایِ پیوندِ نوارِ مناسبتی لازم است: دسته ← /catalog?cat=slug،
           و اگر کمپین فقط یک محصول باشد ← /products/slug. یک کوئری برایِ همه. */
        var productIds = rows.SelectMany(c => c.Targets).Where(t => t.ProductId is not null)
            .Select(t => t.ProductId!.Value).Distinct().ToList();
        var categoryIds = rows.SelectMany(c => c.Targets).Where(t => t.CategoryId is not null)
            .Select(t => t.CategoryId!.Value).Distinct().ToList();

        var productSlugs = await _db.Products.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Slug }).ToDictionaryAsync(x => x.Id, x => x.Slug, ct);

        var categorySlugs = await _db.Categories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Slug }).ToDictionaryAsync(x => x.Id, x => x.Slug, ct);

        return rows.Select(c =>
        {
            var products = c.Targets.Where(t => t.ProductId is not null).Select(t => t.ProductId!.Value).ToList();
            var categories = c.Targets.Where(t => t.CategoryId is not null).Select(t => t.CategoryId!.Value).ToList();

            return new ActiveCampaignViewModel(
                c.Id,
                PersianTitles.DisplayOr(c.Title, "تخفیفِ مناسبتی"),
                PersianTitles.Display(c.Occasion),
                c.PercentOff, c.StartsAt, c.EndsAt, c.IncludesBundles,
                products, categories,
                categories.Where(categorySlugs.ContainsKey).Select(id => categorySlugs[id]).ToList(),
                products.Count == 1 && categories.Count == 0 && productSlugs.TryGetValue(products[0], out var slug)
                    ? slug
                    : null);
        }).ToList();
    }

    public async Task<CampaignReportViewModel> ReportAsync(CancellationToken ct = default)
    {
        /* فقط سفارش‌هایی که پول گرفته‌اند شمرده می‌شوند؛ سفارشِ در انتظار یا
           لغوشده نباید «فروشِ کمپین» را بالا ببرد. */
        var counted = new[] { OrderStatus.Paid, OrderStatus.Processing, OrderStatus.Completed };

        var grouped = await _db.OrderItems.AsNoTracking()
            .Where(i => i.CampaignId != null && counted.Contains(i.Order!.Status))
            .GroupBy(i => i.CampaignId!.Value)
            .Select(g => new
            {
                CampaignId = g.Key,
                OrderCount = g.Select(x => x.OrderId).Distinct().Count(),
                UnitCount = g.Sum(x => x.Quantity),
                Gross = g.Sum(x => x.UnitPriceBeforeDiscountToman * x.Quantity),
                Discount = g.Sum(x => x.DiscountToman),
                Net = g.Sum(x => x.LineTotalToman),
                LastSale = g.Max(x => x.CreatedAt),
                SnapshotTitle = g.Max(x => x.CampaignTitle)
            })
            .ToListAsync(ct);

        var campaignIds = grouped.Select(g => g.CampaignId).ToList();

        var campaigns = await _db.DiscountCampaigns.AsNoTracking()
            .Where(c => campaignIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Title, c.Occasion, c.PercentOff, c.IsActive, c.StartsAt, c.EndsAt })
            .ToListAsync(ct);

        var rows = new List<CampaignReportRowViewModel>(grouped.Count);

        foreach (var g in grouped.OrderByDescending(x => x.Net))
        {
            var c = campaigns.FirstOrDefault(x => x.Id == g.CampaignId);

            rows.Add(new CampaignReportRowViewModel(
                g.CampaignId,
                c?.Title ?? g.SnapshotTitle ?? "کمپینِ حذف‌شده",
                c?.Occasion,
                c?.PercentOff ?? 0,
                c?.IsActive ?? false,
                c?.StartsAt ?? DateTime.MinValue,
                c?.EndsAt ?? DateTime.MinValue,
                g.SnapshotTitle,
                g.OrderCount, g.UnitCount, g.Gross, g.Discount, g.Net,
                g.LastSale == default ? null : DateTime.SpecifyKind(g.LastSale, DateTimeKind.Utc),
                c is null));
        }

        // فروشِ بدونِ کمپین — عددِ مقایسه‌ای برایِ مدیر.
        var nonCampaignNet = await _db.OrderItems.AsNoTracking()
            .Where(i => i.CampaignId == null && counted.Contains(i.Order!.Status))
            .SumAsync(i => (decimal?)i.LineTotalToman, ct) ?? 0m;

        return new CampaignReportViewModel(
            rows,
            rows.Count,
            rows.Sum(r => r.OrderCount),
            rows.Sum(r => r.UnitCount),
            rows.Sum(r => r.GrossToman),
            rows.Sum(r => r.DiscountToman),
            rows.Sum(r => r.NetToman),
            rows.Where(r => r.LastSaleAt is not null).Min(r => r.LastSaleAt),
            rows.Where(r => r.LastSaleAt is not null).Max(r => r.LastSaleAt),
            nonCampaignNet);
    }

    /* ------------------------------ درونی ------------------------------ */

    private static void Validate(CampaignInput input)
    {
        if (input.EndsAt <= input.StartsAt)
            throw new BadRequestException("پایانِ کمپین باید بعد از شروعِ آن باشد.", "campaign_window_invalid");

        if (input.ProductIds.Count == 0 && input.CategoryIds.Count == 0 && !input.IncludesBundles)
            throw new BadRequestException("کمپین باید دست‌کم یک محصول، یک دسته یا «پک‌هایِ سازمانی» را هدف بگیرد.",
                "campaign_target_required");

        if (input.PercentOff is < 1 or > 90)
            throw new BadRequestException("درصدِ تخفیف باید بین ۱ و ۹۰ باشد.", "campaign_percent_invalid");
    }

    private async Task<DiscountCampaign> LoadAsync(Guid id, CancellationToken ct)
        => await _db.DiscountCampaigns.Include(c => c.Targets).FirstOrDefaultAsync(c => c.Id == id, ct)
           ?? throw new NotFoundException("کمپینِ تخفیف", id);

    private async Task ApplyTargetsAsync(DiscountCampaign entity, CampaignInput input, CancellationToken ct)
    {
        var productIds = input.ProductIds.Distinct().ToList();
        var categoryIds = input.CategoryIds.Distinct().ToList();

        if (productIds.Count > 0)
        {
            var found = await _db.Products.AsNoTracking()
                .Where(p => productIds.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct);
            var missing = productIds.Except(found).ToList();
            if (missing.Count > 0)
                throw new NotFoundException("محصول", missing[0]);
        }

        if (categoryIds.Count > 0)
        {
            var found = await _db.Categories.AsNoTracking()
                .Where(c => categoryIds.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct);
            var missing = categoryIds.Except(found).ToList();
            if (missing.Count > 0)
                throw new NotFoundException("دسته", missing[0]);
        }

        /* اهدافِ قبلی پاک و از نو ساخته می‌شوند — ساده‌تر و قابلِ پیش‌بینی‌تر از
           تطبیقِ تفاضلی، و تعدادشان هم کوچک است. */
        _db.DiscountCampaignTargets.RemoveRange(entity.Targets);
        entity.Targets.Clear();

        foreach (var pid in productIds)
            entity.Targets.Add(new DiscountCampaignTarget { CampaignId = entity.Id, ProductId = pid });

        foreach (var cid in categoryIds)
            entity.Targets.Add(new DiscountCampaignTarget { CampaignId = entity.Id, CategoryId = cid });
    }

    /// <summary>نامِ محصول/دسته برایِ نمایش؛ یک کوئری برایِ همهٔ کمپین‌هایِ صفحه.</summary>
    private async Task<Dictionary<(Guid CampaignId, Guid? ProductId, Guid? CategoryId), CampaignTargetViewModel>>
        TargetNamesAsync(IEnumerable<DiscountCampaign> campaigns, CancellationToken ct)
    {
        var all = campaigns.SelectMany(c => c.Targets.Select(t => (c.Id, t))).ToList();
        if (all.Count == 0) return new();

        var productIds = all.Where(x => x.Item2.ProductId is not null).Select(x => x.Item2.ProductId!.Value).Distinct().ToList();
        var categoryIds = all.Where(x => x.Item2.CategoryId is not null).Select(x => x.Item2.CategoryId!.Value).Distinct().ToList();

        var products = await _db.Products.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.Slug, IsBundle = p.Category!.Slug == "bundles" })
            .ToListAsync(ct);

        var categories = await _db.Categories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Name, c.Slug })
            .ToListAsync(ct);

        var map = new Dictionary<(Guid, Guid?, Guid?), CampaignTargetViewModel>();

        foreach (var (campaignId, t) in all)
        {
            if (t.ProductId is { } pid)
            {
                var p = products.FirstOrDefault(x => x.Id == pid);
                map[(campaignId, pid, null)] = new CampaignTargetViewModel(
                    pid, null, p?.Name ?? "محصولِ حذف‌شده", p?.Slug, p?.IsBundle ?? false);
            }
            else if (t.CategoryId is { } cid)
            {
                var c = categories.FirstOrDefault(x => x.Id == cid);
                map[(campaignId, null, cid)] = new CampaignTargetViewModel(
                    null, cid, c?.Name ?? "دستهٔ حذف‌شده", c?.Slug, string.Equals(c?.Slug, "bundles", StringComparison.OrdinalIgnoreCase));
            }
        }

        return map;
    }

    /// <summary>
    /// تداخلِ کمپین‌ها: کمپین‌هایِ فعالِ دیگری که بازه‌شان با این یکی هم‌پوشانی
    /// دارد و دست‌کم یک هدفِ مشترک دارند. چون برنده «بالاترین درصد» است، مدیر
    /// باید بداند درصدش ممکن است اعمال نشود.
    /// </summary>
    private async Task<Dictionary<Guid, IReadOnlyList<string>>> ConflictsAsync(
        IReadOnlyList<DiscountCampaign> campaigns, CancellationToken ct)
    {
        var result = new Dictionary<Guid, IReadOnlyList<string>>();
        if (campaigns.Count == 0) return result;

        var others = await _db.DiscountCampaigns.AsNoTracking()
            .Include(c => c.Targets)
            .Where(c => c.IsActive)
            .ToListAsync(ct);

        foreach (var c in campaigns)
        {
            var productIds = c.Targets.Where(t => t.ProductId is not null).Select(t => t.ProductId!.Value).ToHashSet();
            var categoryIds = c.Targets.Where(t => t.CategoryId is not null).Select(t => t.CategoryId!.Value).ToHashSet();
            var list = new List<string>();

            foreach (var o in others)
            {
                if (o.Id == c.Id || !o.IsActive) continue;
                if (o.EndsAt < c.StartsAt || o.StartsAt > c.EndsAt) continue;    // بی‌هم‌پوشانیِ زمانی

                var sharesProduct = o.Targets.Any(t => t.ProductId is { } pid && productIds.Contains(pid));
                var sharesCategory = o.Targets.Any(t => t.CategoryId is { } cid && categoryIds.Contains(cid));
                if (sharesProduct || sharesCategory)
                    list.Add($"{o.Title} ({o.PercentOff}٪)");
            }

            if (list.Count > 0) result[c.Id] = list;
        }

        return result;
    }

    private static CampaignViewModel ToViewModel(
        DiscountCampaign c,
        Dictionary<(Guid, Guid?, Guid?), CampaignTargetViewModel> names,
        IReadOnlyList<string>? conflicts)
    {
        var now = DateTime.UtcNow;
        var status = !c.IsActive ? "off"
                   : c.StartsAt > now ? "scheduled"
                   : c.EndsAt < now ? "expired"
                   : "active";

        var targets = c.Targets
            .Select(t => names.GetValueOrDefault((c.Id, t.ProductId, t.CategoryId)))
            .Where(t => t is not null)
            .Select(t => t!)
            .ToList();

        return new CampaignViewModel(
            c.Id, c.Title, c.Occasion, c.PercentOff, c.MaxDiscountPerUnitToman,
            c.StartsAt, c.EndsAt, c.IsActive, c.IncludesBundles, c.StackWithCodes,
            c.Note, c.CreatedAt, status, targets, conflicts ?? Array.Empty<string>());
    }

    private static string? Nullify(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
