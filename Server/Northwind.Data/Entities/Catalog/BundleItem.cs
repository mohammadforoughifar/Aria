using Northwind.Data.Common;

namespace Northwind.Data.Entities.Catalog;

/// <summary>
/// یک ماژولِ داخلِ «پکِ سازمانی». پک خودش یک <see cref="Product"/> در دستهٔ
/// <c>bundles</c> است و اعضایش با این جدول به آن وصل می‌شوند.
///
/// چرا لازم است؟ چون حالتِ <c>MemberModules</c> می‌گوید تخفیفِ پک باید از رویِ
/// کمپینِ ماژول‌هایِ داخلش حساب شود، نه از یک درصدِ کلی رویِ کلِ پک.
/// </summary>
public class BundleItem : EntityBase
{
    /// <summary>پکِ سازمانی (خودش یک محصول است).</summary>
    public Guid BundleProductId { get; set; }
    public Product? BundleProduct { get; set; }

    /// <summary>ماژولی که داخلِ پک است.</summary>
    public Guid ModuleProductId { get; set; }
    public Product? ModuleProduct { get; set; }

    public int Quantity { get; set; } = 1;
}
