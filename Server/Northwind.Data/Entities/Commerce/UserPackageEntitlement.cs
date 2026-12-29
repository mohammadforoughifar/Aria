using Northwind.Data.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Entities.Identity;
using Northwind.Data.Enums;

namespace Northwind.Data.Entities.Commerce;

/// <summary>
/// Single ownership record for one user in one package (category) for one
/// delivery type. Written only after a verified payment (stage 3); cart
/// quotes read it to credit already-owned platforms, products and capacity.
/// </summary>
public sealed class UserPackageEntitlement : EntityBase
{
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }
    public PackageDeliveryType DeliveryType { get; set; } = PackageDeliveryType.Local;
    // Owned platform bits: Web/Desktop=1, Android=2, iOS=4.
    public int Platforms { get; set; }
    // Resulting total capacity, not just the last purchase delta.
    public int Users { get; set; }
    public int Companies { get; set; }
    public PackageEntitlementStatus Status { get; set; } = PackageEntitlementStatus.Active;
    public ICollection<UserPackageEntitlementProduct> Products { get; set; } = new List<UserPackageEntitlementProduct>();
}
