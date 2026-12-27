using Northwind.Data.Common;
using Northwind.Data.Entities.Catalog;

namespace Northwind.Data.Entities.Cart;

/// <summary>Authenticated customer's requested category capacity, not a product purchase.</summary>
public sealed class CartCategoryUpgrade : EntityBase
{
    public Guid UserId { get; set; }
    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }
    public int RequestedUsers { get; set; }
}
