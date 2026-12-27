using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Commerce;

/// <summary>Single server-side source of category capacity charges for cart and checkout.</summary>
public static class CategoryCartQuote
{
    public static async Task<IReadOnlyList<CategoryCapacityChargeView>> BuildAsync(
        NorthwindDbContext db, IReadOnlyList<CartItem> items, Guid? userId, CancellationToken ct,
        IReadOnlyList<CartCategoryUpgrade>? upgrades = null)
    {
        var selections = items.Where(x => x.PricingOrigin == CartPricingOrigin.CategoryShared && x.Plan?.Product?.Category is not null)
            .Select(x => (Category: x.Plan!.Product!.Category!, Users: x.Users)).ToList();
        if (upgrades is not null)
            selections.AddRange(upgrades.Where(x => x.Category is not null).Select(x => (x.Category!, x.RequestedUsers)));
        var groups = selections.GroupBy(x => x.Category.Id).ToList();
        if (groups.Count == 0) return Array.Empty<CategoryCapacityChargeView>();
        var ids = groups.Select(g => g.Key).ToArray();
        var capacities = userId is null ? new Dictionary<Guid, Northwind.Data.Entities.Commerce.CategoryCapacity>() :
            await db.CategoryCapacities.AsNoTracking().Where(x => x.UserId == userId && ids.Contains(x.CategoryId))
                .ToDictionaryAsync(x => x.CategoryId, ct);
        var oldCategories = userId is null ? new HashSet<Guid>() : (await (
            from oi in db.OrderItems.AsNoTracking()
            join o in db.Orders.AsNoTracking() on oi.OrderId equals o.Id
            join p in db.Products.AsNoTracking() on oi.ProductId equals p.Id
            where o.UserId == userId && ids.Contains(p.CategoryId) &&
                (o.Status == OrderStatus.Paid || o.Status == OrderStatus.Processing || o.Status == OrderStatus.Completed)
            select p.CategoryId).Distinct().ToListAsync(ct)).ToHashSet();

        var output = new List<CategoryCapacityChargeView>();
        foreach (var group in groups)
        {
            var category = group.First().Category;
            var savedCapacity = capacities.GetValueOrDefault(group.Key);
            var oldNeedsReview = savedCapacity?.ReviewRequired == true || (oldCategories.Contains(group.Key) && savedCapacity is null);
            var verified = savedCapacity?.Seats ?? 0;
            var quote = CategoryCapacityPricing.Calculate(Math.Max(1, category.UsersIncluded),
                Math.Max(category.UsersIncluded, category.MaxUsers), Math.Max(0, category.PricePerUserToman),
                verified, group.Select(x => Math.Max(category.UsersIncluded, x.Users)));
            output.Add(new CategoryCapacityChargeView(group.Key, category.Name, quote.IncludedUsers,
                Math.Max(quote.IncludedUsers, quote.VerifiedCapacity), quote.RequestedCapacity,
                quote.AdditionalUsers, category.PricePerUserToman, quote.AdditionalUsersToman, oldNeedsReview));
        }
        return output;
    }
}
