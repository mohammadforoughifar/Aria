namespace Northwind.Core.Services.Commerce;

/// <summary>
/// Isolated package quote calculation, not wired into purchases. All prices and
/// ownership must come from trusted server-side records. Unknown historical
/// ownership requires support review before this calculation is used to bill.
/// </summary>
public static class PackageQuoteCalculator
{
    public enum PlatformKind { Web, Android, Ios }
    public sealed record Platform(PlatformKind Kind, decimal BasePriceToman, bool AlreadyPurchased);
    public sealed record Product(Guid Id, decimal PriceToman, bool AlreadyPurchased);
    public sealed record Addon(string Key, int Included, int Verified, int Requested, decimal PricePerUnitToman);
    public sealed record PlatformQuote(PlatformKind Kind, decimal AmountToman);
    public sealed record AddonQuote(string Key, int Previous, int Resulting, int Additional, decimal AmountToman);
    public sealed record Quote(IReadOnlyList<PlatformQuote> Platforms, decimal PlatformBaseToman, decimal ProductsToman,
        IReadOnlyList<AddonQuote> Addons, decimal TotalToman);

    // Each selected platform is charged once per package, never once per product.
    // Ownership is platform-specific: existing ownership of Web does not grant
    // Android or iOS. These semantics must be reviewed with the complete flow.
    public static Quote Calculate(IEnumerable<Platform> platforms, IEnumerable<Product> products, IEnumerable<Addon> addons)
    {
        ArgumentNullException.ThrowIfNull(platforms);
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(addons);
        var platformArray = platforms.ToArray();
        if (platformArray.Length == 0 || platformArray.Any(p => !Enum.IsDefined(p.Kind) || p.BasePriceToman < 0))
            throw new ArgumentException("Select at least one valid platform with a nonnegative price.", nameof(platforms));
        if (platformArray.Select(p => p.Kind).Distinct().Count() != platformArray.Length)
            throw new ArgumentException("Each selected platform can be charged only once per package.", nameof(platforms));

        var selections = products.ToArray();
        if (selections.Any(p => p.Id == Guid.Empty || p.PriceToman < 0))
            throw new ArgumentException("Products must have a valid ID and nonnegative price.", nameof(products));
        if (selections.Select(p => p.Id).Distinct().Count() != selections.Length)
            throw new ArgumentException("The same product cannot appear twice in a package quote.", nameof(products));

        var addonsArray = addons.ToArray();
        if (addonsArray.Any(a => string.IsNullOrWhiteSpace(a.Key) || a.Included < 0 || a.Verified < 0 ||
                                 a.Requested < 0 || a.PricePerUnitToman < 0))
            throw new ArgumentException("Addon quantities and prices must be nonnegative and keys nonempty.", nameof(addons));
        if (addonsArray.Select(a => a.Key).Distinct(StringComparer.Ordinal).Count() != addonsArray.Length)
            throw new ArgumentException("Each shared addon must occur only once per package.", nameof(addons));

        decimal platformTotal = 0;
        var platformQuotes = new List<PlatformQuote>(platformArray.Length);
        foreach (var platform in platformArray)
        {
            var amount = platform.AlreadyPurchased ? 0m : platform.BasePriceToman;
            platformTotal = checked(platformTotal + amount);
            platformQuotes.Add(new PlatformQuote(platform.Kind, amount));
        }
        decimal productTotal = 0;
        foreach (var product in selections)
            productTotal = checked(productTotal + (product.AlreadyPurchased ? 0m : product.PriceToman));
        var addonQuotes = new List<AddonQuote>(addonsArray.Length);
        decimal addonTotal = 0;
        foreach (var addon in addonsArray)
        {
            var previous = Math.Max(addon.Included, addon.Verified);
            var resulting = Math.Max(previous, addon.Requested);
            var additional = resulting - previous;
            var amount = checked(additional * addon.PricePerUnitToman);
            addonTotal = checked(addonTotal + amount);
            addonQuotes.Add(new AddonQuote(addon.Key, previous, resulting, additional, amount));
        }
        return new Quote(platformQuotes.AsReadOnly(), platformTotal, productTotal,
            addonQuotes.AsReadOnly(), checked(platformTotal + productTotal + addonTotal));
    }
}
