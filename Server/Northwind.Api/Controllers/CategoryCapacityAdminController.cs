using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Security;
using Northwind.Data.Entities.Commerce;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Api.Controllers;

[ApiController]
[Route("api/v1/admin/category-capacities")]
[Authorize(Roles = "Admin")]
public sealed class CategoryCapacityAdminController(NorthwindDbContext db, ICurrentUser current) : ControllerBase
{
    public sealed record CapacityRow(Guid UserId, string UserName, string? Email, Guid CategoryId,
        string CategoryName, int? Seats, bool RequiresReview, bool ActivationPending);
    public sealed class ReviewInput
    {
        [Range(0, int.MaxValue)] public int Seats { get; set; }
        public bool ActivationPending { get; set; } = true;
    }

    [HttpGet]
    public async Task<IReadOnlyList<CapacityRow>> List(CancellationToken ct)
    {
        var existing = await (from c in db.CategoryCapacities.AsNoTracking()
            join u in db.Users.AsNoTracking() on c.UserId equals u.Id
            join category in db.Categories.AsNoTracking() on c.CategoryId equals category.Id
            select new CapacityRow(c.UserId, u.FullName, u.Email, c.CategoryId, category.Name,
                c.Seats, c.ReviewRequired, c.ActivationPending)).Take(500).ToListAsync(ct);
        var historic = await (from item in db.OrderItems.AsNoTracking()
            join order in db.Orders.AsNoTracking() on item.OrderId equals order.Id
            join product in db.Products.AsNoTracking() on item.ProductId equals product.Id
            join category in db.Categories.AsNoTracking() on product.CategoryId equals category.Id
            join user in db.Users.AsNoTracking() on order.UserId equals user.Id
            where order.Status == OrderStatus.Paid || order.Status == OrderStatus.Processing || order.Status == OrderStatus.Completed
            select new { user.Id, user.FullName, user.Email, CategoryId = category.Id, CategoryName = category.Name })
            .Distinct().Take(500).ToListAsync(ct);
        var found = existing.Select(x => (x.UserId, x.CategoryId)).ToHashSet();
        existing.AddRange(historic.Where(x => !found.Contains((x.Id, x.CategoryId)))
            .Select(x => new CapacityRow(x.Id, x.FullName, x.Email, x.CategoryId, x.CategoryName, null, true, false)));
        return existing.OrderByDescending(x => x.RequiresReview).ThenByDescending(x => x.ActivationPending).ToList();
    }

    [HttpPut("{userId:guid}/{categoryId:guid}")]
    public async Task<IActionResult> Review(Guid userId, Guid categoryId, ReviewInput input, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(x => x.Id == userId, ct) || !await db.Categories.AnyAsync(x => x.Id == categoryId, ct))
            throw new BadRequestException("مشتری یا دسته پیدا نشد.", "category_capacity_not_found");
        var capacity = await db.CategoryCapacities.FirstOrDefaultAsync(x => x.UserId == userId && x.CategoryId == categoryId, ct);
        if (capacity is null) { capacity = new CategoryCapacity { UserId = userId, CategoryId = categoryId }; db.CategoryCapacities.Add(capacity); }
        capacity.Seats = input.Seats;
        capacity.ReviewRequired = false;
        capacity.ActivationPending = input.ActivationPending;
        capacity.ReviewedAt = DateTime.UtcNow;
        capacity.ReviewedByUserId = current.RequireId();
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
