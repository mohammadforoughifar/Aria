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

    /// <summary>
    /// ویرایشِ پیکربندیِ یک ردیفِ سبد (کاربر، شرکتِ اضافه، نسخهٔ موبایل) —
    /// همان چیزی که در صفحهٔ نرم‌افزارها هنگامِ انتخابِ ماژول تنظیم می‌شد.
    /// قیمتِ واحد دوباره از تنظیماتِ دسته حساب می‌شود.
    /// </summary>
    Task<CartViewModel> UpdateLineConfigurationAsync(string? sessionKey, Guid? userId, Guid itemId,
        CartLineConfigInput input, string? discountCode = null, CancellationToken ct = default);
    Task<CartViewModel> RemoveAsync(string? sessionKey, Guid? userId, Guid itemId, CancellationToken ct = default);
    Task ClearAsync(string? sessionKey, Guid? userId, CancellationToken ct = default);

    /// <summary>کدِ تخفیف را بررسی و مبالغِ سبد را با آن محاسبه می‌کند (بدونِ ذخیره).</summary>
    Task<CartViewModel> PreviewDiscountAsync(string? sessionKey, Guid? userId, string code, CancellationToken ct = default);
}

public sealed class CartService : ICartService
{
    private readonly NorthwindDbContext _db;
    private readonly IModulePricingService _pricing;
    private readonly ICampaignPricingService _campaigns;

    public CartService(NorthwindDbContext db, IModulePricingService pricing,
        ICampaignPricingService campaigns)
    {
        _db = db;
        _pricing = pricing;
        _campaigns = campaigns;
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
            // Legacy plan IDs identify a product, never the price or seats.
            var productIdFromPlan = await _db.Plans.AsNoTracking()
                .Where(p => p.Id == planId).Select(p => (Guid?)p.ProductId).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("طرح", planId);
            await AddConfiguredAsync(input, productIdFromPlan, sessionKey, userId, ct);
        }
        else
        {
            throw new BadRequestException("برایِ افزودن به سبد، یا شناسهٔ طرح یا شناسهٔ ماژول لازم است.",
                "plan_or_product_required");
        }

        await SaveCartAsync(sessionKey, userId, ct);
        var items = await LoadItemsAsync(sessionKey, userId, ct);
        return await BuildAsync(sessionKey, userId, items, null, ct);
    }

    /// <summary>
    /// ردیفِ سبد با همان کلیدِ یکتایِ پایگاه‌داده:
    /// (نشست، طرح، کاربر، دورهٔ ابری). هر افزودنیِ دیگری به همین کلید «ادغام»
    /// می‌شود؛ وگرنه پایگاه‌داده دو ردیفِ هم‌کلید را رد می‌کند.
    /// </summary>
    private Task<CartItem?> FindLineAsync(string sessionKey, Guid planId, Guid? userId,
        int cloudMonths, CancellationToken ct)
        => _db.CartItems.FirstOrDefaultAsync(c =>
            c.SessionKey == sessionKey && c.PlanId == planId
            && c.UserId == userId && c.CloudMonths == cloudMonths, ct);

    /// <summary>
    /// ذخیرهٔ سبد با یک تورِ ایمنی: اگر ردیفِ هم‌کلید هم‌زمان (مثلاً با دو کلیکِ
    /// پشتِ‌سرِهم) ساخته شود، به‌جایِ ۵۰۰ یک‌بار ادغام می‌کنیم و دوباره ذخیره.
    /// اگر باز هم نشد، پیامِ فارسیِ روشن برمی‌گردد، نه استثنایِ خام.
    /// </summary>
    private async Task SaveCartAsync(string sessionKey, Guid? userId, CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
            return;
        }
        catch (DbUpdateException)
        {
            // ردیف‌هایِ تازه را نگه می‌داریم تا همان‌ها را با نسخهٔ ذخیره‌شده ادغام کنیم.
        }

        var pending = _db.ChangeTracker.Entries<CartItem>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .ToList();

        _db.ChangeTracker.Clear();

        try
        {
            foreach (var line in pending)
            {
                var stored = await FindLineAsync(line.SessionKey, line.PlanId, line.UserId,
                    line.CloudMonths, ct);

                if (stored is null)
                {
                    _db.CartItems.Add(line);
                    continue;
                }

                CartPricing.EnsureCompatibleOrigin(stored, line.PricingOrigin);
                stored.Quantity = Math.Min(99, stored.Quantity + line.Quantity);
                // A normal plan add only increments quantity; a retry must not
                // erase an existing plan's configured options or pricing origin.
                if (line.PricingOrigin is CartPricingOrigin.Module or CartPricingOrigin.CategoryShared || line.CloudMonths != 0)
                {
                    stored.Users = line.Users;
                    stored.ExtraCompanies = line.ExtraCompanies;
                    stored.IncludeAndroid = line.IncludeAndroid;
                    stored.IncludeIos = line.IncludeIos;
                    stored.ConfiguredUnitPriceToman = line.ConfiguredUnitPriceToman;
                }
            }

            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            throw new BusinessRuleException(
                "این قلم همین حالا به سبد اضافه شد؛ سبد را تازه کنید و دوباره امتحان کنید.",
                "cart_line_conflict");
        }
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

        /* فروشِ ابری (دورِ ۵۶): فقط سه دورهٔ مجاز، فقط برایِ محصولی که مدیر
           برایش قیمتِ ابری گذاشته است. قیمت را همین‌جا از خودِ محصول می‌خوانیم،
           هرگز از ورودیِ کلاینت.                                              */
        var cloudMonths = input.CloudMonths;

        if (!CloudPricing.IsValid(cloudMonths))
            throw new BadRequestException(
                "دورهٔ خریدِ ابری نامعتبر است؛ فقط «ماهانه»، «سالانه» یا «نصبِ لوکال» پذیرفته می‌شود.",
                "cloud_period_invalid");

        var cloudPrice = 0m;
        if (cloudMonths != 0)
        {
            if (!product.CloudEnabled)
                throw new BusinessRuleException(
                    "این محصول به‌صورتِ ابری ارائه نمی‌شود.", "cloud_not_available");

            cloudPrice = CloudPricing.UnitPrice(product, cloudMonths);

            if (cloudPrice <= 0)
                throw new BusinessRuleException(
                    "قیمتِ اشتراکِ ابریِ این محصول ثبت نشده است؛ با پشتیبانی تماس بگیرید.",
                    "cloud_price_missing");
        }

        if (cloudMonths != 0 && (input.ExtraCompanies != 0 || input.IncludeAndroid || input.IncludeIos))
            throw new BadRequestException("گزینه‌های شرکت و موبایل برای اشتراک ابری قابل انتخاب نیستند.", "cloud_options_invalid");
        var requestedUsers = Math.Max(category.UsersIncluded, input.Users);
        var verifiedSeats = userId is { } buyer ? await _db.CategoryCapacities.AsNoTracking()
            .Where(x => x.UserId == buyer && x.CategoryId == category.Id && !x.ReviewRequired)
            .Select(x => (int?)x.Seats).FirstOrDefaultAsync(ct) ?? 0 : 0;
        if (requestedUsers > Math.Max(category.MaxUsers, verifiedSeats))
            throw new BadRequestException("تعداد کاربران از سقف این دسته بیشتر است.", "users_out_of_range");
        var selection = new ModuleSelection
        {
            ProductId = product.Id,
            Users = Math.Min(requestedUsers, Math.Max(category.UsersIncluded, category.MaxUsers)),
            ExtraCompanies = input.ExtraCompanies,
            IncludeAndroid = input.IncludeAndroid,
            IncludeIos = input.IncludeIos
        };

        var price = _pricing.Calculate(product, category, selection);
        // User capacity is billed once per category, not in the product price.
        var productPrice = _pricing.Calculate(product, category, new ModuleSelection {
            ProductId = product.Id, Users = Math.Max(1, category.UsersIncluded),
            ExtraCompanies = input.ExtraCompanies, IncludeAndroid = input.IncludeAndroid, IncludeIos = input.IncludeIos });

        // ردیفِ سبد به یک طرحِ قیمت نیاز دارد؛ نخستین (ارزان‌ترین) طرحِ محصول
        // انتخاب می‌شود تا سبد و فاکتور همچنان به کاتالوگ وصل بمانند.
        var plan = product.Plans
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.PriceToman)
            .FirstOrDefault()
            ?? await EnsureDefaultPlanAsync(product, ct);

        /* ادغام بر پایهٔ کلیدِ یکتایِ پایگاه‌داده است، نه پیکربندی: برایِ یک
           (نشست، طرح، کاربر، دوره) تنها یک ردیف جا دارد. اگر کاربر همین طرح را
           با پیکربندیِ تازه‌ای بفرستد، «آخرین انتخاب» ملاک است و تعداد جمع
           می‌شود — این تنها رفتارِ ممکن است و ۵۰۰ نمی‌دهد.                  */
        var existing = await FindLineAsync(sessionKey, plan.Id, userId, cloudMonths, ct);

        // قیمتِ ردیف: ابری = قیمتِ دوره؛ لوکال = همان قیمتِ پیکربندی.
        var unitPrice = cloudMonths != 0 ? cloudPrice : productPrice.TotalToman;

        if (existing is not null)
        {
            CartPricing.EnsureCompatibleOrigin(existing, CartPricingOrigin.CategoryShared);
            existing.Quantity = Math.Min(99, existing.Quantity + input.Quantity);
            existing.Users = requestedUsers;
            existing.ExtraCompanies = price.ExtraCompanies;
            existing.IncludeAndroid = price.IncludeAndroid;
            existing.IncludeIos = price.IncludeIos;
            existing.ConfiguredUnitPriceToman = unitPrice;   // اگر مدیر قیمت را عوض کرده باشد
        }
        else
        {
            _db.CartItems.Add(new CartItem
            {
                SessionKey = sessionKey,
                UserId = userId,
                PlanId = plan.Id,
                PricingOrigin = CartPricingOrigin.CategoryShared,
                Quantity = Math.Clamp(input.Quantity, 1, 99),
                Users = requestedUsers,
                ExtraCompanies = price.ExtraCompanies,
                IncludeAndroid = price.IncludeAndroid,
                IncludeIos = price.IncludeIos,
                ConfiguredUnitPriceToman = unitPrice,
                CloudMonths = cloudMonths
            });
        }
    }

    /// <summary>
    /// ریزِ قیمتِ یک ردیف (دورِ ۶۳): پایه، کاربران، شرکت‌ها، اندروید، iOS — دقیقاً
    /// همان اجزایی که مبلغِ واحدِ همان ردیف را ساخته‌اند.
    /// <para>
    /// · ردیفِ ابری: ریز ندارد (قیمتش قیمتِ دوره است).
    /// · ردیفی که با «طرح» آمده (قیمتِ پیکربندی ندارد): همان مبلغِ طرح، پایه است.
    /// · ردیفِ پیکربندی‌شده: موتورِ قیمت با همان انتخاب‌ها دوباره اجزا را می‌دهد؛
    ///   اگر با قیمت‌هایِ تازه سازگار نبود، مبلغِ ذخیره‌شده تنها «پایه» می‌شود تا
    ///   هیچ‌وقت جمعِ اجزا از مبلغِ ردیف بیشتر/کمتر دیده نشود.
    /// </para>
    /// </summary>
    private (decimal Base, decimal Users, decimal Companies, decimal Android, decimal Ios) BreakdownOf(
        Product product, CartItem item, decimal unitPrice)
    {
        if (item.CloudMonths != 0)
            return (0m, 0m, 0m, 0m, 0m);

        if (item.ConfiguredUnitPriceToman is null)
            return (unitPrice, 0m, 0m, 0m, 0m);

        if (product.Category is null)
            return (item.ConfiguredUnitPriceToman.Value, 0m, 0m, 0m, 0m);

        try
        {
            var p = CartPricing.Calculate(_pricing, product, product.Category, item.Plan!, item, new ModuleSelection
            {
                ProductId = product.Id,
                Users = item.Users,
                ExtraCompanies = item.ExtraCompanies,
                IncludeAndroid = item.IncludeAndroid,
                IncludeIos = item.IncludeIos
            });
            // A stored snapshot can differ after an administrator changes prices.
            if (p.TotalToman != unitPrice) return (unitPrice, 0m, 0m, 0m, 0m);
            return (p.BaseToman, p.UsersToman, p.CompaniesToman, p.AndroidToman, p.IosToman);
        }
        catch (Exception)
        {
            return (item.ConfiguredUnitPriceToman.Value, 0m, 0m, 0m, 0m);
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

    /// <summary>
    /// همان سه انتخابِ صفحهٔ نرم‌افزارها، این‌بار رویِ ردیفِ موجودِ سبد:
    /// «رویِ ماژول بزنید تا انتخاب شود؛ بعد کاربر، شرکتِ اضافه و نسخه‌ها را
    /// تنظیم کنید. پیش‌فرض، نسخهٔ دسکتاپ است.»
    /// </summary>
    public async Task<CartViewModel> UpdateLineConfigurationAsync(string? sessionKey, Guid? userId,
        Guid itemId, CartLineConfigInput input, string? discountCode = null, CancellationToken ct = default)
    {
        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.Id == itemId, ct)
            ?? throw new NotFoundException("ردیفِ سبد", itemId);

        EnsureOwner(item, sessionKey, userId);

        var product = await _db.Products
                .Include(p => p.Category).Include(p => p.Plans)
                .FirstOrDefaultAsync(p => p.Plans.Any(pl => pl.Id == item.PlanId), ct)
            ?? throw new NotFoundException("ماژول", item.PlanId);

        var category = product.Category
            ?? throw new BadRequestException("این ماژول به هیچ دسته‌ای وصل نیست.", "category_missing");

        // اعتبارسنجی و قیمت، هر دو در همین یک فراخوانی (خطاهایش فارسی و روشن است).
        var plan = product.Plans.First(p => p.Id == item.PlanId);
        var origin = CartPricing.EffectiveOrigin(item);
        if (origin != CartPricingOrigin.CategoryShared)
            throw new BusinessRuleException("این قلم قدیمی را حذف و دوباره اضافه کنید.", "cart_reconfigure_required");
        var requestedUsers = Math.Max(category.UsersIncluded, input.Users);
        var verifiedSeats = userId is { } buyer ? await _db.CategoryCapacities.AsNoTracking()
            .Where(x => x.UserId == buyer && x.CategoryId == category.Id && !x.ReviewRequired)
            .Select(x => (int?)x.Seats).FirstOrDefaultAsync(ct) ?? 0 : 0;
        if (requestedUsers > Math.Max(category.MaxUsers, verifiedSeats))
            throw new BadRequestException("تعداد کاربران از سقف این دسته بیشتر است.", "users_out_of_range");
        var selection = new ModuleSelection { ProductId = product.Id, Users = Math.Min(requestedUsers, Math.Max(category.UsersIncluded, category.MaxUsers)),
            ExtraCompanies = item.CloudMonths == 0 ? input.ExtraCompanies : 0,
            IncludeAndroid = item.CloudMonths == 0 && input.IncludeAndroid,
            IncludeIos = item.CloudMonths == 0 && input.IncludeIos };
        var price = _pricing.Calculate(product, category, selection);
        selection.Users = Math.Max(1, category.UsersIncluded);
        var productPrice = _pricing.Calculate(product, category, selection);

        item.PricingOrigin = origin;
        item.Users = requestedUsers;
        item.ExtraCompanies = price.ExtraCompanies;
        item.IncludeAndroid = price.IncludeAndroid;
        item.IncludeIos = price.IncludeIos;
        item.ConfiguredUnitPriceToman = item.CloudMonths == 0 ? productPrice.TotalToman : CloudPricing.UnitPrice(product, item.CloudMonths);

        var related = await LoadItemsAsync(sessionKey ?? item.SessionKey, userId, ct);
        foreach (var other in related.Where(x => x.PricingOrigin == CartPricingOrigin.CategoryShared && x.Plan?.Product?.CategoryId == category.Id))
            other.Users = requestedUsers;
        await SaveCartAsync(sessionKey ?? item.SessionKey, userId, ct);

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
        var upgrades = await CategoryUpgradeCart.LoadAsync(_db, userId, ct);
        if (items.Count == 0 && upgrades.Count == 0) return;
        _db.CartItems.RemoveRange(items);
        _db.CartCategoryUpgrades.RemoveRange(upgrades);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<CartViewModel> PreviewDiscountAsync(string? sessionKey, Guid? userId, string code, CancellationToken ct = default)
    {
        var items = await LoadItemsAsync(sessionKey, userId, ct);
        var cart = await BuildAsync(sessionKey, userId, items, null, ct);

        // کدِ تخفیف رویِ «باقی‌ماندهٔ پس از کمپین» می‌نشیند، نه رویِ جمعِ خام.
        var remainder = cart.SubtotalToman - cart.CampaignDiscountToman;
        var discount = await ValidateDiscountAsync(code, remainder, ct);

        var discountToman = discount is null ? 0m : Money.Round(remainder * (discount.PercentOff / 100m));
        var taxable = remainder - discountToman + cart.InstallationFeeToman;
        var tax = await TaxAsync(taxable, ct);

        return cart with
        {
            DiscountToman = discountToman,
            TaxToman = tax,
            TotalToman = taxable + tax,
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

    /// <summary>
    /// ساختِ سبد با قیمت‌هایِ نهایی. تخفیفِ کمپین و تخفیفِ کد **این‌جا و تنها
    /// این‌جا** حساب می‌شوند؛ هیچ عددی از کلاینت پذیرفته نمی‌شود.
    /// </summary>
    private async Task<CartViewModel> BuildAsync(string? sessionKey, Guid? userId, List<CartItem> items, string? discountCode, CancellationToken ct)
    {
        var priced = items.Where(i => i.Plan?.Product is not null).ToList();

        var upgrades = await CategoryUpgradeCart.LoadAsync(_db, userId, ct);
        var upgradeViews = await CategoryUpgradeCart.DescribeAsync(_db, upgrades, userId, ct);
        var validIds = upgradeViews.Where(x => !x.RequiresReconfiguration).Select(x => x.Id).ToHashSet();
        var capacityCharges = await CategoryCartQuote.BuildAsync(_db, priced, userId, ct, upgrades.Where(x => validIds.Contains(x.Id)).ToList());
        var rows = new List<CartItemViewModel>(priced.Count);

        foreach (var i in priced)
        {
            var product = i.Plan!.Product!;
            var effectiveUsers = capacityCharges.FirstOrDefault(x => x.CategoryId == product.CategoryId)?.ResultingCapacity ?? i.Users;

            var baseUnit = CartPricing.BaseUnitPrice(i);
            // Quote each line independently: two plans of one product can have different prices.
            var quote = await _campaigns.QuoteAsync(new CampaignProductRef(product.Id, product.CategoryId, baseUnit,
                string.Equals(product.Category?.Slug, "bundles", StringComparison.OrdinalIgnoreCase)), ct);

            /* برچسبِ ابری در فیلدِ جدا (CloudLabel) می‌رود؛ خلاصهٔ پیکربندی فقط
               برایِ ردیفِ لوکالِ قیمت‌گذاری‌شده پر می‌شود تا در سبد دوبار
               تکرار نشود.                                                    */
            string? summary = null;

            if (i.CloudMonths == 0 && i.ConfiguredUnitPriceToman is not null)
            {
                var parts = new List<string> { $"نسخهٔ دسکتاپ، {FaDigits.Of(effectiveUsers)} کاربر" };
                if (i.ExtraCompanies > 0)
                    parts.Add($"{FaDigits.Of(i.ExtraCompanies)} شرکتِ اضافه (هر شرکت {FaDigits.Of(effectiveUsers)} کاربر)");
                if (i.IncludeAndroid) parts.Add("نسخهٔ اندروید");
                if (i.IncludeIos) parts.Add("نسخهٔ iOS");
                summary = string.Join(" • ", parts);
            }

            var breakdown = BreakdownOf(product, i, baseUnit);

            rows.Add(new CartItemViewModel(
                i.Id, i.PlanId, i.Quantity, product.Id,
                product.Name, product.Slug, i.Plan.Name,
                i.Plan.Tier, i.Plan.BillingType, product.AccentColor,
                quote.UnitPriceToman, quote.UnitPriceToman * i.Quantity,
                effectiveUsers,
                i.ExtraCompanies, i.IncludeAndroid, i.IncludeIos, summary,
                product.Category?.Icon,
                product.Category?.Slug,
                product.Category?.Name,
                baseUnit, baseUnit * i.Quantity,
                quote.PercentOff, quote.DiscountPerUnitToman * i.Quantity,
                quote.Title, quote.EndsAt,
                i.CloudMonths, CloudPricing.Label(i.CloudMonths),
                Northwind.Core.Services.Catalog.Platforms.Names(product.Platforms),
                breakdown.Base, breakdown.Users, breakdown.Companies,
                breakdown.Android, breakdown.Ios,
                i.PricingOrigin == CartPricingOrigin.CategoryShared ? Math.Max(1, product.Category?.UsersIncluded ?? 1) : Math.Max(1, i.Plan.Seats),
                i.PricingOrigin.ToString(), CartPricing.RequiresReconfiguration(i)));
        }

        var subtotal = rows.Sum(r => r.LineBaseTotalToman) + capacityCharges.Sum(x => x.AmountToman);
        var campaignDiscount = rows.Sum(r => r.LineDiscountToman);

        var campaignTitle = rows
            .Where(r => r.CampaignTitle is not null)
            .Select(r => r.CampaignTitle!)
            .Distinct()
            .ToList() is { Count: > 0 } titles ? string.Join("، ", titles) : null;

        var remainder = subtotal - campaignDiscount;

        DiscountCode? discount = null;
        if (!string.IsNullOrWhiteSpace(discountCode))
            discount = await ValidateDiscountAsync(discountCode, remainder, ct);

        var discountToman = discount is null ? 0m : Money.Round(remainder * (discount.PercentOff / 100m));

        /* هزینهٔ نصب و راه‌اندازی: یک‌بار بر فاکتور، فقط اگر ردیفِ لوکال باشد و
           مدیر آن را روشن کرده باشد. مشمولِ مالیات است، پس پیش از Tax اضافه
           می‌شود؛ ولی در Subtotal نمی‌آید تا جمعِ ردیف‌ها با جمعِ سبد بخوانَد. */
        var settings = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var installationFee = CloudPricing.InstallationFee(settings, priced.Any(i => i.CloudMonths == 0));

        var taxable = remainder - discountToman + installationFee;
        var tax = await TaxAsync(taxable, ct);

        return new CartViewModel(
            CartIdFor(sessionKey, userId),
            rows,
            rows.Sum(r => r.Quantity) + upgradeViews.Count,
            subtotal,
            discountToman,
            tax,
            taxable + tax,
            discount?.Code,
            "IRT",
            campaignDiscount,
            campaignTitle,
            true,
            installationFee,
            capacityCharges,
            upgradeViews);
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
