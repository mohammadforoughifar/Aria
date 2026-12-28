using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Entities.Commerce;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;
using QuoteMath = Northwind.Core.Services.Commerce.PackageQuoteCalculator;

namespace Northwind.Core.Services.Commerce;

/// <summary>
/// Cart estimates only. Reads catalog and confirmed package snapshots from the
/// server; does not create entitlements, alter legacy totals or enable checkout.
/// </summary>
public static class PackageCartQuote
{
    private sealed record Ownership(int Platforms, int Users, int Companies, HashSet<Guid> Products, bool RequiresReview);

    public static async Task<IReadOnlyDictionary<Guid, (PackageCartQuoteView? Quote, string? Error)>> BuildAsync(
        NorthwindDbContext db, IReadOnlyList<PackageCartSelectionView> selections, Guid? userId, CancellationToken ct)
    {
        if (selections.Count == 0) return new Dictionary<Guid, (PackageCartQuoteView?, string?)>();
        var categoryIds = selections.Select(s => s.CategoryId).Distinct().ToArray();
        var productIds = selections.SelectMany(s => s.Products).Select(p => p.Id).Distinct().ToArray();
        var categories = await db.Categories.AsNoTracking().Where(c => categoryIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var ownership = await LoadOwnershipAsync(db, categoryIds, userId, ct);
        var result = new Dictionary<Guid, (PackageCartQuoteView?, string?)>();
        foreach (var selection in selections)
        {
            if (selection.RequiresReconfiguration || selection.HasCategoryConflict) continue;
            if (!categories.TryGetValue(selection.CategoryId, out var category)) continue;
            var owned = ownership.GetValueOrDefault(selection.CategoryId) ?? new Ownership(0, 0, 0, new(), false);
            if (owned.RequiresReview)
            {
                result[selection.Id] = (null, "سوابق این بسته نیاز به بررسی پشتیبانی دارد؛ قیمت فعلاً قابل محاسبه نیست.");
                continue;
            }
            try
            {
                var chosenProducts = selection.Products.Select(p => products[p.Id]).ToList();
                // Revalidate against the same catalog instances used by the quote;
                // DescribeAsync may have observed older product/category data.
                if (!PackageCart.Valid(category, chosenProducts, selection.Products.Select(p => p.Id).ToList(),
                    selection.Platforms, selection.Users, selection.Companies))
                    throw new InvalidOperationException("Selection changed while quoting");
                result[selection.Id] = (Calculate(category, selection, chosenProducts, owned, userId is null || userId == Guid.Empty), null);
            }
            catch (Exception ex) when (ex is ArgumentException or OverflowException or KeyNotFoundException or InvalidOperationException)
            {
                result[selection.Id] = (null, "قیمت این بسته در حال حاضر قابل محاسبه نیست؛ انتخاب‌ها و قیمت‌های دسته را بررسی کنید.");
            }
        }
        return result;
    }

    private static async Task<Dictionary<Guid, Ownership>> LoadOwnershipAsync(
        NorthwindDbContext db, Guid[] categoryIds, Guid? userId, CancellationToken ct)
    {
        if (userId is null || userId == Guid.Empty) return new();
        // No inference from legacy orders, licences or the browser. A successful
        // package order must create its own snapshot. Pending/failed orders grant nothing.
        var rows = await (from snapshot in db.OrderPackagePurchases.AsNoTracking()
                          join order in db.Orders.AsNoTracking() on snapshot.OrderId equals order.Id
                          join payment in db.Payments.AsNoTracking() on order.Id equals payment.OrderId into payments
                          from payment in payments.DefaultIfEmpty()
                          where order.UserId == userId && categoryIds.Contains(snapshot.CategoryId)
                          select new { Snapshot = snapshot, order.Status, PaymentStatus = payment == null ? (PaymentStatus?)null : payment.Status }).ToListAsync(ct);
        var output = new Dictionary<Guid, Ownership>();
        foreach (var group in rows.GroupBy(x => x.Snapshot.CategoryId))
        {
            int platforms = 0, users = 0, companies = 0;
            var products = new HashSet<Guid>();
            var review = false;
            foreach (var row in group)
            {
                if (row.Status is OrderStatus.Refunded or OrderStatus.Cancelled || row.PaymentStatus == PaymentStatus.Refunded)
                { review = true; continue; } // Later purchases may depend on refunded capacity.
                if (row.Status is not (OrderStatus.Paid or OrderStatus.Processing or OrderStatus.Completed) || row.PaymentStatus != PaymentStatus.Succeeded)
                    continue;
                var s = row.Snapshot;
                List<Guid>? ids;
                try { ids = JsonSerializer.Deserialize<List<Guid>>(s.ProductIdsJson); }
                catch (JsonException) { review = true; continue; }
                if (s.Platforms <= 0 || (s.Platforms & ~7) != 0 || s.Users < 1 || s.Companies < 1 ||
                    ids is null || ids.Count is < 1 or > 1000 || ids.Any(x => x == Guid.Empty) || ids.Distinct().Count() != ids.Count)
                { review = true; continue; }
                platforms |= s.Platforms;
                users = Math.Max(users, s.Users);
                companies = Math.Max(companies, s.Companies);
                products.UnionWith(ids);
            }
            output[group.Key] = new Ownership(platforms, users, companies, products, review);
        }
        return output;
    }

    private static PackageCartQuoteView Calculate(Category category, PackageCartSelectionView selection, List<Product> products, Ownership owned, bool unknown)
    {
        var platformRows = new[] {
            (Bit: 1, Kind: QuoteMath.PlatformKind.Web, Price: category.PackageWebPriceToman),
            (Bit: 2, Kind: QuoteMath.PlatformKind.Android, Price: category.PackageAndroidPriceToman),
            (Bit: 4, Kind: QuoteMath.PlatformKind.Ios, Price: category.PackageIosPriceToman)
        }.Where(x => (selection.Platforms & x.Bit) != 0).ToArray();
        var platforms = platformRows.Select(x => new QuoteMath.Platform(x.Kind,
            x.Price ?? throw new InvalidOperationException("Platform price missing"), (owned.Platforms & x.Bit) != 0)).ToArray();
        var productInputs = products.Select(p => new QuoteMath.Product(p.Id, p.BasePriceToman, owned.Products.Contains(p.Id))).ToArray();
        var addonInputs = new[] {
            new QuoteMath.Addon("users", Math.Max(1, category.UsersIncluded), owned.Users, selection.Users, category.PricePerUserToman),
            new QuoteMath.Addon("companies", Math.Max(1, category.CompaniesIncluded), owned.Companies, selection.Companies, category.PricePerExtraCompanyToman)
        };
        var quote = QuoteMath.Calculate(platforms, productInputs, addonInputs);
        var platformViews = quote.Platforms.Select(p => {
            var source = platformRows.Single(x => x.Kind == p.Kind);
            return new PackagePlatformPriceView(source.Bit, p.AmountToman, (owned.Platforms & source.Bit) != 0);
        }).ToList();
        var productViews = products.Select(p => new PackageProductPriceView(p.Id, p.Name,
            owned.Products.Contains(p.Id) ? 0m : p.BasePriceToman, owned.Products.Contains(p.Id))).ToList();
        var addonViews = quote.Addons.Select(a => {
            var source = addonInputs.Single(x => x.Key == a.Key);
            return new PackageAddonPriceView(a.Key, source.Included, a.Previous, source.Requested, a.Resulting, a.Additional, source.PricePerUnitToman, a.AmountToman);
        }).ToList();
        return new PackageCartQuoteView(unknown, platformViews, productViews, addonViews, quote.PlatformBaseToman,
            quote.ProductsToman, addonViews.Sum(a => a.AmountToman), quote.TotalToman);
    }
}
