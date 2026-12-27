using Northwind.Data.Common;

namespace Northwind.Data.Entities.Commerce;

/// <summary>Verified category-wide capacity; external licence activation remains manual.</summary>
public class CategoryCapacity : EntityBase
{
    public Guid UserId { get; set; }
    public Guid CategoryId { get; set; }
    public int Seats { get; set; }
    public bool ActivationPending { get; set; } = true;
    public bool ReviewRequired { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public Guid? ReviewedByUserId { get; set; }
}

/// <summary>Immutable category capacity and charge snapshot on a paid order.</summary>
public class OrderCategoryCapacity : EntityBase
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public int IncludedUsers { get; set; }
    public int PreviousCapacity { get; set; }
    public int ResultingCapacity { get; set; }
    public int AdditionalUsers { get; set; }
    public decimal PricePerUserToman { get; set; }
    public decimal AmountToman { get; set; }
}
