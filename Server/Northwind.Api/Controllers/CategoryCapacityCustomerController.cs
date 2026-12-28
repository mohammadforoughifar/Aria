using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Services.Commerce;
using Northwind.Core.Services.Security;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/account/category-capacities")]
public sealed class CategoryCapacityCustomerController(NorthwindDbContext db, ICurrentUser current) : ControllerBase
{
    public sealed record CapacityView(Guid CategoryId, string CategoryName, int IncludedUsers, int? Seats,
        int MaxUsers, decimal PricePerUserToman, bool RequiresReview, bool ActivationPending);

    [HttpGet]
    public async Task<IReadOnlyList<CapacityView>> List(CancellationToken ct)
    {
        var user = current.RequireId();
        var saved = await (from c in db.CategoryCapacities.AsNoTracking()
            join cat in db.Categories.AsNoTracking() on c.CategoryId equals cat.Id
            where c.UserId == user
            select new CapacityView(cat.Id, cat.Name, cat.UsersIncluded, c.Seats, int.MaxValue,
                cat.PricePerUserToman, c.ReviewRequired, c.ActivationPending)).ToListAsync(ct);
        var old = await (from item in db.OrderItems.AsNoTracking()
            join order in db.Orders.AsNoTracking() on item.OrderId equals order.Id
            join product in db.Products.AsNoTracking() on item.ProductId equals product.Id
            join cat in db.Categories.AsNoTracking() on product.CategoryId equals cat.Id
            where order.UserId == user && (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Processing || order.Status == OrderStatus.Completed)
            select new { cat.Id, cat.Name, cat.UsersIncluded, cat.MaxUsers, cat.PricePerUserToman }).Distinct().ToListAsync(ct);
        var owned = old.Select(x => x.Id).ToHashSet();
        saved = saved.Select(x => owned.Contains(x.CategoryId) ? x : x with { RequiresReview = true }).ToList();
        var found = saved.Select(x => x.CategoryId).ToHashSet();
        saved.AddRange(old.Where(x => !found.Contains(x.Id)).Select(x =>
            new CapacityView(x.Id, x.Name, x.UsersIncluded, null, int.MaxValue, x.PricePerUserToman, true, false)));
        return saved.OrderBy(x => x.CategoryName).ToList();
    }
}

[ApiController]
[Authorize]
[Route("api/v1/cart/category-upgrades")]
public sealed class CartCategoryUpgradeController(NorthwindDbContext db, ICurrentUser current, ICartService cart) : ControllerBase
{
    [HttpPut("{categoryId:guid}")]
    public async Task<CartViewModel> Set(Guid categoryId, [FromBody] CartCategoryUpgradeInput input, [FromQuery] string? sessionKey, CancellationToken ct)
    {
        var user = current.RequireId();
        await CategoryUpgradeCart.SetAsync(db, user, categoryId, input.RequestedUsers, ct);
        return await cart.GetAsync(sessionKey, user, ct: ct);
    }

    [HttpDelete("{categoryId:guid}")]
    public async Task<CartViewModel> Remove(Guid categoryId, [FromQuery] string? sessionKey, CancellationToken ct)
    {
        var user = current.RequireId();
        await CategoryUpgradeCart.RemoveAsync(db, user, categoryId, ct);
        return await cart.GetAsync(sessionKey, user, ct: ct);
    }
}
