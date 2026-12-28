using Northwind.Core.Services.Commerce;
using static Northwind.Core.Services.Commerce.PackageQuoteCalculator;

static void Check(bool value, string name) { if (!value) throw new Exception(name); }
static void Invalid(Action action, string name)
{
    try { action(); } catch (ArgumentException) { return; }
    throw new Exception(name);
}
var a = new Product(Guid.NewGuid(), 1_000_000m, false);
var b = new Product(Guid.NewGuid(), 2_000_000m, false);
var web = new Platform(PlatformKind.Web, 500_000m, false);
var android = new Platform(PlatformKind.Android, 300_000m, false);
var ios = new Platform(PlatformKind.Ios, 400_000m, false);
var extras = new[] { new Addon("users", 30, 0, 35, 200_000m), new Addon("company", 1, 0, 3, 100_000m) };
var initial = Calculate(new[] { web, android, ios }, new[] { a, b }, extras);
Check(initial.PlatformBaseToman == 1_200_000m && initial.ProductsToman == 3_000_000m && initial.TotalToman == 5_400_000m, "platform prices charged once + products + shared addons");
var iosOnly = Calculate(new[] { ios }, new[] { a }, Array.Empty<Addon>());
Check(iosOnly.TotalToman == 1_400_000m, "ios alone, no other platform charges");
var twoPlatforms = Calculate(new[] { android, ios }, new[] { a }, Array.Empty<Addon>());
Check(twoPlatforms.PlatformBaseToman == 700_000m && twoPlatforms.TotalToman == 1_700_000m, "android and ios without web");
var androidOnly = Calculate(new[] { android }, new[] { a, b }, Array.Empty<Addon>());
Check(androidOnly.TotalToman == 3_300_000m && androidOnly.Platforms.Count == 1, "android alone, no web charge");
var webOwned = new Platform(PlatformKind.Web, 500_000m, true);
var again = Calculate(new[] { webOwned, android }, new[] { b }, new[] { new Addon("users", 30, 35, 38, 200_000m), new Addon("company", 1, 3, 3, 100_000m) });
Check(again.PlatformBaseToman == 300_000m && again.TotalToman == 2_900_000m, "existing web, new android, incremental addons");
var existingProduct = b with { AlreadyPurchased = true };
var platformUpgrade = Calculate(new[] { webOwned, android }, new[] { existingProduct }, Array.Empty<Addon>());
Check(platformUpgrade.ProductsToman == 0 && platformUpgrade.TotalToman == 300_000m, "adding Android to owned product does not repurchase product or web");
var unlimited = Calculate(new[] { webOwned }, Array.Empty<Product>(), new[] { new Addon("users", 1, 0, 50000, 1m) });
Check(unlimited.TotalToman == 49999m, "no configured user cap");
var retain = Calculate(new[] { webOwned }, Array.Empty<Product>(), new[] { new Addon("company", 1, 5, 2, 100m) });
Check(retain.Addons[0].Resulting == 5 && retain.TotalToman == 0, "retain prior verified quantity");
Invalid(() => Calculate(Array.Empty<Platform>(), new[] { a }, Array.Empty<Addon>()), "at least one platform required");
Invalid(() => Calculate(new[] { web, web }, new[] { a }, Array.Empty<Addon>()), "duplicate platform");
Invalid(() => Calculate(new[] { web }, new[] { a, a }, Array.Empty<Addon>()), "duplicate product");
Invalid(() => Calculate(new[] { web }, Array.Empty<Product>(), new[] { extras[0], extras[0] }), "duplicate shared addon");
Invalid(() => Calculate(new[] { new Platform(PlatformKind.Android, -1, false) }, new[] { a }, Array.Empty<Addon>()), "negative platform price");
try {
    Calculate(new[] { webOwned }, Array.Empty<Product>(), new[] { new Addon("users", 0, 0, int.MaxValue, decimal.MaxValue) });
    throw new Exception("arithmetic overflow accepted");
} catch (OverflowException) { }
var firstCategory = Guid.NewGuid();
var secondCategory = Guid.NewGuid();
var order = PackageOrderQuoteCalculator.Calculate(new[] {
    new PackageOrderQuoteCalculator.PackageInput(firstCategory, new[] { web }, new[] { a, b }, extras, false),
    new PackageOrderQuoteCalculator.PackageInput(secondCategory, new[] { android }, Array.Empty<Product>(), Array.Empty<Addon>(), false)
});
Check(order.Packages.Count == 2 && order.TotalToman == 5_000_000m, "two independent packages");
Invalid(() => PackageOrderQuoteCalculator.Calculate(new[] {
    new PackageOrderQuoteCalculator.PackageInput(firstCategory, new[] { web }, new[] { a }, extras, false),
    new PackageOrderQuoteCalculator.PackageInput(firstCategory, new[] { android }, new[] { b }, extras, false)
}), "duplicate category would double-charge shared items");
try {
    PackageOrderQuoteCalculator.Calculate(new[] {
        new PackageOrderQuoteCalculator.PackageInput(firstCategory, new[] { web }, new[] { a }, extras, true)
    });
    throw new Exception("unreviewed history must block billing");
} catch (InvalidOperationException ex) when (ex.Message.StartsWith("Prior package ownership")) { }
var activeProduct = new PackageSelectionValidator.ProductPolicy(a.Id, firstCategory, true,
    PackageSelectionValidator.Platforms.Web | PackageSelectionValidator.Platforms.Android);
PackageSelectionValidator.Validate(new PackageSelectionValidator.Selection(firstCategory,
    PackageSelectionValidator.Platforms.Android, new[] { a.Id }), new[] { activeProduct });
Invalid(() => PackageSelectionValidator.Validate(new PackageSelectionValidator.Selection(firstCategory,
    PackageSelectionValidator.Platforms.Ios, new[] { a.Id }), new[] { activeProduct }), "unsupported platform");
Invalid(() => PackageSelectionValidator.Validate(new PackageSelectionValidator.Selection(secondCategory,
    PackageSelectionValidator.Platforms.Android, new[] { a.Id }), new[] { activeProduct }), "wrong category");
Invalid(() => PackageSelectionValidator.Validate(new PackageSelectionValidator.Selection(firstCategory,
    PackageSelectionValidator.Platforms.Android, new[] { a.Id }), new[] { activeProduct with { IsActive = false } }), "inactive product");
Console.WriteLine("Package quote and selection validation: PASS");
