using Northwind.Data.Common;
using Northwind.Data.Entities.Identity;
using Northwind.Data.Enums;

namespace Northwind.Data.Entities.Commerce;

/// <summary>سفارش — سرآمدِ اقلام، پرداخت، فاکتور و لایسنس‌هایِ حاصل از آن.</summary>
public class Order : EntityBase
{
    /// <summary>شمارهٔ خوانا برایِ انسان، مثلِ <c>NW-1403-0007</c>.</summary>
    public string OrderNumber { get; set; } = "";

    // Nullable for historical orders; new order requests carry a durable client-generated key.
    public Guid? RequestId { get; set; }
    public string? RequestScopeHash { get; set; }
    public string? RequestPayloadHash { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    // مبالغ به تومان
    public decimal SubtotalToman { get; set; }

    /// <summary>جمعِ تخفیفِ کمپین‌ها (مناسبت‌ها) رویِ ردیف‌ها — پیش از کدِ تخفیف.</summary>
    public decimal CampaignDiscountToman { get; set; }

    /// <summary>تخفیفِ کدِ تخفیف؛ رویِ مبلغِ باقی‌مانده پس از کمپین حساب می‌شود.</summary>
    public decimal DiscountToman { get; set; }
    public decimal TaxToman { get; set; }

    /// <summary>
    /// هزینهٔ نصب و راه‌اندازیِ نسخهٔ لوکال — یک‌بار بر هر فاکتور، و صفر اگر
    /// مدیر آن را خاموش کرده باشد یا همهٔ ردیف‌ها ابری باشند. جدا ذخیره می‌شود
    /// تا فاکتورِ بعدی هم بتواند همان عدد را نشان دهد، نه عددِ امروزِ تنظیمات.
    /// </summary>
    public decimal InstallationFeeToman { get; set; }
    public decimal TotalToman { get; set; }

    /// <summary>کدِ ارز؛ پیش‌فرض تومانِ ایران.</summary>
    public string Currency { get; set; } = "IRT";

    public string? DiscountCode { get; set; }
    public DateTime PlacedAt { get; set; } = DateTime.UtcNow;

    /* ---------- اطلاعاتِ صورتحساب (برایِ فاکتورِ رسمی) ---------- */
    public AccountType AccountType { get; set; } = AccountType.Individual;
    public string? BillingName { get; set; }
    public string? BillingCompany { get; set; }
    public string BillingEmail { get; set; } = "";
    public string? BillingCountry { get; set; }
    public string? EconomicCode { get; set; }
    public string? NationalId { get; set; }
    public string? Notes { get; set; }

    public ICollection<OrderCategoryCapacity> CategoryCapacities { get; set; } = new List<OrderCategoryCapacity>();
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    public Payment? Payment { get; set; }
    public Invoice? Invoice { get; set; }
}
