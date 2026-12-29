using Northwind.Data.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Entities.Commerce;

namespace Northwind.Data.Entities.Cart;

/// <summary>
/// A package selection in a cart, not a priced order or entitlement. Product IDs
/// are stored without client-supplied prices; the checkout stage is not enabled.
/// </summary>
public sealed class PackageCartSelection : EntityBase
{
    public string SessionKey { get; set; } = "";
    public Guid? UserId { get; set; }

    /// <summary>
    /// When checkout starts, the selection is linked to its pending order and
    /// leaves the cart; verified-payment confirmation consumes and deletes it.
    /// Null while it is a plain cart row.
    /// </summary>
    public Guid? OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }
    // 1=Local (نصبی), 2=Cloud (ابری). Legacy rows are read as Local.
    public int DeliveryType { get; set; } = 1;
    public int Platforms { get; set; }
    public int Users { get; set; }
    public int Companies { get; set; }
    public string ProductIdsJson { get; set; } = "[]";
}
