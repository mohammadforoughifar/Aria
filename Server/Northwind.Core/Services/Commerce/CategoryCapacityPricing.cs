namespace Northwind.Core.Services.Commerce;

/// <summary>
/// Pure calculation for one customer's capacity in one category. This is not
/// an entitlement store and is not wired into checkout. Historical purchases
/// must be reviewed before their capacity is supplied as verifiedCapacity.
/// </summary>
public static class CategoryCapacityPricing
{
    public sealed record Quote(int IncludedUsers, int VerifiedCapacity, int RequestedCapacity,
        int AdditionalUsers, decimal AdditionalUsersToman);

    public static Quote Calculate(int includedUsers, int maxUsers, decimal pricePerAdditionalUser,
        int verifiedCapacity, IEnumerable<int> requestedCapacities)
    {
        ArgumentNullException.ThrowIfNull(requestedCapacities);
        if (includedUsers < 1) throw new ArgumentOutOfRangeException(nameof(includedUsers));
        // Legacy MaxUsers is retained in the signature for compatibility only.
        // Category capacity no longer has a configured upper limit.
        _ = maxUsers;
        if (pricePerAdditionalUser < 0) throw new ArgumentOutOfRangeException(nameof(pricePerAdditionalUser));
        if (verifiedCapacity < 0) throw new ArgumentOutOfRangeException(nameof(verifiedCapacity));

        var requested = requestedCapacities.ToArray();
        if (requested.Any(value => value < 1))
            throw new ArgumentOutOfRangeException(nameof(requestedCapacities));

        // Existing entitlements can exceed the current category maximum after an
        // administrator lowers it; never revoke or re-charge that entitlement.
        var baseline = Math.Max(includedUsers, verifiedCapacity);
        var desired = Math.Max(baseline, requested.DefaultIfEmpty(includedUsers).Max());
        var additional = desired - baseline;
        return new Quote(includedUsers, verifiedCapacity, desired, additional,
            checked(additional * pricePerAdditionalUser));
    }
}
