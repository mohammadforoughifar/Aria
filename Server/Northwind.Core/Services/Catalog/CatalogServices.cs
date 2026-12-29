using Microsoft.EntityFrameworkCore;
using Northwind.Core.Mapping;
using Northwind.Core.Services.Common;
using Northwind.Core.Models.Catalog;
using Northwind.Core.Models.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Catalog;

/* ============================== قراردادها ============================== */

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryViewModel>> ListAsync(CancellationToken ct = default);
    Task<CategoryViewModel> GetAsync(Guid id, CancellationToken ct = default);
    Task<CategoryViewModel> CreateAsync(CategoryInput input, CancellationToken ct = default);
    Task<CategoryViewModel> UpdateAsync(Guid id, CategoryInput input, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

public interface IProductService
{
    Task<PagedViewModel<ProductListItemViewModel>> ListAsync(ProductFilter filter, ListQuery query, CancellationToken ct = default);

    /// <summary>محصولاتِ ویژه برایِ صفحهٔ نخست.</summary>
    Task<IReadOnlyList<ProductListItemViewModel>> FeaturedAsync(int take = 6, CancellationToken ct = default);

    Task<ProductDetailViewModel> GetAsync(Guid id, CancellationToken ct = default);
    Task<ProductDetailViewModel> GetBySlugAsync(string slug, CancellationToken ct = default);
    Task<ProductDetailViewModel> CreateAsync(ProductInput input, CancellationToken ct = default);
    Task<ProductDetailViewModel> UpdateAsync(Guid id, ProductInput input, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<PlanViewModel>> ListPlansAsync(Guid productId, CancellationToken ct = default);
    Task<PlanViewModel> AddPlanAsync(Guid productId, PlanInput input, CancellationToken ct = default);
    Task<PlanViewModel> UpdatePlanAsync(Guid planId, PlanInput input, CancellationToken ct = default);
    Task<PlanViewModel> FixAnnualPlanDurationAsync(Guid planId, CancellationToken ct = default);
    Task DeletePlanAsync(Guid planId, CancellationToken ct = default);

    Task<IReadOnlyList<ProductVersionViewModel>> ListVersionsAsync(Guid productId, CancellationToken ct = default);
    Task<ProductVersionViewModel> AddVersionAsync(Guid productId, ProductVersionInput input, CancellationToken ct = default);
}

public interface IReviewService
{
    Task<IReadOnlyList<ReviewViewModel>> ForProductAsync(Guid productId, CancellationToken ct = default);
    Task<PagedViewModel<ReviewViewModel>> QueueAsync(ListQuery query, ReviewStatus? status, CancellationToken ct = default);
    Task<ReviewViewModel> CreateAsync(ReviewInput input, Guid? userId, string authorName, CancellationToken ct = default);
    Task<ReviewViewModel> SetStatusAsync(Guid id, ReviewStatus status, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

/// <summary>پالایه‌هایِ فهرستِ محصول — بیرون از <see cref="ListQuery"/> تا صفحه‌بندی تمیز بماند.</summary>
public sealed class ProductFilter
{
    public string? CategorySlug { get; set; }
    public ProductType? Type { get; set; }
    public Audience? Audience { get; set; }
    public bool? Featured { get; set; }

    /// <summary>مدیر باید محصولاتِ غیرفعال را هم ببیند.</summary>
    public bool IncludeInactive { get; set; }
}

/* ============================== دسته‌ها ============================== */

public sealed class CategoryService : ICategoryService
{
    private readonly NorthwindDbContext _db;

    public CategoryService(NorthwindDbContext db) => _db = db;

    public async Task<IReadOnlyList<CategoryViewModel>> ListAsync(CancellationToken ct = default)
    {
        var counts = await _db.Products
            .Where(p => p.IsActive)
            .GroupBy(p => p.CategoryId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, ct);

        var categories = await _db.Categories.AsNoTracking()
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ToListAsync(ct);

        return categories.Select(c => c.ToViewModel(counts.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<CategoryViewModel> GetAsync(Guid id, CancellationToken ct = default)
    {
        var category = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("دسته", id);

        var count = await _db.Products.CountAsync(p => p.CategoryId == id && p.IsActive, ct);
        return category.ToViewModel(count);
    }

    public async Task<CategoryViewModel> CreateAsync(CategoryInput input, CancellationToken ct = default)
    {
        var slug = await UniqueSlugAsync(input.Slug, input.Name, null, ct);

        var category = new Category
        {
            Name = input.Name.Trim(),
            Slug = slug,
            Description = input.Description,
            Icon = string.IsNullOrWhiteSpace(input.Icon) ? "automation" : input.Icon.Trim(),
            SortOrder = input.SortOrder ?? 0
        };
        ApplyPricing(category, input);

        _db.Categories.Add(category);
        await _db.SaveChangesAsync(ct);
        return category.ToViewModel(0);
    }

    public async Task<CategoryViewModel> UpdateAsync(Guid id, CategoryInput input, CancellationToken ct = default)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("دسته", id);

        category.Name = input.Name.Trim();
        category.Slug = await UniqueSlugAsync(input.Slug, input.Name, id, ct);
        category.Description = input.Description;
        category.Icon = string.IsNullOrWhiteSpace(input.Icon) ? "automation" : input.Icon.Trim();
        if (input.SortOrder is { } order) category.SortOrder = order;
        ApplyPricing(category, input);

        await _db.SaveChangesAsync(ct);
        var count = await _db.Products.CountAsync(p => p.CategoryId == id && p.IsActive, ct);
        return category.ToViewModel(count);
    }

    /// <summary>قیمت‌هایِ امکاناتِ جانبی را از ورودیِ مدیر رویِ دسته می‌نشاند.</summary>
    private static void ApplyPricing(Category category, CategoryInput input)
    {
        if (input.PackagePricingConfigured == true)
        {
            if (input.PackageWebPriceToman is null || input.PackageAndroidPriceToman is null || input.PackageIosPriceToman is null ||
                input.PackageWebPriceToman < 0 || input.PackageAndroidPriceToman < 0 || input.PackageIosPriceToman < 0 ||
                input.PackageWebPriceToman > 10_000_000_000m || input.PackageAndroidPriceToman > 10_000_000_000m || input.PackageIosPriceToman > 10_000_000_000m)
                throw new BadRequestException("هر سه قیمت پایه نسخه‌های بسته باید معتبر باشند.", "package_prices_invalid");
            category.PackageWebPriceToman = input.PackageWebPriceToman;
            category.PackageAndroidPriceToman = input.PackageAndroidPriceToman;
            category.PackageIosPriceToman = input.PackageIosPriceToman;
            // Cloud variant: an older client that sends no cloud prices keeps
            // the stored ones; a partially sent triple is invalid.
            if (input.CloudWebPriceToman is not null || input.CloudAndroidPriceToman is not null || input.CloudIosPriceToman is not null)
            {
                if (input.CloudWebPriceToman is null || input.CloudAndroidPriceToman is null || input.CloudIosPriceToman is null ||
                    input.CloudWebPriceToman < 0 || input.CloudAndroidPriceToman < 0 || input.CloudIosPriceToman < 0 ||
                    input.CloudWebPriceToman > 10_000_000_000m || input.CloudAndroidPriceToman > 10_000_000_000m || input.CloudIosPriceToman > 10_000_000_000m)
                    throw new BadRequestException("هر سه قیمت پایه نسخه‌های بسته ابری باید معتبر باشند.", "package_prices_invalid");
                category.CloudWebPriceToman = input.CloudWebPriceToman;
                category.CloudAndroidPriceToman = input.CloudAndroidPriceToman;
                category.CloudIosPriceToman = input.CloudIosPriceToman;
            }
            if (input.LocalDefaultPlatform is { } localDefault && localDefault is 1 or 2 or 4)
                category.LocalDefaultPlatform = localDefault;
            if (input.CloudDefaultPlatform is { } cloudDefault && cloudDefault is 1 or 2 or 4)
                category.CloudDefaultPlatform = cloudDefault;
        }
        else if (input.PackagePricingConfigured == false)
        {
            category.PackageWebPriceToman = null;
            category.PackageAndroidPriceToman = null;
            category.PackageIosPriceToman = null;
            category.CloudWebPriceToman = null;
            category.CloudAndroidPriceToman = null;
            category.CloudIosPriceToman = null;
        }
        category.PricePerUserToman = Math.Max(0, input.PricePerUserToman);
        category.PricePerExtraCompanyToman = Math.Max(0, input.PricePerExtraCompanyToman);
        category.PriceAndroidToman = Math.Max(0, input.PriceAndroidToman);
        category.PriceIosToman = Math.Max(0, input.PriceIosToman);
        category.UsersIncluded = Math.Max(input.UsersIncluded, 1);
        category.CompaniesIncluded = Math.Clamp(input.CompaniesIncluded, 1, 100);
        category.MaxUsers = Math.Max(category.UsersIncluded, Math.Max(input.MaxUsers, 1));
        category.MaxExtraCompanies = Math.Clamp(input.MaxExtraCompanies, 0, 100);
        category.AllowMultiCompany = input.AllowMultiCompany;
        category.AllowMobileAddons = input.AllowMobileAddons;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("دسته", id);

        if (await _db.Products.AnyAsync(p => p.CategoryId == id, ct))
            throw new ConflictException("این دسته محصول دارد و حذف نمی‌شود. اول محصولاتش را جابه‌جا یا حذف کنید.", "category_not_empty");

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync(ct);
    }

    private async Task<string> UniqueSlugAsync(string? slug, string fallbackName, Guid? exceptId, CancellationToken ct)
    {
        var baseSlug = string.IsNullOrWhiteSpace(slug) ? Slug.From(fallbackName) : Slug.From(slug);
        var candidate = baseSlug;
        var i = 2;

        while (await _db.Categories.AnyAsync(c => c.Slug == candidate && c.Id != exceptId, ct))
            candidate = $"{baseSlug}-{i++}";

        return candidate;
    }
}

/* ============================== محصولات ============================== */

public sealed class ProductService : IProductService
{
    private readonly NorthwindDbContext _db;
    private readonly Northwind.Core.Services.Commerce.ICampaignPricingService _campaigns;

    public ProductService(NorthwindDbContext db,
        Northwind.Core.Services.Commerce.ICampaignPricingService campaigns)
    {
        _db = db;
        _campaigns = campaigns;
    }

    public async Task<PagedViewModel<ProductListItemViewModel>> ListAsync(ProductFilter filter, ListQuery query, CancellationToken ct = default)
    {
        query.Normalize();

        var q = _db.Products.AsNoTracking().Include(p => p.Category).AsQueryable();

        if (!filter.IncludeInactive) q = q.Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(filter.CategorySlug)) q = q.Where(p => p.Category!.Slug == filter.CategorySlug);
        if (filter.Type is not null) q = q.Where(p => p.Type == filter.Type);
        if (filter.Audience is not null) q = q.Where(p => p.Audience == filter.Audience || p.Audience == Audience.Both);
        if (filter.Featured is not null) q = q.Where(p => p.IsFeatured == filter.Featured);

        if (query.Search is not null)
        {
            var s = query.Search;
            q = q.Where(p => EF.Functions.Like(p.Name, $"%{s}%")
                          || EF.Functions.Like(p.Tagline, $"%{s}%")
                          || EF.Functions.Like(p.Description, $"%{s}%"));
        }

        q = query.Sort switch
        {
            "price_asc" => q.OrderBy(p => p.BasePriceToman),
            "price_desc" => q.OrderByDescending(p => p.BasePriceToman),
            "popular" => q.OrderByDescending(p => p.Popularity),
            "name" => q.OrderBy(p => p.Name),
            "oldest" => q.OrderBy(p => p.CreatedAt),
            _ => q.OrderByDescending(p => p.CreatedAt)
        };

        var total = await q.CountAsync(ct);
        var rows = await q.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(p => new { Product = p, Category = p.Category, PlanCount = p.Plans.Count })
            .ToListAsync(ct);

        var ratings = await RatingsAsync(rows.Select(r => r.Product.Id).ToList(), ct);
        var pages = (int)Math.Ceiling(total / (double)query.PageSize);

        var items = rows.Select(r =>
        {
            r.Product.Category ??= r.Category;
            var (avg, count) = ratings.GetValueOrDefault(r.Product.Id);
            return r.Product.ToListItem(avg, count, r.PlanCount);
        }).ToList();

        items = await WithCampaignsAsync(items, rows.Select(r => (r.Product.Id, r.Product.CategoryId, r.Product.BasePriceToman, IsBundle(r.Product))), ct);

        return new PagedViewModel<ProductListItemViewModel>(items,
            new PagedMetaViewModel(query.Page, query.PageSize, total, pages == 0 ? 1 : pages));
    }

    public async Task<IReadOnlyList<ProductListItemViewModel>> FeaturedAsync(int take = 6, CancellationToken ct = default)
    {
        var rows = await _db.Products.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.IsActive && p.IsFeatured)
            .OrderByDescending(p => p.Popularity)
            .Take(take)
            .Select(p => new { Product = p, Category = p.Category, PlanCount = p.Plans.Count })
            .ToListAsync(ct);

        var ratings = await RatingsAsync(rows.Select(r => r.Product.Id).ToList(), ct);

        var items = rows.Select(r =>
        {
            r.Product.Category ??= r.Category;
            var (avg, count) = ratings.GetValueOrDefault(r.Product.Id);
            return r.Product.ToListItem(avg, count, r.PlanCount);
        }).ToList();

        return await WithCampaignsAsync(items,
            rows.Select(r => (r.Product.Id, r.Product.CategoryId, r.Product.BasePriceToman, IsBundle(r.Product))), ct);
    }

    /// <summary>آیا این محصول «پکِ سازمانی» است؟ (دستهٔ bundles)</summary>
    private static bool IsBundle(Product p)
        => string.Equals(p.Category?.Slug, "bundles", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// تخفیفِ کمپین را رویِ سطرهایِ فهرست می‌نشاند. محاسبه فقط در
    /// <c>CampaignPricingService</c> انجام می‌شود تا قیمتِ کارت، صفحهٔ محصول و
    /// سبد همیشه یکی باشد.
    /// </summary>
    private async Task<List<ProductListItemViewModel>> WithCampaignsAsync(
        List<ProductListItemViewModel> items,
        IEnumerable<(Guid ProductId, Guid CategoryId, decimal BasePrice, bool IsBundle)> sources,
        CancellationToken ct)
    {
        if (items.Count == 0) return items;

        var refs = sources.Select(x => new Northwind.Core.Services.Commerce.CampaignProductRef(
            x.ProductId, x.CategoryId, x.BasePrice, x.IsBundle)).ToList();

        var quotes = await _campaigns.QuoteManyAsync(refs, ct);
        if (quotes.Count == 0) return items;

        return items.Select(i =>
        {
            if (!quotes.TryGetValue(i.Id, out var q) || !q.HasDiscount) return i;
            return i with
            {
                DiscountPercent = q.PercentOff,
                FinalPriceToman = q.UnitPriceToman,
                CampaignTitle = q.Title,
                CampaignEndsAt = q.EndsAt
            };
        }).ToList();
    }

    public async Task<ProductDetailViewModel> GetAsync(Guid id, CancellationToken ct = default)
    {
        var product = await LoadDetailAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("محصول", id);
        return await ToDetailAsync(product, ct);
    }

    public async Task<ProductDetailViewModel> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        var product = await LoadDetailAsync(p => p.Slug == slug, ct)
            ?? throw new NotFoundException("محصول", slug);
        return await ToDetailAsync(product, ct);
    }

    /// <summary>
    /// سکوهایِ نهاییِ محصول از ورودیِ پنل: فهرستِ لاتین، یا متنِ قدیمی اگر
    /// فهرست خالی باشد. هرگز خالی برنمی‌گردد — ویندوز پیش‌فرض است (دورِ ۵۸).
    /// </summary>
    private static PlatformKind ResolvePlatforms(ProductInput input)
    {
        var flags = input.Platforms is { Count: > 0 }
            ? Platforms.FromNames(input.Platforms)
            : Platforms.Parse(input.Platform);

        return Platforms.Normalize(flags);
    }

    public async Task<ProductDetailViewModel> CreateAsync(ProductInput input, CancellationToken ct = default)
    {
        if (!await _db.Categories.AnyAsync(c => c.Id == input.CategoryId, ct))
            throw new BadRequestException("دستهٔ انتخاب‌شده وجود ندارد.", "category_not_found");

        var demoVideoUrl = ProductVideoUrl.NormalizeAndValidate(input.DemoVideoUrl);
        var platforms = ResolvePlatforms(input);

        var product = new Product
        {
            Name = input.Name.Trim(),
            Slug = await UniqueSlugAsync(input.Slug, input.Name, null, ct),
            Tagline = input.Tagline.Trim(),
            Description = input.Description,
            Type = input.Type,
            Audience = input.Audience,
            Platforms = platforms,
            Platform = Platforms.Label(platforms),
            Version = input.Version,
            BasePriceToman = input.BasePriceToman,
            AccentColor = input.AccentColor,
            HeroImage = input.HeroImage,
            IsFeatured = input.IsFeatured,
            IsActive = input.IsActive,
            TrialDays = input.TrialDays,
            Popularity = input.Popularity,
            Features = input.Features,
            Requirements = input.SystemRequirements,
            Gallery = input.Gallery,
            DemoVideoUrl = demoVideoUrl,
            CategoryId = input.CategoryId,
            CloudEnabled = input.CloudEnabled,
            CloudMonthlyPriceToman = Math.Max(0, input.CloudMonthlyPriceToman),
            CloudAnnualPriceToman = Math.Max(0, input.CloudAnnualPriceToman),
            CloudBasePriceToman = Math.Max(0, input.CloudBasePriceToman)
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync(ct);

        return await GetAsync(product.Id, ct);
    }

    public async Task<ProductDetailViewModel> UpdateAsync(Guid id, ProductInput input, CancellationToken ct = default)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("محصول", id);

        if (!await _db.Categories.AnyAsync(c => c.Id == input.CategoryId, ct))
            throw new BadRequestException("دستهٔ انتخاب‌شده وجود ندارد.", "category_not_found");

        var demoVideoUrl = ProductVideoUrl.NormalizeAndValidate(input.DemoVideoUrl);
        var platforms = ResolvePlatforms(input);

        product.Name = input.Name.Trim();
        product.Slug = await UniqueSlugAsync(input.Slug, input.Name, id, ct);
        product.Tagline = input.Tagline.Trim();
        product.Description = input.Description;
        product.Type = input.Type;
        product.Audience = input.Audience;
        product.Platforms = platforms;
        product.Platform = Platforms.Label(platforms);
        product.Version = input.Version;
        product.BasePriceToman = input.BasePriceToman;
        product.AccentColor = input.AccentColor;
        product.HeroImage = input.HeroImage;
        product.IsFeatured = input.IsFeatured;
        product.IsActive = input.IsActive;
        product.TrialDays = input.TrialDays;
        product.Popularity = input.Popularity;
        product.Features = input.Features;
        product.Requirements = input.SystemRequirements;
        product.Gallery = input.Gallery;
        product.DemoVideoUrl = demoVideoUrl;
        product.CategoryId = input.CategoryId;
        product.CloudEnabled = input.CloudEnabled;
        product.CloudMonthlyPriceToman = Math.Max(0, input.CloudMonthlyPriceToman);
        product.CloudAnnualPriceToman = Math.Max(0, input.CloudAnnualPriceToman);
        product.CloudBasePriceToman = Math.Max(0, input.CloudBasePriceToman);

        await _db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("محصول", id);

        // سفارشِ ثبت‌شده نباید با حذفِ محصول بی‌مبنا شود.
        if (await _db.OrderItems.AnyAsync(i => i.ProductId == id, ct))
            throw new ConflictException("این محصول در سفارش‌هایِ ثبت‌شده آمده است. به‌جایِ حذف، غیرفعالش کنید.", "product_has_orders");

        if (await _db.Licenses.AnyAsync(l => l.ProductId == id, ct))
            throw new ConflictException("برایِ این محصول لایسنس صادر شده است. به‌جایِ حذف، غیرفعالش کنید.", "product_has_licenses");

        _db.Products.Remove(product);
        await _db.SaveChangesAsync(ct);
    }

    /* ------------------------------ طرح‌ها ------------------------------ */

    public async Task<IReadOnlyList<PlanViewModel>> ListPlansAsync(Guid productId, CancellationToken ct = default)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == productId, ct))
            throw new NotFoundException("محصول", productId);

        var plans = await _db.Plans.AsNoTracking()
            .Where(p => p.ProductId == productId)
            .OrderBy(p => p.SortOrder)
            .ToListAsync(ct);

        return plans.Select(p => p.ToViewModel()).ToList();
    }

    public async Task<PlanViewModel> AddPlanAsync(Guid productId, PlanInput input, CancellationToken ct = default)
    {
        ValidateAnnualDuration(input);
        if (!await _db.Products.AnyAsync(p => p.Id == productId, ct))
            throw new NotFoundException("محصول", productId);

        var plan = new Plan
        {
            ProductId = productId,
            Name = input.Name.Trim(),
            Tier = input.Tier,
            BillingType = input.BillingType,
            PriceToman = input.PriceToman,
            Seats = input.Seats,
            Description = input.Description,
            IsPopular = input.IsPopular,
            LicenseMonths = input.LicenseMonths,
            Features = input.Features,
            SortOrder = input.SortOrder
        };

        _db.Plans.Add(plan);
        await _db.SaveChangesAsync(ct);
        return plan.ToViewModel();
    }

    public async Task<PlanViewModel> UpdatePlanAsync(Guid planId, PlanInput input, CancellationToken ct = default)
    {
        ValidateAnnualDuration(input);
        var plan = await _db.Plans.FirstOrDefaultAsync(p => p.Id == planId, ct)
            ?? throw new NotFoundException("طرح", planId);

        plan.Name = input.Name.Trim();
        plan.Tier = input.Tier;
        plan.BillingType = input.BillingType;
        plan.PriceToman = input.PriceToman;
        plan.Seats = input.Seats;
        plan.Description = input.Description;
        plan.IsPopular = input.IsPopular;
        plan.LicenseMonths = input.LicenseMonths;
        plan.Features = input.Features;
        plan.SortOrder = input.SortOrder;

        await _db.SaveChangesAsync(ct);
        return plan.ToViewModel();
    }

    private static void ValidateAnnualDuration(PlanInput input)
    {
        if (input.BillingType == BillingType.Annual && input.LicenseMonths != 12)
            throw new BadRequestException("مدت اعتبار اشتراک سالانه باید ۱۲ ماه باشد.", "annual_duration_invalid");
    }

    // Explicit, targeted repair: do not replace the plan or alter its price,
    // features, ordering, seats or links to carts and historical orders.
    public async Task<PlanViewModel> FixAnnualPlanDurationAsync(Guid planId, CancellationToken ct = default)
    {
        var plan = await _db.Plans.FirstOrDefaultAsync(p => p.Id == planId, ct)
            ?? throw new NotFoundException("طرح", planId);
        if (plan.BillingType != BillingType.Annual)
            throw new BadRequestException("فقط مدت اشتراک سالانه با این روش اصلاح می‌شود.", "not_annual_plan");
        plan.LicenseMonths = 12;
        await _db.SaveChangesAsync(ct);
        return plan.ToViewModel();
    }

    public async Task DeletePlanAsync(Guid planId, CancellationToken ct = default)
    {
        var plan = await _db.Plans.FirstOrDefaultAsync(p => p.Id == planId, ct)
            ?? throw new NotFoundException("طرح", planId);

        if (await _db.OrderItems.AnyAsync(i => i.PlanId == planId, ct))
            throw new ConflictException("این طرح در سفارش‌هایِ ثبت‌شده آمده و حذف نمی‌شود.", "plan_has_orders");

        if (await _db.CartItems.AnyAsync(c => c.PlanId == planId, ct))
            throw new ConflictException("این طرح در سبدِ خریدِ کاربران است.", "plan_in_carts");

        _db.Plans.Remove(plan);
        await _db.SaveChangesAsync(ct);
    }

    /* ------------------------------ نسخه‌ها ------------------------------ */

    public async Task<IReadOnlyList<ProductVersionViewModel>> ListVersionsAsync(Guid productId, CancellationToken ct = default)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == productId, ct))
            throw new NotFoundException("محصول", productId);

        var versions = await _db.ProductVersions.AsNoTracking()
            .Where(v => v.ProductId == productId)
            .OrderByDescending(v => v.ReleasedAt)
            .ToListAsync(ct);

        return versions.Select(v => v.ToViewModel()).ToList();
    }

    public async Task<ProductVersionViewModel> AddVersionAsync(Guid productId, ProductVersionInput input, CancellationToken ct = default)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw new NotFoundException("محصول", productId);

        if (await _db.ProductVersions.AnyAsync(v => v.ProductId == productId && v.Version == input.Version, ct))
            throw new ConflictException("این شمارهٔ نسخه قبلاً ثبت شده است.", "version_exists");

        var version = new ProductVersion
        {
            ProductId = productId,
            Version = input.Version,
            ReleasedAt = input.ReleasedAt,
            Notes = input.Notes,
            InstallerUrl = input.InstallerUrl,
            SizeMb = input.SizeMb,
            Platform = input.Platform
        };

        _db.ProductVersions.Add(version);
        product.Version = input.Version;      // آخرین نسخه رویِ خودِ محصول هم می‌نشیند
        await _db.SaveChangesAsync(ct);

        return version.ToViewModel();
    }

    /* ------------------------------ کمکی ------------------------------ */

    private async Task<Product?> LoadDetailAsync(System.Linq.Expressions.Expression<Func<Product, bool>> predicate, CancellationToken ct)
        => await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Plans)
            .Include(p => p.Versions)
            .FirstOrDefaultAsync(predicate, ct);

    private async Task<ProductDetailViewModel> ToDetailAsync(Product product, CancellationToken ct)
    {
        var reviews = await _db.Reviews.AsNoTracking()
            .Where(r => r.ProductId == product.Id && r.Status == ReviewStatus.Approved)
            .OrderByDescending(r => r.CreatedAt)
            .Take(50)
            .ToListAsync(ct);

        var avg = reviews.Count > 0 ? Math.Round((decimal)reviews.Average(r => r.Rating), 1) : 0m;

        var vm = product.ToDetail(avg, reviews.Count, reviews);

        var isBundle = string.Equals(product.Category?.Slug, "bundles", StringComparison.OrdinalIgnoreCase);

        var quote = await _campaigns.QuoteAsync(new Northwind.Core.Services.Commerce.CampaignProductRef(
            product.Id, product.CategoryId, product.BasePriceToman, isBundle), ct);

        // تخفیفِ کمپین رویِ قیمتِ پایه و رویِ هر طرح — با همان درصد و همان گِرد.
        var plans = quote.HasDiscount
            ? vm.Plans.Select(pl => pl with { FinalPriceToman = quote.NetOf(pl.PriceToman), DiscountPercent = quote.PercentOff }).ToList()
            : vm.Plans;

        return vm with
        {
            Plans = plans,
            IsBundle = isBundle,
            BundleDiscountMode = product.BundleDiscountMode.ToString(),
            DiscountPercent = quote.HasDiscount ? quote.PercentOff : 0,
            FinalPriceToman = quote.HasDiscount ? quote.UnitPriceToman : 0m,
            CampaignTitle = quote.Title,
            CampaignEndsAt = quote.EndsAt
        };
    }

    private async Task<Dictionary<Guid, (decimal Avg, int Count)>> RatingsAsync(List<Guid> productIds, CancellationToken ct)
    {
        if (productIds.Count == 0) return new();

        var rows = await _db.Reviews.AsNoTracking()
            .Where(r => productIds.Contains(r.ProductId) && r.Status == ReviewStatus.Approved)
            .GroupBy(r => r.ProductId)
            .Select(g => new { Id = g.Key, Avg = g.Average(x => (double)x.Rating), Count = g.Count() })
            .ToListAsync(ct);

        return rows.ToDictionary(r => r.Id, r => (Math.Round((decimal)r.Avg, 1), r.Count));
    }

    private async Task<string> UniqueSlugAsync(string? slug, string fallbackName, Guid? exceptId, CancellationToken ct)
    {
        var baseSlug = Slug.From(string.IsNullOrWhiteSpace(slug) ? fallbackName : slug);
        var candidate = baseSlug;
        var i = 2;

        while (await _db.Products.AnyAsync(p => p.Slug == candidate && p.Id != exceptId, ct))
            candidate = $"{baseSlug}-{i++}";

        return candidate;
    }
}

/* ============================== دیدگاه‌ها ============================== */

public sealed class ReviewService : IReviewService
{
    private readonly NorthwindDbContext _db;

    public ReviewService(NorthwindDbContext db) => _db = db;

    public async Task<IReadOnlyList<ReviewViewModel>> ForProductAsync(Guid productId, CancellationToken ct = default)
    {
        var reviews = await _db.Reviews.AsNoTracking()
            .Where(r => r.ProductId == productId && r.Status == ReviewStatus.Approved)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

        return reviews.Select(r => r.ToViewModel()).ToList();
    }

    public async Task<PagedViewModel<ReviewViewModel>> QueueAsync(ListQuery query, ReviewStatus? status, CancellationToken ct = default)
    {
        var q = _db.Reviews.AsNoTracking().Include(r => r.Product).AsQueryable();

        if (status is not null) q = q.Where(r => r.Status == status);

        q = q.OrderByDescending(r => r.CreatedAt);

        return await q.ToPagedAsync(query, r => r.ToViewModel(r.Product?.Name), ct);
    }

    public async Task<ReviewViewModel> CreateAsync(ReviewInput input, Guid? userId, string authorName, CancellationToken ct = default)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == input.ProductId, ct))
            throw new NotFoundException("محصول", input.ProductId);

        var review = new Review
        {
            ProductId = input.ProductId,
            UserId = userId,
            AuthorName = authorName,
            Rating = input.Rating,
            Title = input.Title.Trim(),
            Body = input.Body.Trim(),
            Status = ReviewStatus.Pending      // پیش از نمایش باید تأیید شود
        };

        _db.Reviews.Add(review);
        await _db.SaveChangesAsync(ct);
        return review.ToViewModel();
    }

    public async Task<ReviewViewModel> SetStatusAsync(Guid id, ReviewStatus status, CancellationToken ct = default)
    {
        var review = await _db.Reviews.Include(r => r.Product).FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("دیدگاه", id);

        review.Status = status;
        await _db.SaveChangesAsync(ct);
        return review.ToViewModel(review.Product?.Name);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("دیدگاه", id);

        _db.Reviews.Remove(review);
        await _db.SaveChangesAsync(ct);
    }
}

/* ------------------------------- ابزار ------------------------------- */

internal static class Slug
{
    /// <summary>ساختِ اسلاگ از متن — فاصله‌ها به خطِ تیره و حروف کوچک.</summary>
    public static string From(string text)
    {
        var cleaned = text.Trim().ToLowerInvariant()
            .Replace('ي', 'ی').Replace('ك', 'ک')
            .Replace(' ', '-');

        var chars = cleaned.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray();
        var slug = new string(chars).Trim('-');

        return string.IsNullOrWhiteSpace(slug) ? $"item-{Guid.NewGuid():N}"[..12] : slug;
    }
}

internal static partial class ProductVideoUrl
{
    [System.Text.RegularExpressions.GeneratedRegex(
        @"^(?:https?://)?(?:www\.)?aparat\.com/(?:v/|embed/|video/video/embed/videohash/)(?<hash>[A-Za-z0-9_-]{3,32})(?:[/?#].*)?$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex AparatRegex();

    [System.Text.RegularExpressions.GeneratedRegex(
        @"^(?:https?://)?(?:www\.)?aparat\.com/shorts(?:/|$)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex AparatShortsRegex();

    [System.Text.RegularExpressions.GeneratedRegex(
        @"^https?://.+\.(mp4|webm|ogg)(\?.*)?$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex DirectRegex();

    public static string? NormalizeAndValidate(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var trimmed = url.Trim();

        if (AparatShortsRegex().IsMatch(trimmed))
        {
            throw new BadRequestException(
                "ویدیوهای کوتاه (Shorts) آپارات قابلیت پخش در صفحهٔ محصول ندارند؛ لطفاً لینک عادی ویدیو (aparat.com/v/شناسه) را وارد کنید.",
                "invalid_demo_video_url");
        }

        var m = AparatRegex().Match(trimmed);
        if (m.Success)
        {
            var hash = m.Groups["hash"].Value;
            if (System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^(?:https?://)?(?:www\.)?aparat\.com/v/", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                return trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                    ? trimmed
                    : $"https://{trimmed.TrimStart('/')}";
            }

            return $"https://www.aparat.com/v/{hash}";
        }

        if (DirectRegex().IsMatch(trimmed))
            return trimmed;

        if (trimmed.Contains("aparat.com", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException(
                "این لینکِ آپارات معتبر نیست. نشانیِ صفحهٔ ویدیو باید شکلِ «https://www.aparat.com/v/کدِویدیو» داشته باشد.",
                "invalid_demo_video_url");
        }

        throw new BadRequestException(
            "فقط لینکِ آپارات (aparat.com/v/…) یا فایلِ ویدیویِ مستقیم (mp4) پذیرفته می‌شود.",
            "invalid_demo_video_url");
    }
}
