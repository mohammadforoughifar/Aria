using Microsoft.EntityFrameworkCore;
using Northwind.Core.Services.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Commerce;

/* ===================== پک‌هایِ سازمانی و تخفیفشان ===================== */

public sealed record BundleModuleViewModel(
    Guid ProductId, string Name, string Slug, decimal PriceToman, int Quantity);

public sealed record BundleViewModel(
    Guid ProductId, string Mode, IReadOnlyList<BundleModuleViewModel> Items);

public sealed class BundleModuleInput
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; } = 1;
}

public sealed class BundleInput
{
    /// <summary><c>WholePack</c> یا <c>MemberModules</c>.</summary>
    public string Mode { get; set; } = nameof(BundleDiscountMode.WholePack);

    public List<BundleModuleInput> Items { get; set; } = new();
}

public interface IBundleService
{
    Task<BundleViewModel> GetAsync(Guid productId, CancellationToken ct = default);
    Task<BundleViewModel> SaveAsync(Guid productId, BundleInput input, CancellationToken ct = default);
}

/// <summary>
/// ترکیبِ «پکِ سازمانی»: پک خودش یک محصول است و ماژول‌هایِ داخلش این‌جا
/// تعریف می‌شوند. از این ترکیب دو چیز استفاده می‌کند:
/// ۱) حالتِ <c>MemberModules</c> در تخفیف‌ها (درصدِ وزنی از ماژول‌ها)؛
/// ۲) نمایشِ «چه چیزهایی داخلِ پک است» در پنل.
/// </summary>
public sealed class BundleService : IBundleService
{
    private readonly NorthwindDbContext _db;

    public BundleService(NorthwindDbContext db) => _db = db;

    public async Task<BundleViewModel> GetAsync(Guid productId, CancellationToken ct = default)
    {
        var product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw new NotFoundException("محصول", productId);

        var items = await _db.BundleItems.AsNoTracking()
            .Where(b => b.BundleProductId == productId)
            .OrderBy(b => b.CreatedAt)
            .Select(b => new BundleModuleViewModel(
                b.ModuleProductId,
                b.ModuleProduct!.Name,
                b.ModuleProduct.Slug,
                b.ModuleProduct.BasePriceToman,
                b.Quantity))
            .ToListAsync(ct);

        return new BundleViewModel(productId, product.BundleDiscountMode.ToString(), items);
    }

    public async Task<BundleViewModel> SaveAsync(Guid productId, BundleInput input, CancellationToken ct = default)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw new NotFoundException("محصول", productId);

        if (!Enum.TryParse<BundleDiscountMode>(input.Mode, ignoreCase: true, out var mode))
            throw new BadRequestException("حالتِ تخفیفِ پک باید WholePack یا MemberModules باشد.", "bundle_mode_invalid");

        var moduleIds = input.Items.Select(i => i.ProductId).Distinct().ToList();

        if (moduleIds.Count > 0)
        {
            if (moduleIds.Contains(productId))
                throw new BadRequestException("پک نمی‌تواند خودش را دربربگیرد.", "bundle_self_reference");

            var found = await _db.Products.AsNoTracking()
                .Where(p => moduleIds.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct);

            var missing = moduleIds.Except(found).ToList();
            if (missing.Count > 0) throw new NotFoundException("ماژول", missing[0]);
        }

        if (input.Items.Count > 60)
            throw new BadRequestException("هر پک حداکثر ۶۰ ماژول می‌تواند داشته باشد.", "bundle_too_many");

        product.BundleDiscountMode = mode;
        product.UpdatedAt = DateTime.UtcNow;

        var existing = await _db.BundleItems.Where(b => b.BundleProductId == productId).ToListAsync(ct);
        _db.BundleItems.RemoveRange(existing);

        foreach (var item in input.Items.GroupBy(i => i.ProductId).Select(g => new
                 {
                     ProductId = g.Key,
                     Quantity = Math.Clamp(g.Sum(x => x.Quantity), 1, 99)
                 }))
        {
            _db.BundleItems.Add(new BundleItem
            {
                BundleProductId = productId,
                ModuleProductId = item.ProductId,
                Quantity = item.Quantity
            });
        }

        await _db.SaveChangesAsync(ct);
        return await GetAsync(productId, ct);
    }
}
