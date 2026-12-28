namespace Northwind.Core.Services.Commerce;

/// <summary>
/// Pure validation for a prospective package configuration. Not wired to an API
/// or checkout. Catalog membership and platform availability must be read from
/// trusted catalog data, never accepted from the buyer as authoritative.
/// </summary>
public static class PackageSelectionValidator
{
    [Flags]
    public enum Platforms { None = 0, Web = 1, Android = 2, Ios = 4 }
    public sealed record ProductPolicy(Guid Id, Guid CategoryId, bool IsActive, Platforms AvailablePlatforms);
    public sealed record Selection(Guid CategoryId, Platforms SelectedPlatforms, IReadOnlyList<Guid> ProductIds);

    public static void Validate(Selection selection, IEnumerable<ProductPolicy> catalog)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(selection.ProductIds);
        const Platforms supported = Platforms.Web | Platforms.Android | Platforms.Ios;
        if (selection.CategoryId == Guid.Empty) throw new ArgumentException("Category is required.", nameof(selection));
        if (selection.SelectedPlatforms == Platforms.None || (selection.SelectedPlatforms & ~supported) != 0)
            throw new ArgumentException("At least one supported platform is required.", nameof(selection));
        if (selection.ProductIds.Any(id => id == Guid.Empty) || selection.ProductIds.Distinct().Count() != selection.ProductIds.Count)
            throw new ArgumentException("Product selection contains an empty or duplicate ID.", nameof(selection));
        var products = catalog.ToDictionary(p => p.Id);
        foreach (var id in selection.ProductIds)
        {
            if (!products.TryGetValue(id, out var product) || !product.IsActive || product.CategoryId != selection.CategoryId)
                throw new ArgumentException("A selected product is unavailable or belongs to a different package.", nameof(selection));
            if ((product.AvailablePlatforms & selection.SelectedPlatforms) != selection.SelectedPlatforms)
                throw new ArgumentException("A selected product does not support all requested package platforms.", nameof(selection));
        }
    }
}
