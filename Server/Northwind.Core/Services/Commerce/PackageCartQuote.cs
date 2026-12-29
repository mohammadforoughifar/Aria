using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;
using QuoteMath = Northwind.Core.Services.Commerce.PackageQuoteCalculator;

namespace Northwind.Core.Services.Commerce;

/// <summary>
/// Cart estimates only. Prices and ownership come from server-side catalog
/// and package entitlements; this never creates entitlements, alters legacy
/// totals or enables checkout.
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
            var owned = ownership.GetValueOrDefault((selection.CategoryId, selection.DeliveryType)) ?? new Ownership(0, 0, 0, new(), false);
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
                    selection.Platforms, selection.Users, selection.Companies, selection.DeliveryType))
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

    private static async Task<Dictionary<(Guid, int), Ownership>> LoadOwnershipAsync(
        NorthwindDbContext db, Guid[] categoryIds, Guid? userId, CancellationToken ct)
    {
        if (userId is null || userId == Guid.Empty) return new();
        // Ownership comes only from entitlements written after verified
        // payment. Legacy orders, licences and browser input grant nothing.
        var rows = await db.UserPackageEntitlements.AsNoTracking().Include(x => x.Products)
            .Where(x => x.UserId == userId && categoryIds.Contains(x.CategoryId)).ToListAsync(ct);
        var output = new Dictionary<(Guid, int), Ownership>();
        foreach (var group in rows.GroupBy(x => (x.CategoryId, (int)x.DeliveryType)))
        {
            int platforms = 0, users = 0, companies = 0;
            var products = new HashSet<Guid>();
            var review = false;
            foreach (var x in group)
            {
                if (x.Status == PackageEntitlementStatus.ReviewRequired) { review = true; continue; }
                if (x.Platforms <= 0 || (x.Platforms & ~7) != 0 || x.Users < 1 || x.Companies < 1 ||
                    x.Products.Any(p => p.ProductId == Guid.Empty))
                { review = true; continue; }
                platforms |= x.Platforms;
                users = Math.Max(users, x.Users);
                companies = Math.Max(companies, x.Companies);
                products.UnionWith(x.Products.Select(p => p.ProductId));
            }
            output[group.Key] = new Ownership(platforms, users, companies, products, review);
        }
        return output;
    }

    private static (decimal? Web, decimal? Android, decimal? Ios) Prices(Category c, int deliveryType)
        => deliveryType == 2
            ? (c.CloudWebPriceToman, c.CloudAndroidPriceToman, c.CloudIosPriceToman)
            : (c.PackageWebPriceToman, c.PackageAndroidPriceToman, c.PackageIosPriceToman);

    private static PackageCartQuoteView Calculate(Category category, PackageCartSelectionView selection, List<Product> products, Ownership owned, bool unknown)
    {
        var prices = Prices(category, selection.DeliveryType);
        // The admin-configured default platform is always part of the package;
        // any other selected platforms are additions on top of the base price.
        var effective = selection.Platforms | PackageCart.DefaultPlatform(category, selection.DeliveryType);
        var platformRows = new[] {
            (Bit: 1, Kind: QuoteMath.PlatformKind.Web, Price: prices.Web),
            (Bit: 2, Kind: QuoteMath.PlatformKind.Android, Price: prices.Android),
            (Bit: 4, Kind: QuoteMath.PlatformKind.Ios, Price: prices.Ios)
        }.Where(x => (effective & x.Bit) != 0).ToArray();
        var platforms = platformRows.Select(x => new QuoteMath.Platform(x.Kind,
            x.Price ?? throw new InvalidOperationException("Platform price missing"), (owned.Platforms & x.Bit) != 0)).ToArray();
        var productInputs = products.Select(p => new QuoteMath.Product(p.Id,
            selection.DeliveryType == 2 ? p.CloudBasePriceToman : p.BasePriceToman, owned.Products.Contains(p.Id))).ToArray();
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
            owned.Products.Contains(p.Id) ? 0m : selection.DeliveryType == 2 ? p.CloudBasePriceToman : p.BasePriceToman, owned.Products.Contains(p.Id))).ToList();
        var addonViews = quote.Addons.Select(a => {
            var source = addonInputs.Single(x => x.Key == a.Key);
            return new PackageAddonPriceView(a.Key, source.Included, a.Previous, source.Requested, a.Resulting, a.Additional, source.PricePerUnitToman, a.AmountToman);
        }).ToList();
        return new PackageCartQuoteView(unknown, platformViews, productViews, addonViews, quote.PlatformBaseToman,
            quote.ProductsToman, addonViews.Sum(a => a.AmountToman), quote.TotalToman);
    }
}
