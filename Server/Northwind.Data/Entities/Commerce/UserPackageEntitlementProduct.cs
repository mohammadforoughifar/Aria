using Northwind.Data.Common;
using Northwind.Data.Entities.Catalog;

namespace Northwind.Data.Entities.Commerce;

/// <summary>One product owned inside a <see cref="UserPackageEntitlement"/>.</summary>
public sealed class UserPackageEntitlementProduct : EntityBase
{
    public Guid EntitlementId { get; set; }
    public UserPackageEntitlement? Entitlement { get; set; }
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
}
