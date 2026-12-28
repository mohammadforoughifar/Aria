namespace Northwind.Core.Services.Commerce;

/// <summary>
/// In-memory order composition only. Not a checkout implementation. Prices,
/// customer ownership and category membership must be obtained and validated
/// by an authoritative backend before use in any real order.
/// </summary>
public static class PackageOrderQuoteCalculator
{
    public sealed record PackageInput(Guid CategoryId,
        IReadOnlyList<PackageQuoteCalculator.Platform> Platforms,
        IReadOnlyList<PackageQuoteCalculator.Product> Products,
        IReadOnlyList<PackageQuoteCalculator.Addon> Addons,
        bool RequiresOwnershipReview);
    public sealed record PackageResult(Guid CategoryId, PackageQuoteCalculator.Quote Quote);
    public sealed record OrderResult(IReadOnlyList<PackageResult> Packages, decimal TotalToman);

    public static OrderResult Calculate(IEnumerable<PackageInput> packages)
    {
        ArgumentNullException.ThrowIfNull(packages);
        var inputs = packages.ToArray();
        if (inputs.Any(p => p.CategoryId == Guid.Empty))
            throw new ArgumentException("A package must have a valid category.", nameof(packages));
        if (inputs.Select(p => p.CategoryId).Distinct().Count() != inputs.Length)
            throw new ArgumentException("A category must be quoted only once per order.", nameof(packages));
        if (inputs.Any(p => p.RequiresOwnershipReview))
            throw new InvalidOperationException("Prior package ownership must be reviewed before quoting an order.");

        var results = new List<PackageResult>(inputs.Length);
        decimal total = 0;
        foreach (var input in inputs)
        {
            var quote = PackageQuoteCalculator.Calculate(input.Platforms, input.Products, input.Addons);
            total = checked(total + quote.TotalToman);
            results.Add(new PackageResult(input.CategoryId, quote));
        }
        return new OrderResult(results.AsReadOnly(), total);
    }
}
