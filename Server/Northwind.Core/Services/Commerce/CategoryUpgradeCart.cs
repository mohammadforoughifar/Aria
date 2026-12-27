using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Services.Common;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Commerce;

/// <summary>Only authenticated holders of a reviewed category entitlement can buy additional seats.</summary>
public static class CategoryUpgradeCart
{
    public static async Task<List<CartCategoryUpgrade>> LoadAsync(NorthwindDbContext db, Guid? userId, CancellationToken ct)
    {
        if (userId is null || userId == Guid.Empty) return new();
        return await db.CartCategoryUpgrades.Include(x => x.Category).Where(x => x.UserId == userId).ToListAsync(ct);
    }

    public static async Task<IReadOnlyList<CartCategoryUpgradeView>> DescribeAsync(
        NorthwindDbContext db, IReadOnlyList<CartCategoryUpgrade> upgrades, Guid? userId, CancellationToken ct)
    {
        if (userId is null || upgrades.Count == 0) return Array.Empty<CartCategoryUpgradeView>();
        var ids = upgrades.Select(x => x.CategoryId).ToArray();
        var capacities = await db.CategoryCapacities.AsNoTracking().Where(x => x.UserId == userId && ids.Contains(x.CategoryId))
            .ToDictionaryAsync(x => x.CategoryId, ct);
        var owned = (await (from item in db.OrderItems.AsNoTracking()
            join order in db.Orders.AsNoTracking() on item.OrderId equals order.Id
            join product in db.Products.AsNoTracking() on item.ProductId equals product.Id
            where order.UserId == userId && ids.Contains(product.CategoryId) &&
                (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Processing || order.Status == OrderStatus.Completed)
            select product.CategoryId).Distinct().ToListAsync(ct)).ToHashSet();
        return upgrades.Select(x => {
            var cap = capacities.GetValueOrDefault(x.CategoryId);
            var baseline = Math.Max(x.Category?.UsersIncluded ?? 1, cap?.Seats ?? 0);
            var invalid = !owned.Contains(x.CategoryId) || cap is null || cap.ReviewRequired || x.Category is null ||
                x.RequestedUsers <= baseline || x.RequestedUsers > Math.Max(x.Category.MaxUsers, baseline);
            return new CartCategoryUpgradeView(x.Id, x.CategoryId, x.Category?.Name ?? "", x.RequestedUsers, invalid);
        }).ToList();
    }

    public static async Task SetAsync(NorthwindDbContext db, Guid userId, Guid categoryId, int requestedUsers, CancellationToken ct)
    {
        var category = await db.Categories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == categoryId, ct)
            ?? throw new NotFoundException("دسته", categoryId);
        var owned = await (from item in db.OrderItems.AsNoTracking()
            join order in db.Orders.AsNoTracking() on item.OrderId equals order.Id
            join product in db.Products.AsNoTracking() on item.ProductId equals product.Id
            where order.UserId == userId && product.CategoryId == categoryId &&
                (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Processing || order.Status == OrderStatus.Completed)
            select item.Id).AnyAsync(ct);
        if (!owned) throw new BusinessRuleException("برای افزایش ظرفیت، خرید فعال این دسته لازم است.", "category_capacity_not_owned");
        var capacity = await db.CategoryCapacities.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId && x.CategoryId == categoryId, ct)
            ?? throw new BusinessRuleException("برای افزایش ظرفیت ابتدا باید خرید این دسته تأیید شود.", "category_capacity_not_owned");
        if (capacity.ReviewRequired)
            throw new BusinessRuleException("ظرفیت این دسته نیاز به بررسی پشتیبانی دارد.", "category_capacity_review_required");
        var baseline = Math.Max(category.UsersIncluded, capacity.Seats);
        if (requestedUsers <= baseline || requestedUsers > category.MaxUsers || requestedUsers > 1000)
            throw new BadRequestException("ظرفیت جدید باید بیشتر از ظرفیت فعلی و در محدودهٔ مجاز دسته باشد.", "capacity_upgrade_out_of_range");
        var row = await db.CartCategoryUpgrades.FirstOrDefaultAsync(x => x.UserId == userId && x.CategoryId == categoryId, ct);
        if (row is null) db.CartCategoryUpgrades.Add(new CartCategoryUpgrade { UserId = userId, CategoryId = categoryId, RequestedUsers = requestedUsers });
        else row.RequestedUsers = requestedUsers;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new BusinessRuleException("سبد هم‌زمان تغییر کرد؛ صفحه را تازه کنید و دوباره تلاش کنید.", "cart_upgrade_conflict"); }
    }

    public static async Task RemoveAsync(NorthwindDbContext db, Guid userId, Guid categoryId, CancellationToken ct)
    {
        var row = await db.CartCategoryUpgrades.FirstOrDefaultAsync(x => x.UserId == userId && x.CategoryId == categoryId, ct)
            ?? throw new NotFoundException("افزایش ظرفیت", categoryId);
        db.CartCategoryUpgrades.Remove(row);
        await db.SaveChangesAsync(ct);
    }
}
