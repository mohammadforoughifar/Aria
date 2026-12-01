using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Content;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Catalog;
using Northwind.Core.Services.Catalog;
using Northwind.Data.Entities.Commerce;
using Northwind.Data.Entities.Content;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;
using Northwind.Core.Services.Common;

namespace Northwind.Core.Services.Commerce;

public interface ICartService
{
    /// <summary>
    /// سبدِ همین خریدار. <paramref name="sessionKey"/> همان کلیدی است که کلاینت
    /// فرستاده و **قابلِ اعتماد نیست**؛ تنها برایِ پیداکردنِ سبدِ مهمانِ همان
    /// مرورگر به کار می‌رود و <see cref="CartSession"/> آن را می‌سنجد.
    /// </summary>
    Task<CartViewModel> GetAsync(string? sessionKey, Guid? userId, string? discountCode = null, CancellationToken ct = default);
    Task<CartViewModel> AddAsync(AddToCartInput input, Guid? userId, CancellationToken ct = default);
    Task<CartViewModel> UpdateQuantityAsync(string? sessionKey, Guid? userId, Guid itemId, int quantity, string? discountCode = null, CancellationToken ct = default);
    Task<CartViewModel> RemoveAsync(string? sessionKey, Guid? userId, Guid itemId, CancellationToken ct = default);
    Task ClearAsync(string? sessionKey, Guid? userId, CancellationToken ct = default);

    /// <summary>کدِ تخفیف را بررسی و مبالغِ سبد را با آن محاسبه می‌کند (بدونِ ذخیره).</summary>
    Task<CartViewModel> PreviewDiscountAsync(string? sessionKey, Guid? userId, string code, CancellationToken ct = default);
}

public sealed class CartService : ICartService
{
    private readonly NorthwindDbContext _db;
    private readonly IModulePricingService _pricing;

    public CartService(NorthwindDbContext db, IModulePricingService pricing)
    {
        _db = db;
        _pricing = pricing;
    }

    public async Task<CartViewModel> GetAsync(string? sessionKey, Guid? userId, string? discountCode = null, CancellationToken ct = default)
    {
        var items = await LoadItemsAsync(sessionKey, userId, ct);
        return await BuildAsync(sessionKey, userId, items, discountCode, ct);
    }

    public async Task<CartViewModel> AddAsync(AddToCartInput input, Guid? userId, CancellationToken ct = default)
    {
        // کلیدِ نوشتن همیشه از سمتِ سرور تعیین می‌شود (کاربر ← توکن، مهمان ← کلیدِ خودش).
        var sessionKey = CartSession.RequireWriteKey(input.SessionKey, userId);

        // مسیرِ پیکربندی: ماژول + تعدادِ کاربر + شرکتِ اضافه + اندروید/iOS
        if (input.ProductId is { } productId)
        {
            await AddConfiguredAsync(input, productId, sessionKey, userId, ct);
        }
        else if (input.PlanId is { } planId)
        {
            // مسیرِ قدیمی: طرحِ قیمت
            _ = await _db.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == planId, ct)
                ?? throw new NotFoundException("طرح", planId);

            var existing = await _db.CartItems.FirstOrDefaultAsync(c =>
                c.PlanId == planId && c.SessionKey == sessionKey && c.UserId == userId
                && c.ConfiguredUnitPriceToman == null, ct);

            if (existing is not null)
            {
                existing.Quantity = Math.Min(99, existing.Quantity + input.Quantity);
            }
            else
            {
                _db.CartItems.Add(new CartItem
                {
                    SessionKey = sessionKey,
                    UserId = userId,
                    PlanId = planId,
                    Quantity = Math.Clamp(input.Quantity, 1, 99)
                });
            }
        }
        else
        {
            throw new BadRequestException("برایِ افزودن به سبد، یا شناسهٔ طرح یا شناسهٔ ماژول لازم است.",
                "plan_or_product_required");
        }

        await _db.SaveChangesAsync(ct);
        var items = await LoadItemsAsync(sessionKey, userId, ct);
        return await BuildAsync(sessionKey, userId, items, null, ct);
    }

    /// <summary>
    /// ردیفِ سبد از رویِ پیکربندیِ مشتری. قیمتِ واحد همین‌جا و تنها از رویِ
    /// تنظیماتِ دسته در پایگاه‌داده حساب می‌شود.
    /// </summary>
    private async Task AddConfiguredAsync(AddToCartInput input, Guid productId,
        string sessionKey, Guid? userId, CancellationToken ct)
    {
        var product = await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Plans)
            .FirstOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw new NotFoundException("ماژول", productId);

        if (!product.IsActive)
            throw new BusinessRuleException("این ماژول در حالِ حاضر قابلِ خرید نیست.", "product_inactive");

        var category = product.Category
            ?? throw new BadRequestException("این ماژول به هیچ دسته‌ای وصل نیست.", "category_missing");

        var selection = new ModuleSelection
        {
            ProductId = product.Id,
            Users = input.Users,
            ExtraCompanies = input.ExtraCompanies,
            IncludeMobile = input.IncludeMobile
        };

        var price = _pricing.Calculate(product, category, selection);

        // ردیفِ سبد به یک طرحِ قیمت نیاز دارد؛ نخستین (ارزان‌ترین) طرحِ محصول
        // انتخاب می‌شود تا سبد و فاکتور همچنان به کاتالوگ وصل بمانند.
        var plan = product.Plans
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.PriceToman)
            .FirstOrDefault()
            ?? await EnsureDefaultPlanAsync(product, ct);

        var existing = await _db.CartItems.FirstOrDefaultAsync(c =>
            c.PlanId == plan.Id && c.SessionKey == sessionKey && c.UserId == userId
            && c.ConfiguredUnitPriceToman != null
            && c.Users == price.Users
            && c.ExtraCompanies == price.ExtraCompanies
            && c.IncludeMobile == price.IncludeMobile, ct);

        if (existing is not null)
        {
            existing.Quantity = Math.Min(99, existing.Quantity + input.Quantity);
            existing.ConfiguredUnitPriceToman = price.TotalToman;   // اگر مدیر قیمت را عوض کرده باشد
        }
        else
        {
            _db.CartItems.Add(new CartItem
            {
                SessionKey = sessionKey,
                UserId = userId,
                PlanId = plan.Id,
                Quantity = Math.Clamp(input.Quantity, 1, 99),
                Users = price.Users,
                ExtraCompanies = price.ExtraCompanies,
                IncludeMobile = price.IncludeMobile,
                ConfiguredUnitPriceToman = price.TotalToman
            });
        }
    }

    /// <summary>
    /// ماژولی که هیچ طرحی ندارد (مثلاً تازه در پنل ساخته شده) یک طرحِ پیش‌فرضِ
    /// «دسکتاپ» می‌گیرد تا سبد بتواند همان ماژول را نگه دارد.
    /// </summary>
    private async Task<Plan> EnsureDefaultPlanAsync(Product product, CancellationToken ct)
    {
        var plan = new Plan
        {
            ProductId = product.Id,
            Name = "دسکتاپ",
            Tier = PlanTier.SingleUser,
            BillingType = BillingType.OneTime,
            PriceToman = product.BasePriceToman,
            Seats = 1,
            LicenseMonths = 12,
            SortOrder = 0
        };

        _db.Plans.Add(plan);
        await _db.SaveChangesAsync(ct);
        product.Plans.Add(plan);
        return plan;
    }

    public async Task<CartViewModel> UpdateQuantityAsync(string? sessionKey, Guid? userId, Guid itemId, int quantity, string? discountCode = null, CancellationToken ct = default)
    {
        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.Id == itemId, ct)
            ?? throw new NotFoundException("ردیفِ سبد", itemId);

        EnsureOwner(item, sessionKey, userId);

        if (quantity <= 0) _db.CartItems.Remove(item);
        else item.Quantity = Math.Min(99, quantity);

        await _db.SaveChangesAsync(ct);
        var items = await LoadItemsAsync(sessionKey, userId, ct);
        return await BuildAsync(sessionKey, userId, items, discountCode, ct);
    }

    public async Task<CartViewModel> RemoveAsync(string? sessionKey, Guid? userId, Guid itemId, CancellationToken ct = default)
    {
        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.Id == itemId, ct)
            ?? throw new NotFoundException("ردیفِ سبد", itemId);

        EnsureOwner(item, sessionKey, userId);
        _db.CartItems.Remove(item);
        await _db.SaveChangesAsync(ct);

        var items = await LoadItemsAsync(sessionKey, userId, ct);
        return await BuildAsync(sessionKey, userId, items, null, ct);
    }

    public async Task ClearAsync(string? sessionKey, Guid? userId, CancellationToken ct = default)
    {
        var items = await LoadItemsAsync(sessionKey, userId, ct);
        if (items.Count == 0) return;

        _db.CartItems.RemoveRange(items);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<CartViewModel> PreviewDiscountAsync(string? sessionKey, Guid? userId, string code, CancellationToken ct = default)
    {
        var items = await LoadItemsAsync(sessionKey, userId, ct);
        var cart = await BuildAsync(sessionKey, userId, items, null, ct);

        var discount = await ValidateDiscountAsync(code, cart.SubtotalToman, ct);

        var discountToman = discount is null ? 0m : Money.Round(cart.SubtotalToman * (discount.PercentOff / 100m));
        var tax = await TaxAsync(cart.SubtotalToman - discountToman, ct);

        return cart with
        {
            DiscountToman = discountToman,
            TaxToman = tax,
            TotalToman = cart.SubtotalToman - discountToman + tax,
            DiscountCode = discount?.Code
        };
    }

    /* ------------------------------ درونی ------------------------------ */

    /// <summary>
    /// آیا این ردیف مالِ همین درخواست است؟ ردیفِ کاربرِ واردشده فقط با شناسهٔ خودش،
    /// ردیفِ مهمان فقط با کلیدِ مهمانِ خودِ همین کلاینت.
    /// </summary>
    private static void EnsureOwner(CartItem item, string? sessionKey, Guid? userId)
    {
        if (userId is { } id && id != Guid.Empty && item.UserId == id) return;

        var guestKey = CartSession.GuestReadKey(sessionKey);
        if (item.UserId is null && guestKey is not null && item.SessionKey == guestKey) return;

        throw new ForbiddenException("این ردیف به سبدِ شما تعلق ندارد.");
    }

    /// <summary>
    /// ردیف‌هایِ همین سبد — و بس.
    /// · کاربرِ واردشده: ردیف‌هایِ خودش + ردیف‌هایِ بی‌صاحبِ کلیدِ مهمانِ خودش (ادغامِ سبدِ پیش از ورود).
    /// · مهمان: فقط ردیف‌هایِ بی‌صاحبِ کلیدِ خودش؛ بی‌کلید = سبدِ خالی.
    /// هیچ‌گاه ردیف‌هایِ کاربرِ دیگر — حتی برایِ مدیر — خوانده نمی‌شوند.
    /// </summary>
    private async Task<List<CartItem>> LoadItemsAsync(string? sessionKey, Guid? userId, CancellationToken ct)
    {
        var guestKey = CartSession.GuestReadKey(sessionKey);

        IQueryable<CartItem> query = _db.CartItems
            .Include(c => c.Plan).ThenInclude(p => p!.Product).ThenInclude(pr => pr!.Category);

        if (userId is { } id && id != Guid.Empty)
            query = query.Where(c => c.UserId == id
                || (c.UserId == null && guestKey != null && c.SessionKey == guestKey));
        else if (guestKey is not null)
            query = query.Where(c => c.UserId == null && c.SessionKey == guestKey);
        else
            return new List<CartItem>();

        return await query.OrderBy(c => c.CreatedAt).ToListAsync(ct);
    }

    private async Task<CartViewModel> BuildAsync(string? sessionKey, Guid? userId, List<CartItem> items, string? discountCode, CancellationToken ct)
    {
        var rows = items
            .Where(i => i.Plan?.Product is not null)
            .Select(i =>
            {
                // ردیفِ پیکربندی‌شده قیمتِ خودش را دارد؛ ردیفِ طرح‌محور از Plan.
                var unit = i.ConfiguredUnitPriceToman ?? i.Plan!.PriceToman;

                string? summary = null;
                if (i.ConfiguredUnitPriceToman is not null)
                {
                    var parts = new List<string> { $"نسخهٔ دسکتاپ، {FaDigits.Of(i.Users)} کاربر" };
                    if (i.ExtraCompanies > 0)
                        parts.Add($"{FaDigits.Of(i.ExtraCompanies)} شرکتِ اضافه (هر شرکت {FaDigits.Of(i.Users)} کاربر)");
                    if (i.IncludeMobile) parts.Add("نسخهٔ موبایل (اندروید و iOS)");
                    summary = string.Join(" • ", parts);
                }

                return new CartItemViewModel(
                    i.Id, i.PlanId, i.Quantity, i.Plan!.ProductId,
                    i.Plan.Product!.Name, i.Plan.Product.Slug, i.Plan.Name,
                    i.Plan.Tier, i.Plan.BillingType, i.Plan.Product.AccentColor,
                    unit, unit * i.Quantity,
                    i.Users, i.ExtraCompanies, i.IncludeMobile, summary,
                    i.Plan.Product.Category?.Icon,
                    i.Plan.Product.Category?.Slug,
                    i.Plan.Product.Category?.Name);
            })
            .ToList();

        var subtotal = rows.Sum(r => r.LineTotalToman);

        DiscountCode? discount = null;
        if (!string.IsNullOrWhiteSpace(discountCode))
            discount = await ValidateDiscountAsync(discountCode, subtotal, ct);

        var discountToman = discount is null ? 0m : Money.Round(subtotal * (discount.PercentOff / 100m));
        var tax = await TaxAsync(subtotal - discountToman, ct);

        return new CartViewModel(
            CartIdFor(sessionKey, userId),
            rows,
            rows.Sum(r => r.Quantity),
            subtotal,
            discountToman,
            tax,
            subtotal - discountToman + tax,
            discount?.Code,
            "IRT");
    }

    private async Task<DiscountCode?> ValidateDiscountAsync(string code, decimal subtotal, CancellationToken ct)
    {
        var normalized = code.Trim().ToUpperInvariant();

        var discount = await _db.DiscountCodes.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code.ToUpper() == normalized, ct)
            ?? throw new BusinessRuleException("این کدِ تخفیف وجود ندارد.", "discount_not_found");

        if (!discount.IsActive)
            throw new BusinessRuleException("این کدِ تخفیف غیرفعال شده است.", "discount_inactive");

        if (discount.ExpiresAt is not null && discount.ExpiresAt < DateTime.UtcNow)
            throw new BusinessRuleException("این کدِ تخفیف منقضی شده است.", "discount_expired");

        if (discount.MaxRedemptions > 0 && discount.TimesRedeemed >= discount.MaxRedemptions)
            throw new BusinessRuleException("ظرفیتِ این کدِ تخفیف پر شده است.", "discount_exhausted");

        if (subtotal <= 0)
            throw new BusinessRuleException("برایِ اعمالِ کد، سبد نباید خالی باشد.", "cart_empty");

        return discount;
    }

    private async Task<decimal> TaxAsync(decimal taxableToman, CancellationToken ct)
    {
        var settings = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var bps = settings?.TaxRateBps ?? 0;
        return Money.Round(taxableToman * (bps / 10_000m));
    }

    /// <summary>شناسهٔ نمایشیِ سبد — سبد موجودیتِ پایدار نیست، پس شناسه از کلیدِ نشست ساخته می‌شود.</summary>
    internal static Guid CartIdFor(string? sessionKey, Guid? userId)
    {
        // شناسهٔ نمایشی هم بر پایهٔ کلیدِ سرورساخته است، نه آنچه کلاینت فرستاده.
        var seed = $"{CartSession.WriteKey(sessionKey, userId) ?? "anon"}|{userId}";
        var bytes = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(seed));
        return new Guid(bytes);
    }
}
