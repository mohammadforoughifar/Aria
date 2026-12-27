namespace Northwind.Data.Enums;

/// <summary>Price basis for a cart row. Legacy rows must not be guessed.</summary>
public enum CartPricingOrigin
{
    Legacy = 0,
    Plan = 1,
    Module = 2,
    CategoryShared = 3
}
