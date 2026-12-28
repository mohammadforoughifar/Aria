using Northwind.Core.Services.Commerce;

static void Check(bool condition, string name) { if (!condition) throw new Exception(name); }
static void Invalid(Action action, string name)
{
    try { action(); }
    catch (ArgumentOutOfRangeException) { return; }
    throw new Exception(name);
}
var included = CategoryCapacityPricing.Calculate(30, 100, 200_000m, 0, new[] { 30 });
Check(included.RequestedCapacity == 30 && included.AdditionalUsers == 0 && included.AdditionalUsersToman == 0, "included 30");
var shared = CategoryCapacityPricing.Calculate(30, 100, 200_000m, 0, new[] { 35, 35 });
Check(shared.AdditionalUsers == 5 && shared.AdditionalUsersToman == 1_000_000m, "charge once for same category");
var mixed = CategoryCapacityPricing.Calculate(30, 100, 200_000m, 0, new[] { 32, 35, 30 });
Check(mixed.AdditionalUsers == 5, "highest request not sum");
var prior = CategoryCapacityPricing.Calculate(30, 100, 200_000m, 35, new[] { 35 });
Check(prior.AdditionalUsers == 0 && prior.RequestedCapacity == 35, "previously verified capacity");
var upgrade = CategoryCapacityPricing.Calculate(30, 100, 200_000m, 35, new[] { 38 });
Check(upgrade.AdditionalUsers == 3 && upgrade.AdditionalUsersToman == 600_000m, "only incremental upgrade");
var lowered = CategoryCapacityPricing.Calculate(30, 32, 200_000m, 35, new[] { 32 });
Check(lowered.RequestedCapacity == 35 && lowered.AdditionalUsers == 0, "retain capacity above new maximum");
var aboveOldLimit = CategoryCapacityPricing.Calculate(30, 100, 1m, 0, new[] { 1001 });
Check(aboveOldLimit.RequestedCapacity == 1001 && aboveOldLimit.AdditionalUsers == 971, "no configured user maximum");
Invalid(() => CategoryCapacityPricing.Calculate(30, 100, -1m, 0, new[] { 30 }), "negative price");
Console.WriteLine("Category capacity calculations: PASS");

// Two product lines in one category result in a single charge; a second
// category is independent and uses its own included capacity and tariff.
var catA = Guid.NewGuid(); var catB = Guid.NewGuid();
var policies = new[] {
    new CategoryCapacityCartPricing.CategoryPolicy(catA, 30, 100, 200_000m, 0),
    new CategoryCapacityCartPricing.CategoryPolicy(catB, 10, 100, 50_000m, 12)
};
var grouped = CategoryCapacityCartPricing.Calculate(new[] {
    new CategoryCapacityCartPricing.CartSelection(catA, 35),
    new CategoryCapacityCartPricing.CartSelection(catA, 35),
    new CategoryCapacityCartPricing.CartSelection(catB, 14)
}, policies);
Check(grouped.Count == 2 && grouped.Single(x => x.CategoryId == catA).AmountToman == 1_000_000m,
    "two products should share a single category charge");
Check(grouped.Single(x => x.CategoryId == catB).AmountToman == 100_000m,
    "verified capacity and prices are per category");
try {
    CategoryCapacityCartPricing.Calculate(new[] { new CategoryCapacityCartPricing.CartSelection(Guid.NewGuid(), 30) }, policies);
    throw new Exception("unknown category accepted");
} catch (ArgumentException) { }
Console.WriteLine("Grouped cart capacity calculations: PASS");
