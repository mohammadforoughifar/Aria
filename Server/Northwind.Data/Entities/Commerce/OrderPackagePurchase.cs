using Northwind.Data.Common;
using Northwind.Data.Entities.Catalog;

namespace Northwind.Data.Entities.Commerce;

/// <summary>
/// Future order package snapshot. Only an order service may write it, in the
/// same transaction as the authoritative order and payment state. A cart quote
/// is never a purchase. The existing checkout does not write this entity yet.
/// </summary>
public sealed class OrderPackagePurchase : EntityBase
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }
    // Package selection bits: Web/Desktop=1, Android=2, iOS=4.
    public int Platforms { get; set; }
    // Resulting total capacity after this order, not just the delta.
    public int Users { get; set; }
    public int Companies { get; set; }
    public string ProductIdsJson { get; set; } = "[]";
}
