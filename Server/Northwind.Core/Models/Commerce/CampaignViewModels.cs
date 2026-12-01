using System.ComponentModel.DataAnnotations;

namespace Northwind.Core.Models.Commerce;

/* ============================ کمپینِ تخفیف ============================ */

/// <summary>هدفِ کمپین برایِ نمایش در پنل — یا محصول یا دسته.</summary>
public sealed record CampaignTargetViewModel(
    Guid? ProductId, Guid? CategoryId, string Name, string? Slug, bool IsBundle);

public sealed record CampaignViewModel(
    Guid Id, string Title, string? Occasion, int PercentOff, decimal? MaxDiscountPerUnitToman,
    DateTime StartsAt, DateTime EndsAt, bool IsActive, bool IncludesBundles, bool StackWithCodes,
    string? Note, DateTime CreatedAt,
    /// <summary><c>active</c> | <c>scheduled</c> | <c>expired</c> | <c>off</c></summary>
    string Status,
    IReadOnlyList<CampaignTargetViewModel> Targets,
    /// <summary>کمپین‌هایِ فعالِ دیگری که همان کالاها را می‌پوشانند (هشدارِ تداخل).</summary>
    IReadOnlyList<string> Conflicts);

public sealed class CampaignInput
{
    [Required(ErrorMessage = "نامِ کمپین لازم است.")]
    [MaxLength(160, ErrorMessage = "نامِ کمپین حداکثر ۱۶۰ نویسه است.")]
    public string Title { get; set; } = "";

    /// <summary>مناسبت — متنِ آزاد، مثلِ «یلدا»، «نوروز»، «بلک‌فرایدی».</summary>
    [MaxLength(120)] public string? Occasion { get; set; }

    [Range(1, 90, ErrorMessage = "درصدِ تخفیف باید بین ۱ و ۹۰ باشد.")]
    public int PercentOff { get; set; }

    /// <summary>سقفِ تخفیفِ هر واحد؛ خالی یعنی بی‌سقف.</summary>
    [Range(0, 10_000_000_000, ErrorMessage = "سقفِ تخفیف معتبر نیست.")]
    public decimal? MaxDiscountPerUnitToman { get; set; }

    public DateTime StartsAt { get; set; } = DateTime.UtcNow;

    public DateTime EndsAt { get; set; } = DateTime.UtcNow.AddDays(7);

    public bool IsActive { get; set; } = true;

    /// <summary>پک‌هایِ سازمانی خودکار شامل شوند؟</summary>
    public bool IncludesBundles { get; set; } = true;

    public bool StackWithCodes { get; set; } = true;

    [MaxLength(600)] public string? Note { get; set; }

    /// <summary>محصولاتی که کمپین رویشان می‌نشیند.</summary>
    public List<Guid> ProductIds { get; set; } = new();

    /// <summary>دسته‌هایی که همهٔ محصولاتشان تخفیف می‌گیرند.</summary>
    public List<Guid> CategoryIds { get; set; } = new();
}

/// <summary>کمپینِ فعال برایِ ویترینِ سایت (نشانِ مناسبتی/قیمتِ خط‌خورده).</summary>
public sealed record ActiveCampaignViewModel(
    Guid Id, string Title, string? Occasion, int PercentOff,
    DateTime StartsAt, DateTime EndsAt, bool IncludesBundles,
    IReadOnlyList<Guid> ProductIds, IReadOnlyList<Guid> CategoryIds);
