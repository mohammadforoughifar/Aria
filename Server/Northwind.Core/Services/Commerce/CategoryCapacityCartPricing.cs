namespace Northwind.Core.Services.Commerce;

/// <summary>
/// Calculates one seat charge per category for a set of cart lines. Callers
/// must provide capacity verified for the authenticated buyer; unreviewed
/// historical purchases must not be silently converted into capacity.
/// This helper does not itself persist entitlements or charge an order.
/// </summary>
public static class CategoryCapacityCartPricing
{
    public sealed record CategoryPolicy(Guid CategoryId, int IncludedUsers, int MaxUsers,
        decimal PricePerAdditionalUser, int VerifiedCapacity);
    public sealed record CartSelection(Guid CategoryId, int RequestedUsers);
    public sealed record CategoryCharge(Guid CategoryId, int IncludedUsers, int PreviousCapacity,
        int ResultingCapacity, int AdditionalUsers, decimal AmountToman);

    public static IReadOnlyList<CategoryCharge> Calculate(
        IEnumerable<CartSelection> selections, IEnumerable<CategoryPolicy> policies)
    {
        ArgumentNullException.ThrowIfNull(selections);
        ArgumentNullException.ThrowIfNull(policies);
        var policyByCategory = policies.ToDictionary(p => p.CategoryId);
        var charges = new List<CategoryCharge>();
        foreach (var group in selections.GroupBy(s => s.CategoryId).OrderBy(g => g.Key))
        {
            if (group.Key == Guid.Empty || !policyByCategory.TryGetValue(group.Key, out var policy))
                throw new ArgumentException("Every cart category must have an authoritative pricing policy.", nameof(policies));
            var quote = CategoryCapacityPricing.Calculate(policy.IncludedUsers, policy.MaxUsers,
                policy.PricePerAdditionalUser, policy.VerifiedCapacity,
                group.Select(s => s.RequestedUsers));
            charges.Add(new CategoryCharge(group.Key, quote.IncludedUsers,
                Math.Max(quote.IncludedUsers, quote.VerifiedCapacity), quote.RequestedCapacity,
                quote.AdditionalUsers, quote.AdditionalUsersToman));
        }
        return charges;
    }
}
