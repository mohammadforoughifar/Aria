// پیاده‌سازیِ واحدِ IStoreApi رویِ API نسخهٔ ۱.
//
// تاریخچه: این کلاس تا پیش از موجِ ۴ یک «مسیریاب» بود — اول نسخهٔ ۱ را
// می‌پرسید و اگر جواب نمی‌گرفت به HttpStoreApi قدیمی برمی‌گشت. با حذفِ کاملِ
// API قدیمی، پشتوانه (fallback) هم برداشته شد: همهٔ متدها از /api/v1 می‌آیند
// و رفتارِ خطا یکدست است —
//
//   · خواندن: اگر پاسخ نرسد، فهرستِ خالی/صفرِ صادق برمی‌گردد و پیامِ خطا در
//     LastError می‌نشیند تا صفحه بگوید «دریافت نشد»، نه اینکه داده از خود بسازد.
//   · نوشتن: استثنایِ V1ApiException با پیامِ فارسیِ خودِ سرور بالا می‌رود.

using Northwind.Client.Services.V1;
using Northwind.Client.Contracts;
using Northwind.Client.Models;

namespace Northwind.Client.Services;

public sealed class StoreApiRouter : IStoreApi
{
    private readonly IV1Api _v1;

    public StoreApiRouter(IV1Api v1) => _v1 = v1;

    /* ============================== تنظیمات ============================== */

    public async Task<SiteSettingsDto> GetSettingsAsync()
    {
        var s = await _v1.GetAsync<V1Settings>("api/v1/settings");
        if (s is null) return DefaultSettings();
        return ToSettings(s);
    }

    public async Task<SiteSettingsDto> UpdateSettingsAsync(SiteSettingsDto settings)
    {
        var saved = await _v1.SendAsync<V1Settings>("PUT", "api/v1/admin/settings", new
        {
            siteName = settings.SiteName,
            supportEmail = settings.SupportEmail,
            salesEmail = settings.SalesEmail,
            supportPhone = settings.SupportPhone,
            heroHeadline = settings.HeroHeadline,
            heroSubheading = settings.HeroSubheading,
            taxRateBps = settings.TaxRateBps,
            trialDays = settings.TrialDays,
            maintenanceMode = settings.MaintenanceMode,
            announcement = settings.Announcement,
            logoUrl = settings.LogoUrl,
            supportHours = settings.SupportHours,
            about = settings.About,
            agencies = settings.Agencies,
            installationFeeEnabled = settings.InstallationFeeEnabled,
            installationFeeToman = settings.InstallationFeeToman,
            officeAddress = settings.OfficeAddress,
            officeMapUrl = settings.OfficeMapUrl,
            socialLinks = settings.SocialLinks,
            siteRules = settings.SiteRules
        });
        return ToSettings(saved);
    }

    /* =============================== کاتالوگ ============================== */

    public async Task<Paged<ProductListItemDto>> GetProductsAsync(ProductQuery query)
    {
        var url = "api/v1/products" + V1Query.Of(
            ("page", query.Page),
            ("pageSize", query.PageSize),
            ("search", query.Search),
            ("sort", SortKey(query.SortBy)),
            ("category", query.Category),
            ("type", StatusFilter(query.Type)),
            ("featured", query.Featured == true ? "true" : null));

        var page = await _v1.GetAsync<V1Paged<V1ProductListItem>>(url);
        if (page is null)
        {
            MarkUnauthorized("محصولات");
            return Paged<ProductListItemDto>.Empty(query.PageSize);
        }

        return new Paged<ProductListItemDto>(
            page.Items.Select(ToListItem).ToList(),
            new PagedMeta(page.Meta.Page, page.Meta.PageSize, page.Meta.TotalCount, page.Meta.TotalPages));
    }

    public async Task<ProductDetailDto?> GetProductBySlugAsync(string slug)
    {
        var d = await _v1.GetAsync<V1ProductDetail>($"api/v1/products/slug/{Uri.EscapeDataString(slug)}");
        return d is null ? null : ToDetail(d);
    }

    public async Task<ProductDetailDto?> GetProductByIdAsync(string id)
    {
        if (!Guid.TryParse(id, out var guid)) return null;
        var d = await _v1.GetAsync<V1ProductDetail>($"api/v1/products/{guid}");
        return d is null ? null : ToDetail(d);
    }

    /// <summary>
    /// نسخهٔ ۱ مسیرِ دسته‌ای (batch) ندارد؛ جزئیاتِ چند محصول موازی گرفته
    /// می‌شود (سقفِ ۱۲ درخواستِ هم‌زمان) تا کارت‌ها یکی‌یکی پر نشوند.
    /// </summary>
    public async Task<IReadOnlyList<ProductDetailDto>> GetProductsByIdsAsync(IEnumerable<string> ids)
    {
        var guids = ids.Select(x => Guid.TryParse(x, out var g) ? g : Guid.Empty)
                       .Where(g => g != Guid.Empty)
                       .Distinct()
                       .Take(24)
                       .ToList();

        if (guids.Count == 0) return Array.Empty<ProductDetailDto>();

        using var gate = new SemaphoreSlim(6);
        var tasks = guids.Select(async g =>
        {
            await gate.WaitAsync();
            try { return await _v1.GetAsync<V1ProductDetail>($"api/v1/products/{g}"); }
            finally { gate.Release(); }
        });

        var found = await Task.WhenAll(tasks);
        return found.Where(d => d is not null).Select(d => ToDetail(d!)).ToList();
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false)
    {
        var list = await _v1.GetAsync<List<V1Category>>("api/v1/categories");
        if (list is null)
        {
            MarkUnauthorized("دسته‌بندی‌ها");
            return Array.Empty<CategoryDto>();
        }

        return list.Select(ToCategory).ToList();
    }

    public async Task<CategoryDto> UpsertCategoryAsync(CategoryDto category)
    {
        // قیمت‌هایِ امکاناتِ جانبی هم بخشی از دسته‌اند؛ اگر فرستاده نشوند سرور
        // آن‌ها را صفر می‌گیرد و قیمتِ تنظیم‌شده در پنل از بین می‌رود.
        var p = category.Pricing ?? Contracts.CategoryPricingDto.Free;

        var input = new
        {
            name = category.Name,
            slug = category.Slug,
            description = category.Description,
            icon = category.Icon,
            pricePerUserToman = p.PricePerUserToman,
            pricePerExtraCompanyToman = p.PricePerExtraCompanyToman,
            priceAndroidToman = p.PriceAndroidToman,
            priceIosToman = p.PriceIosToman,
            usersIncluded = p.UsersIncluded,
            companiesIncluded = p.CompaniesIncluded,
            maxUsers = p.MaxUsers,
            maxExtraCompanies = p.MaxExtraCompanies,
            allowMultiCompany = p.AllowMultiCompany,
            allowMobileAddons = p.AllowMobileAddons,
            packagePricingConfigured = p.PackageWebPriceToman.HasValue && p.PackageAndroidPriceToman.HasValue && p.PackageIosPriceToman.HasValue,
            packageWebPriceToman = p.PackageWebPriceToman,
            packageAndroidPriceToman = p.PackageAndroidPriceToman,
            packageIosPriceToman = p.PackageIosPriceToman,
            cloudWebPriceToman = p.CloudWebPriceToman,
            cloudAndroidPriceToman = p.CloudAndroidPriceToman,
            cloudIosPriceToman = p.CloudIosPriceToman,
            localDefaultPlatform = p.LocalDefaultPlatform,
            cloudDefaultPlatform = p.CloudDefaultPlatform
        };

        var saved = Guid.TryParse(category.Id, out var gid) && gid != Guid.Empty
            ? await _v1.SendAsync<V1Category>("PUT", $"api/v1/categories/{gid}", input)
            : await _v1.SendAsync<V1Category>("POST", "api/v1/categories", input);

        return ToCategory(saved);
    }

    public Task DeleteCategoryAsync(string id)
        => _v1.SendAsync("DELETE", $"api/v1/categories/{RequireGuid(id, "دسته")}");

    public async Task<IReadOnlyList<TestimonialDto>> GetTestimonialsAsync(string? productId = null)
    {
        var url = "api/v1/testimonials"
                  + (Guid.TryParse(productId, out var pid) ? $"?productId={pid}" : "");

        var list = await _v1.GetAsync<List<V1Testimonial>>(url);
        if (list is null) return Array.Empty<TestimonialDto>();

        return list.Select(ToTestimonial).ToList();
    }

    public async Task<IReadOnlyList<TestimonialDto>> GetAdminTestimonialsAsync()
    {
        var list = await _v1.GetAsync<List<V1Testimonial>>("api/v1/admin/testimonials");
        return list is null ? Array.Empty<TestimonialDto>() : list.Select(ToTestimonial).ToList();
    }

    public async Task<TestimonialDto> UpsertTestimonialAsync(TestimonialInput input)
    {
        var body = new
        {
            authorName = input.AuthorName,
            authorRole = input.AuthorRole,
            company = input.Company,
            quote = input.Quote,
            rating = input.Rating,
            kind = input.Kind.ToString(),
            mediaUrl = input.MediaUrl,
            posterUrl = input.PosterUrl,
            durationSeconds = input.DurationSeconds,
            sortOrder = input.SortOrder,
            isPublished = input.IsPublished,
            userId = Guid.TryParse(input.UserId, out var uid) ? uid : (Guid?)null,
            productId = Guid.TryParse(input.ProductId, out var pid) ? pid : (Guid?)null
        };

        var saved = Guid.TryParse(input.Id, out var gid) && gid != Guid.Empty
            ? await _v1.SendAsync<V1Testimonial>("PUT", $"api/v1/admin/testimonials/{gid}", body)
            : await _v1.SendAsync<V1Testimonial>("POST", "api/v1/admin/testimonials", body);

        return ToTestimonial(saved);
    }

    public Task DeleteTestimonialAsync(string id)
        => _v1.SendAsync("DELETE", $"api/v1/admin/testimonials/{RequireGuid(id, "تجربهٔ مشتری")}");

    public async Task<TestimonialDto> SetTestimonialStatusAsync(string id, TestimonialStatus status)
    {
        var saved = await _v1.SendAsync<V1Testimonial>("PATCH",
            $"api/v1/admin/testimonials/{RequireGuid(id, "تجربهٔ مشتری")}/status",
            new { status = status.ToString() });

        return ToTestimonial(saved);
    }

    public async Task<TestimonialDto> SetTestimonialPublishedAsync(string id, bool isPublished)
    {
        var saved = await _v1.SendAsync<V1Testimonial>("PATCH",
            $"api/v1/admin/testimonials/{RequireGuid(id, "تجربهٔ مشتری")}/publish",
            new { isPublished });

        return ToTestimonial(saved);
    }

    public async Task<IReadOnlyList<TestimonialDto>> GetCustomerTestimonialsAsync(string customerId)
    {
        var list = await _v1.GetAsync<List<V1Testimonial>>(
            $"api/v1/admin/customers/{RequireGuid(customerId, "مشتری")}/testimonials");

        return list is null ? Array.Empty<TestimonialDto>() : list.Select(ToTestimonial).ToList();
    }

    /* --------------------- تجربهٔ خودِ مشتری --------------------- */

    public async Task<IReadOnlyList<TestimonialDto>> GetMyTestimonialsAsync()
    {
        var list = await _v1.GetAsync<List<V1Testimonial>>("api/v1/account/testimonials");
        return list is null ? Array.Empty<TestimonialDto>() : list.Select(ToTestimonial).ToList();
    }

    public async Task<TestimonialDto> SubmitMyTestimonialAsync(CustomerTestimonialInput input)
    {
        var saved = await _v1.SendAsync<V1Testimonial>("POST", "api/v1/account/testimonials", new
        {
            kind = input.Kind.ToString(),
            quote = input.Quote,
            mediaUrl = input.MediaUrl,
            posterUrl = input.PosterUrl,
            durationSeconds = input.DurationSeconds
        });

        return ToTestimonial(saved);
    }

    public async Task<TestimonialDto> UpdateMyTestimonialAsync(string id, CustomerTestimonialInput input)
    {
        var saved = await _v1.SendAsync<V1Testimonial>("PUT",
            $"api/v1/account/testimonials/{RequireGuid(id, "تجربه")}", new
            {
                kind = input.Kind.ToString(),
                quote = input.Quote,
                mediaUrl = input.MediaUrl,
                posterUrl = input.PosterUrl,
                durationSeconds = input.DurationSeconds
            });

        return ToTestimonial(saved);
    }

    public Task DeleteMyTestimonialAsync(string id)
        => _v1.SendAsync("DELETE", $"api/v1/account/testimonials/{RequireGuid(id, "تجربه")}");

    private static TestimonialDto ToTestimonial(V1Testimonial t)
        => new(t.Id.ToString(), t.AuthorName, t.AuthorRole, t.Company, t.Quote, t.Rating,
            t.Kind, t.MediaUrl, t.PosterUrl, t.DurationSeconds, t.SortOrder, t.IsPublished,
            t.Status, t.UserId?.ToString(), t.AuthorEmail, t.CreatedAt, t.AuthorAvatarUrl,
            t.ProductId?.ToString(), t.ProductName);

    public async Task<IReadOnlyList<FaqDto>> GetFaqsAsync()
    {
        var list = await _v1.GetAsync<List<V1Faq>>("api/v1/faqs");
        if (list is null) return Array.Empty<FaqDto>();

        return list.Select(f => new FaqDto(f.Id.ToString(), f.Question, f.Answer)).ToList();
    }

    /* ================================ سبد ================================ */

    public async Task<CartDto> GetCartAsync(string sessionKey, string? discountCode = null)
    {
        _v1.SessionKey = sessionKey;

        // کدِ تخفیف در قالبِ کوئری به سبد داده می‌شود تا پیش‌نمایش همان لحظه بیاید.
        // کنترلرِ سبد، کلیدِ مهمان را از query می‌خواند (نه از هدر).
        var key = Uri.EscapeDataString(sessionKey);
        var cart = string.IsNullOrWhiteSpace(discountCode)
            ? await _v1.GetAsync<V1Cart>($"api/v1/cart?sessionKey={key}")
            : await _v1.SendAsync<V1Cart>("POST", "api/v1/cart/discount",
                new { code = discountCode, sessionKey });

        if (cart is null)
        {
            MarkUnauthorized("سبدِ خرید");
            return EmptyCart;
        }
        return ToCart(cart);
    }

    /* ------------------- قیمت‌گذاریِ پیکربندی و افزودن به سبد ------------------- */

    /// <summary>قیمتِ انتخاب‌هایِ مشتری را از سرور می‌گیرد.</summary>
    public async Task<ModuleQuoteDto?> QuoteModulesAsync(IReadOnlyList<ModuleSelectionDto> items)
    {
        if (items.Count == 0)
            return new ModuleQuoteDto(Array.Empty<ModuleQuoteLineDto>(), 0, 0m, "IRT");

        var quote = await _v1.SendAsync<V1ModuleQuote>("POST", "api/v1/catalog/quote",
            new
            {
                items = items.Select(i => new
                {
                    productId = i.ProductId,
                    users = i.Users,
                    extraCompanies = i.ExtraCompanies,
                    includeAndroid = i.IncludeAndroid,
                    includeIos = i.IncludeIos
                })
            });

        return new ModuleQuoteDto(
            quote.Lines.Select(l => new ModuleQuoteLineDto(
                l.ProductId.ToString(), l.ProductName, l.ProductSlug,
                l.CategoryId, l.CategoryName, l.CategorySlug, l.AccentColor,
                new ModulePriceDto(
                    l.Price.BaseToman, l.Price.UsersToman, l.Price.CompaniesToman,
                    l.Price.AndroidToman, l.Price.IosToman, l.Price.TotalToman,
                    l.Price.Users, l.Price.ExtraCompanies,
                    l.Price.IncludeAndroid, l.Price.IncludeIos,
                    l.Price.IncludedUsers, l.Price.IncludedCompanies),
                l.Summary)).ToList(),
            quote.ModuleCount, quote.TotalToman, quote.Currency);
    }

    /// <summary>افزودنِ یک ماژولِ پیکربندی‌شده به سبد.</summary>
    public async Task<CartDto> AddConfiguredToCartAsync(string sessionKey, ModuleSelectionDto selection, int quantity = 1)
    {
        _v1.SessionKey = sessionKey;

        if (!Guid.TryParse(selection.ProductId, out var productId))
            throw new V1ApiException("ماژولِ انتخاب‌شده معتبر نیست.", "invalid_product", 400);

        var cart = await _v1.SendAsync<V1Cart>("POST", "api/v1/cart/items", new
        {
            productId,
            quantity,
            users = selection.Users,
            extraCompanies = selection.ExtraCompanies,
            includeAndroid = selection.IncludeAndroid,
            includeIos = selection.IncludeIos,
            cloudMonths = selection.CloudMonths,
            sessionKey
        });

        return ToCart(cart);
    }

    public async Task<CartDto> AddToCartAsync(string sessionKey, string planId, int quantity = 1)
    {
        _v1.SessionKey = sessionKey;

        if (!Guid.TryParse(planId, out var plan))
            throw new V1ApiException("طرحِ انتخاب‌شده معتبر نیست.", "invalid_plan", 400);

        var cart = await _v1.SendAsync<V1Cart>("POST", "api/v1/cart/items",
            new { planId = plan, quantity, sessionKey });
        return ToCart(cart);
    }

    public async Task<CartDto> UpdateCartItemAsync(string sessionKey, string itemId, int quantity)
    {
        _v1.SessionKey = sessionKey;

        if (!Guid.TryParse(itemId, out var id))
            throw new V1ApiException("ردیفِ سبد معتبر نیست.", "invalid_cart_item", 400);

        var key = Uri.EscapeDataString(sessionKey);
        var cart = await _v1.SendAsync<V1Cart>("PUT", $"api/v1/cart/items/{id}?sessionKey={key}", new { quantity });
        return ToCart(cart);
    }

    public async Task<CartDto> UpdateCartItemConfigurationAsync(string sessionKey, string itemId,
        ModuleSelectionDto selection)
    {
        _v1.SessionKey = sessionKey;

        if (!Guid.TryParse(itemId, out var id))
            throw new V1ApiException("ردیفِ سبد معتبر نیست.", "invalid_cart_item", 400);

        var key = Uri.EscapeDataString(sessionKey);
        var cart = await _v1.SendAsync<V1Cart>("PUT",
            $"api/v1/cart/items/{id}/configuration?sessionKey={key}",
            new
            {
                users = selection.Users,
                extraCompanies = selection.ExtraCompanies,
                includeAndroid = selection.IncludeAndroid,
                includeIos = selection.IncludeIos
            });

        return ToCart(cart);
    }

    public async Task<CartDto> RemoveCartItemAsync(string sessionKey, string itemId)
    {
        _v1.SessionKey = sessionKey;

        if (!Guid.TryParse(itemId, out var id))
            throw new V1ApiException("ردیفِ سبد معتبر نیست.", "invalid_cart_item", 400);

        var key = Uri.EscapeDataString(sessionKey);
        var cart = await _v1.SendAsync<V1Cart>("DELETE", $"api/v1/cart/items/{id}?sessionKey={key}");
        return ToCart(cart);
    }

    public async Task<CartDto> ApplyDiscountAsync(string sessionKey, string code)
    {
        _v1.SessionKey = sessionKey;
        var cart = await _v1.SendAsync<V1Cart>("POST", "api/v1/cart/discount",
            new { code, sessionKey });
        return ToCart(cart);
    }

    /* ============================== سفارش‌ها ============================= */

    public async Task<OrderDto> CheckoutAsync(CheckoutInput input)
    {
        _v1.SessionKey = input.SessionKey;

        var result = await _v1.SendAsync<V1CheckoutResult>("POST", "api/v1/checkout", new
        {
            sessionKey = input.SessionKey,
            requestId = input.RequestId,
            discountCode = input.DiscountCode,
            paymentMethod = input.PaymentMethod,
            billingName = input.BillingName,
            billingCompany = input.BillingCompany,
            billingEmail = input.BillingEmail,
            billingMobile = input.BillingMobile,
            expectedTotalToman = input.ExpectedTotalToman,
            billingCountry = input.BillingCountry,
            vatId = input.VatId,
            notes = input.Notes,
            accountType = input.AccountType.ToString(),
            economicCode = input.EconomicCode,
            nationalId = input.NationalId,
            companyName = input.CompanyName,
        });

        if (!result.PaymentSucceeded)
            throw new V1ApiException(result.Message ?? "پرداخت انجام نشد.", "payment_failed", 409);

        return ToOrder(result.Order);
    }

    public async Task<Paged<OrderDto>> GetOrdersAsync(int page = 1, int pageSize = 10, string? status = null, string? search = null)
    {
        var url = "api/v1/orders" + V1Query.Of(
            ("page", page), ("pageSize", pageSize), ("search", search), ("status", StatusFilter(status)));

        var result = await _v1.GetAsync<V1Paged<V1Order>>(url);
        if (result is null)
        {
            MarkUnauthorized("سفارش‌ها");
            return Paged<OrderDto>.Empty(pageSize);
        }

        return new Paged<OrderDto>(result.Items.Select(ToOrder).ToList(), Meta(result.Meta));
    }

    public async Task<OrderDto?> GetOrderAsync(string id)
    {
        if (!Guid.TryParse(id, out var guid)) return null;
        var order = await _v1.GetAsync<V1Order>($"api/v1/orders/{guid}");
        return order is null ? null : ToOrder(order);
    }

    /// <summary>سفارش‌هایِ همهٔ کاربران — فقط مدیر.</summary>
    public async Task<Paged<OrderDto>> GetAdminOrdersAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null)
    {
        var url = "api/v1/admin/orders" + V1Query.Of(
            ("page", page), ("pageSize", pageSize), ("status", StatusFilter(status)), ("search", search));

        var result = await _v1.GetAsync<V1Paged<V1Order>>(url);
        if (result is null)
        {
            MarkUnauthorized("سفارش‌ها");
            return Paged<OrderDto>.Empty(pageSize);
        }

        return new Paged<OrderDto>(result.Items.Select(ToOrder).ToList(), Meta(result.Meta));
    }

    public async Task<OrderDto> UpdateOrderStatusAsync(string id, OrderStatus status)
    {
        var order = await _v1.SendAsync<V1Order>("PATCH",
            $"api/v1/admin/orders/{RequireGuid(id, "سفارش")}/status",
            new { status = status.ToString() });

        return ToOrder(order);
    }

    /* ============================== فاکتورها ============================= */

    public async Task<Paged<InvoiceDto>> GetInvoicesAsync(int page = 1, int pageSize = 10)
    {
        var url = "api/v1/invoices" + V1Query.Of(("page", page), ("pageSize", pageSize));
        var result = await _v1.GetAsync<V1Paged<V1Invoice>>(url);
        if (result is null)
        {
            MarkUnauthorized("فاکتورها");
            return Paged<InvoiceDto>.Empty(pageSize);
        }

        return new Paged<InvoiceDto>(result.Items.Select(ToInvoice).ToList(), Meta(result.Meta));
    }

    public async Task<InvoiceDto?> GetInvoiceAsync(string id)
    {
        if (!Guid.TryParse(id, out var guid)) return null;
        var invoice = await _v1.GetAsync<V1Invoice>($"api/v1/invoices/{guid}");
        return invoice is null ? null : ToInvoice(invoice);
    }

    /* =============================== لایسنس ============================== */

    public async Task<Paged<LicenseDto>> GetLicensesAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null)
    {
        var url = "api/v1/licenses" + V1Query.Of(
            ("page", page), ("pageSize", pageSize), ("status", StatusFilter(status)), ("search", search));

        var result = await _v1.GetAsync<V1Paged<V1License>>(url);
        if (result is null)
        {
            MarkUnauthorized("لایسنس‌ها");
            return Paged<LicenseDto>.Empty(pageSize);
        }

        return new Paged<LicenseDto>(result.Items.Select(ToLicense).ToList(), Meta(result.Meta));
    }

    /// <summary>
    /// عملیاتِ لایسنس: <c>activate</c> / <c>renew</c> / <c>revoke</c>.
    /// صفحه با نام‌هایِ قدیمی صدا می‌زند (<c>extend</c>)، نسخهٔ ۱ با
    /// <c>renew</c> کار می‌کند؛ ترجمه همین‌جا انجام می‌شود.
    /// </summary>
    public async Task<LicenseDto> LicenseActionAsync(string id, string action, int? days = null, string? machineName = null)
    {
        if (!Guid.TryParse(id, out var guid))
            throw new V1ApiException("لایسنسِ انتخاب‌شده معتبر نیست.", "invalid_license", 400);

        var mapped = action switch
        {
            "extend" => "renew",
            "activate" => "activate",
            _ => "revoke",
        };

        var license = await _v1.SendAsync<V1License>("POST", $"api/v1/licenses/{guid}/action",
            new { action = mapped, days, machineName });
        return ToLicense(license);
    }

    /// <summary>لایسنس‌هایِ همهٔ کاربران — فقط مدیر.</summary>
    public async Task<Paged<LicenseDto>> GetAdminLicensesAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null)
    {
        var url = "api/v1/admin/licenses" + V1Query.Of(
            ("page", page), ("pageSize", pageSize), ("status", StatusFilter(status)), ("search", search));

        var result = await _v1.GetAsync<V1Paged<V1License>>(url);
        if (result is null)
        {
            MarkUnauthorized("لایسنس‌ها");
            return Paged<LicenseDto>.Empty(pageSize);
        }

        return new Paged<LicenseDto>(result.Items.Select(ToLicense).ToList(), Meta(result.Meta));
    }

    /* ======================= نصب و راه‌اندازی =======================
       دانلودِ مستقیم از دورِ ۱۷ بسته شده است (سرور هم ۴۰۳ می‌دهد). جایِ آن:
       مشتری درخواستِ نصب می‌دهد و تیمِ پشتیبانی — حضوری یا آنلاین — نصب
       می‌کند.                                                             */

    public async Task<IReadOnlyList<InstallableProductDto>> GetInstallableProductsAsync()
    {
        var list = await _v1.GetAsync<List<V1InstallableProduct>>("api/v1/installations/installable");
        if (list is null)
        {
            MarkUnauthorized("ماژول‌هایِ قابلِ نصب");
            throw new V1ApiException(LastError ?? "دریافت اطلاعات ممکن نشد.", status: _v1.LastStatus);
        }

        return list.Select(p => new InstallableProductDto(
            p.ProductId.ToString(), p.ProductName, p.ProductSlug, p.ProductImage,
            p.AccentColor, p.Platform, p.LastRequestStatus, p.LastRequestedAt,
            p.CategoryIcon, p.CategorySlug)).ToList();
    }

    public async Task<Paged<CustomerDto>> SearchInstallationCustomersAsync(int page, string? search)
    {
        var url = "api/v1/admin/customers" + V1Query.Of(("page", page), ("pageSize", 20),
            ("search", search), ("role", "Customer"));
        var result = await _v1.GetAsync<V1Paged<V1Customer>>(url);
        if (result is null)
        {
            MarkUnauthorized("مشتریان");
            throw new V1ApiException(LastError ?? "دریافت مشتریان ممکن نشد.", status: _v1.LastStatus);
        }
        return new Paged<CustomerDto>(result.Items.Select(ToCustomer).ToList(), Meta(result.Meta));
    }

    public async Task<IReadOnlyList<InstallableProductDto>> GetCustomerInstallableProductsAsync(string customerId)
    {
        var id = RequireGuid(customerId, "مشتری");
        var list = await _v1.GetAsync<List<V1InstallableProduct>>($"api/v1/admin/customers/{id}/installable-products");
        if (list is null)
        {
            MarkUnauthorized("محصولات قابل نصب مشتری");
            throw new V1ApiException(LastError ?? "دریافت محصولات ممکن نشد.", status: _v1.LastStatus);
        }
        return list.Select(p => new InstallableProductDto(p.ProductId.ToString(), p.ProductName, p.ProductSlug,
            p.ProductImage, p.AccentColor, p.Platform, p.LastRequestStatus, p.LastRequestedAt,
            p.CategoryIcon, p.CategorySlug)).ToList();
    }

    public async Task<InstallationDto> CreateCustomerInstallationAsync(string customerId, CreateInstallationDto input)
    {
        var customer = RequireGuid(customerId, "مشتری");
        var product = RequireGuid(input.ProductId, "محصول");
        var created = await _v1.SendAsync<V1Installation>("POST", $"api/v1/admin/customers/{customer}/installations", new
        {
            productId = product, method = (int)input.Method, preferredAt = input.PreferredAt,
            address = input.Address, city = input.City, phone = input.Phone, notes = input.Notes,
            orderId = string.IsNullOrWhiteSpace(input.OrderId) ? (Guid?)null : RequireGuid(input.OrderId, "سفارش")
        });
        return ToInstallation(created);
    }

    public async Task<IReadOnlyList<InstallationDto>> GetMyInstallationsAsync()
    {
        var list = await _v1.GetAsync<List<V1Installation>>("api/v1/installations");
        if (list is null)
        {
            MarkUnauthorized("درخواست‌هایِ نصب");
            throw new V1ApiException(LastError ?? "دریافت اطلاعات ممکن نشد.", status: _v1.LastStatus);
        }
        return list.Select(ToInstallation).ToList();
    }

    public async Task<InstallationSummaryDto?> GetInstallationSummaryAsync()
    {
        var s = await _v1.GetAsync<V1InstallationSummary>("api/v1/installations/summary");
        if (s is null)
        {
            MarkUnauthorized("خلاصهٔ درخواست‌های نصب");
            throw new V1ApiException(LastError ?? "دریافت اطلاعات ممکن نشد.", status: _v1.LastStatus);
        }
        return new InstallationSummaryDto(s.Pending, s.Scheduled, s.InProgress, s.Completed, s.Canceled);
    }

    public async Task<InstallationDto> CreateInstallationAsync(CreateInstallationDto input)
    {
        if (!Guid.TryParse(input.ProductId, out var productId))
            throw new V1ApiException("ماژولِ انتخاب‌شده معتبر نیست.", "invalid_product", 400);

        var created = await _v1.SendAsync<V1Installation>("POST", "api/v1/installations", new
        {
            productId,
            method = (int)input.Method,
            preferredAt = input.PreferredAt,
            address = input.Address,
            city = input.City,
            phone = input.Phone,
            notes = input.Notes,
            orderId = Guid.TryParse(input.OrderId, out var oid) ? oid : (Guid?)null
        });

        return ToInstallation(created);
    }

    public async Task<InstallationDto> CancelInstallationAsync(string id)
    {
        if (!Guid.TryParse(id, out var gid))
            throw new V1ApiException("درخواستِ نامعتبر.", "invalid_request", 400);

        var updated = await _v1.SendAsync<V1Installation>("POST", $"api/v1/installations/{gid}/cancel");
        return ToInstallation(updated);
    }

    public async Task<Paged<InstallationDto>> GetInstallationsAsync(
        int page = 1, int pageSize = 20, InstallationStatus? status = null, InstallationMethod? method = null)
    {
        var url = $"api/v1/admin/installations?page={page}&pageSize={pageSize}";
        if (status is not null) url += $"&status={(int)status}";
        if (method is not null) url += $"&method={(int)method}";

        var result = await _v1.GetAsync<V1Paged<V1Installation>>(url);
        if (result is null)
        {
            MarkUnauthorized("درخواست‌هایِ نصب");
            return Paged<InstallationDto>.Empty(pageSize);
        }

        return new Paged<InstallationDto>(result.Items.Select(ToInstallation).ToList(), Meta(result.Meta));
    }

    public async Task<InstallationDto> UpdateInstallationAsync(string id, UpdateInstallationDto input)
    {
        if (!Guid.TryParse(id, out var gid))
            throw new V1ApiException("درخواستِ نامعتبر.", "invalid_request", 400);

        var updated = await _v1.SendAsync<V1Installation>("PATCH", $"api/v1/admin/installations/{gid}", new
        {
            status = (int)input.Status,
            scheduledAt = input.ScheduledAt,
            technicianName = input.TechnicianName,
            supportNote = input.SupportNote,
            cancel = input.Cancel
        });

        return ToInstallation(updated);
    }

    private static InstallationDto ToInstallation(V1Installation i) => new(
        i.Id.ToString(), i.ProductId.ToString(), i.ProductName, i.ProductSlug, i.ProductImage,
        i.OrderNumber, i.Method, i.Status, i.PreferredAt, i.ScheduledAt,
        i.Address, i.City, i.Phone, i.Notes, i.SupportNote, i.TechnicianName, i.CompletedAt,
        i.CreatedAt, i.CustomerName, i.CustomerEmail, i.StatusText, i.MethodText,
        i.CategoryIcon, i.CategorySlug, i.CustomerAvatarUrl);

    /* =========================== آموزش (دورِ ۶۴) ===========================
       ثبتِ درخواست با <c>[AllowAnonymous]</c> باز است، پس نشستِ منقضی هم فرمِ
       صفحهٔ «آموزش» را نمی‌شکند؛ فقط پیگیریِ «درخواست‌هایِ من» نشست می‌خواهد. */

    public async Task<TrainingRequestDto> CreateTrainingRequestAsync(CreateTrainingRequestDto input)
    {
        var created = await _v1.SendAsync<V1TrainingRequest>("POST", "api/v1/training-requests", new
        {
            fullName = input.FullName,
            phone = input.Phone,
            email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email,
            company = string.IsNullOrWhiteSpace(input.Company) ? null : input.Company,
            city = string.IsNullOrWhiteSpace(input.City) ? null : input.City,
            topic = input.Topic,
            productId = Guid.TryParse(input.ProductId, out var pid) ? pid : (Guid?)null,
            mode = (int)input.Mode,
            level = (int)input.Level,
            participants = input.Participants,
            preferredAt = input.PreferredAt,
            timeSlot = (int)input.TimeSlot,
            notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes
        });

        return ToTraining(created);
    }

    public async Task<IReadOnlyList<TrainingRequestDto>> GetMyTrainingRequestsAsync()
    {
        var list = await _v1.GetAsync<List<V1TrainingRequest>>("api/v1/training-requests/mine");
        if (list is null)
        {
            MarkUnauthorized("درخواست‌هایِ آموزش");
            return Array.Empty<TrainingRequestDto>();
        }

        return list.Select(ToTraining).ToList();
    }

    public async Task<TrainingSummaryDto?> GetTrainingSummaryAsync()
    {
        var s = await _v1.GetAsync<V1TrainingSummary>("api/v1/training-requests/summary");
        return s is null ? null : new TrainingSummaryDto(s.New, s.Contacted, s.Scheduled, s.Completed, s.Canceled, s.Open, s.Mine);
    }

    public async Task<TrainingRequestDto> CancelTrainingRequestAsync(string id)
    {
        if (!Guid.TryParse(id, out var gid))
            throw new V1ApiException("درخواستِ نامعتبر.", "invalid_request", 400);

        var updated = await _v1.SendAsync<V1TrainingRequest>("POST", $"api/v1/training-requests/{gid}/cancel");
        return ToTraining(updated);
    }

    public async Task<Paged<TrainingRequestDto>> GetTrainingRequestsAsync(
        int page = 1, int pageSize = 20, TrainingStatus? status = null, TrainingMode? mode = null, string? search = null)
    {
        var url = $"api/v1/admin/training-requests?page={page}&pageSize={pageSize}";
        if (status is not null) url += $"&status={(int)status}";
        if (mode is not null) url += $"&mode={(int)mode}";
        if (!string.IsNullOrWhiteSpace(search)) url += $"&search={Uri.EscapeDataString(search)}";

        var result = await _v1.GetAsync<V1Paged<V1TrainingRequest>>(url);
        if (result is null)
        {
            MarkUnauthorized("درخواست‌هایِ آموزش");
            return Paged<TrainingRequestDto>.Empty(pageSize);
        }

        return new Paged<TrainingRequestDto>(result.Items.Select(ToTraining).ToList(), Meta(result.Meta));
    }

    public async Task<TrainingRequestDto> UpdateTrainingRequestAsync(string id, UpdateTrainingRequestDto input)
    {
        if (!Guid.TryParse(id, out var gid))
            throw new V1ApiException("درخواستِ نامعتبر.", "invalid_request", 400);

        var updated = await _v1.SendAsync<V1TrainingRequest>("PATCH", $"api/v1/admin/training-requests/{gid}", new
        {
            status = (int)(input.Cancel ? TrainingStatus.Canceled : input.Status),
            scheduledAt = input.ScheduledAt,
            trainerName = input.TrainerName,
            adminNote = input.AdminNote,
            cancel = input.Cancel
        });

        return ToTraining(updated);
    }

    private static TrainingRequestDto ToTraining(V1TrainingRequest t) => new(
        t.Id.ToString(), t.RequestNumber, t.UserId?.ToString(), t.FullName, t.Phone,
        t.Email, t.Company, t.City, t.Topic,
        t.ProductId?.ToString(), t.ProductName, t.ProductSlug,
        t.Mode, t.Level, t.Participants, t.PreferredAt, t.TimeSlot, t.Notes,
        t.Status, t.ScheduledAt, t.TrainerName, t.AdminNote,
        t.ContactedAt, t.CompletedAt, t.CanceledByCustomer, t.CreatedAt, t.StatusLabel);

    /* =============================== نظرات ============================== */

    public async Task<Paged<ReviewDto>> GetReviewsAsync(int page = 1, int pageSize = 10, string? productId = null, ReviewStatus? status = null)
    {
        // دیدگاه‌هایِ یک محصول: مسیرِ عمومیِ نسخهٔ ۱.
        if (!string.IsNullOrWhiteSpace(productId) && Guid.TryParse(productId, out var pid))
        {
            var list = await _v1.GetAsync<List<V1Review>>($"api/v1/products/{pid}/reviews");
            if (list is not null)
            {
                var items = list.Select(ToReview).ToList();
                var slice = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();
                var total = items.Count;
                return new Paged<ReviewDto>(slice,
                    new PagedMeta(page, pageSize, total, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize))));
            }
        }

        // فهرستِ سراسری (بدونِ محصول) فقط از صفِ بررسیِ مدیر می‌آید.
        var url = "api/v1/admin/reviews" + V1Query.Of(
            ("page", page), ("pageSize", pageSize), ("status", status?.ToString()));

        var queue = await _v1.GetAsync<V1Paged<V1Review>>(url);
        if (queue is null)
        {
            MarkUnauthorized("دیدگاه‌ها");
            return Paged<ReviewDto>.Empty(pageSize);
        }

        return new Paged<ReviewDto>(queue.Items.Select(ToReview).ToList(), Meta(queue.Meta));
    }

    public async Task<ReviewDto> CreateReviewAsync(NewReviewInput input)
    {
        var review = await _v1.SendAsync<V1Review>("POST", "api/v1/reviews", new
        {
            productId = RequireGuid(input.ProductId, "محصول"),
            rating = input.Rating,
            title = input.Title,
            body = input.Body
        });

        return ToReview(review);
    }

    public async Task<ReviewDto> ModerateReviewAsync(string id, ReviewStatus status)
    {
        var review = await _v1.SendAsync<V1Review>("PATCH",
            $"api/v1/admin/reviews/{RequireGuid(id, "دیدگاه")}/status",
            new { status = status.ToString() });

        return ToReview(review);
    }

    public Task DeleteReviewAsync(string id)
        => _v1.SendAsync("DELETE", $"api/v1/admin/reviews/{RequireGuid(id, "دیدگاه")}");

    /// <summary>فهرستِ مدیریتیِ دیدگاه‌ها — همهٔ کاربران، همهٔ وضعیت‌ها.</summary>
    public async Task<Paged<ReviewDto>> GetAdminReviewsAsync(int page = 1, int pageSize = 10, ReviewStatus? status = null)
    {
        var url = "api/v1/admin/reviews" + V1Query.Of(
            ("page", page), ("pageSize", pageSize), ("status", status?.ToString()));

        var result = await _v1.GetAsync<V1Paged<V1Review>>(url);
        if (result is null)
        {
            MarkUnauthorized("دیدگاه‌ها");
            return Paged<ReviewDto>.Empty(pageSize);
        }

        return new Paged<ReviewDto>(result.Items.Select(ToReview).ToList(), Meta(result.Meta));
    }

    /* =============================== تیکت‌ها ============================= */

    public async Task<Paged<TicketDto>> GetTicketsAsync(int page = 1, int pageSize = 10, string? status = null, string? search = null)
    {
        var url = "api/v1/tickets" + V1Query.Of(
            ("page", page), ("pageSize", pageSize), ("status", StatusFilter(status)), ("search", search));

        var result = await _v1.GetAsync<V1Paged<V1Ticket>>(url);
        if (result is null)
        {
            MarkUnauthorized("تیکت‌ها");
            return Paged<TicketDto>.Empty(pageSize);
        }

        return new Paged<TicketDto>(result.Items.Select(ToTicket).ToList(), Meta(result.Meta));
    }

    public async Task<TicketDetailDto?> GetTicketAsync(string id)
    {
        if (!Guid.TryParse(id, out var guid)) return null;
        var ticket = await _v1.GetAsync<V1TicketDetail>($"api/v1/tickets/{guid}");
        return ticket is null ? null : ToTicketDetail(ticket);
    }

    public async Task<TicketDto> CreateTicketAsync(NewTicketInput input)
    {
        var detail = await _v1.SendAsync<V1TicketDetail>("POST", "api/v1/tickets", new
        {
            productId = Guid.TryParse(input.ProductId, out var pid) ? pid : (Guid?)null,
            subject = input.Subject,
            category = input.Category,
            priority = input.Priority.ToString(),
            environment = input.Environment,
            message = input.Message
        });
        return ToTicketSummary(detail);
    }

    /// <summary>تیکت‌هایِ همهٔ کاربران — فقط مدیر.</summary>
    public async Task<Paged<TicketDto>> GetAdminTicketsAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null)
    {
        var url = "api/v1/admin/tickets" + V1Query.Of(
            ("page", page), ("pageSize", pageSize), ("status", status), ("search", search));

        var result = await _v1.GetAsync<V1Paged<V1Ticket>>(url);
        if (result is null)
        {
            MarkUnauthorized("تیکت‌ها");
            return Paged<TicketDto>.Empty(pageSize);
        }

        return new Paged<TicketDto>(result.Items.Select(ToTicket).ToList(), Meta(result.Meta));
    }

    /// <summary>
    /// تغییرِ وضعیتِ تیکت از سویِ پشتیبانی، با پاسخِ اختیاری در همان درخواست.
    /// </summary>
    public async Task<TicketDetailDto> UpdateAdminTicketStatusAsync(string id, TicketStatus status, string? reply = null)
    {
        var detail = await _v1.SendAsync<V1TicketDetail>("PATCH",
            $"api/v1/admin/tickets/{RequireGuid(id, "تیکت")}/status",
            new { status = status.ToString(), reply });

        return ToTicketDetail(detail);
    }

    public async Task<TicketDetailDto> AddTicketMessageAsync(string id, string body, TicketStatus? status = null)
    {
        if (!Guid.TryParse(id, out var guid))
            throw new V1ApiException("تیکتِ انتخاب‌شده معتبر نیست.", "invalid_ticket", 400);

        // وضعیت هم فرستاده می‌شود؛ پیش‌تر فراموش شده بود و کادرِ «تیکت را ببند»
        // هیچ اثری نداشت (پاسخ می‌رفت، تیکت باز می‌ماند).
        var detail = await _v1.SendAsync<V1TicketDetail>("POST", $"api/v1/tickets/{guid}/messages",
            new { body, status = status?.ToString() });
        return ToTicketDetail(detail);
    }

    public async Task<TicketDetailDto> CloseTicketAsync(string id)
    {
        var guid = RequireGuid(id, "تیکت");

        var detail = await _v1.SendAsync<V1TicketDetail>("POST", $"api/v1/tickets/{guid}/close", new { });
        return ToTicketDetail(detail);
    }

    /* ================================ احراز ============================== */

    // صفحه‌هایِ ورود/ثبت‌نام از AuthState استفاده می‌کنند؛ این دو متد برایِ
    // سازگاریِ IStoreApi مانده‌اند و همان قراردادِ نسخهٔ ۱ را صدا می‌زنند.
    public async Task<UserDto?> LoginAsync(string identifier, string password)
    {
        try
        {
            // سرور هر دو را می‌پذیرد؛ کلیدِ JSON به احترامِ قراردادِ موجود «email» مانده است.
            var result = await _v1.SendAsync<V1AuthResult>("POST", "api/v1/auth/login",
                new { email = identifier, identifier, password });
            _v1.AccessToken = result.Token;
            return ToUser(result.User);
        }
        catch (V1ApiException ex)
        {
            LastError = ex.Message;
            return null;
        }
    }

    public async Task<UserDto?> RegisterAsync(string fullName, string email, string password, string? company, string? country)
    {
        try
        {
            var result = await _v1.SendAsync<V1AuthResult>("POST", "api/v1/auth/register",
                new { fullName, email, password, company, country });
            _v1.AccessToken = result.Token;
            return ToUser(result.User);
        }
        catch (V1ApiException ex)
        {
            LastError = ex.Message;
            return null;
        }
    }

    public async Task<UserDto> UpdateProfileAsync(string fullName, string? company, string? phone, string? country, string? email = null)
    {
        var user = await _v1.SendAsync<V1User>("PUT", "api/v1/account/me",
            new { fullName, company, phone, country, email });
        return ToUser(user);
    }

    public async Task<UserDto> UpdateAvatarAsync(Stream content, string fileName, string contentType)
    {
        var user = await _v1.UploadAsync<V1User>("api/v1/account/avatar", content, fileName, contentType);
        return ToUser(user);
    }

    public async Task<UserDto> RemoveAvatarAsync()
    {
        var user = await _v1.SendAsync<V1User>("DELETE", "api/v1/account/avatar");
        return ToUser(user);
    }

    /// <summary>تغییرِ رمز؛ اگر رمزِ فعلی غلط باشد پیامِ سرور برمی‌گردد.</summary>
    public async Task<bool> ChangePasswordAsync(string current, string next)
    {
        try
        {
            await _v1.SendAsync("POST", "api/v1/account/password",
                new { currentPassword = current, newPassword = next });
            return true;
        }
        catch (V1ApiException ex)
        {
            LastError = ex.Message;
            return false;
        }
    }

    private void ClearError() => LastError = null;

    /// <summary>تنظیماتِ پیش‌فرض تا صفحهٔ نخست در نبودِ سرور سفید نشود.</summary>
    private static SiteSettingsDto DefaultSettings()
        => new("فروغ آریا پارسیان", "", "", "",
               "مجموعهٔ نرم‌افزار یکپارچه برای کسب‌وکار شما",
               "ماژول‌های ERP، برنامه‌های دسکتاپ و افزونه‌ها — با پشتیبانی، بروزرسانی و نصبِ رایگان.",
               900, 14, false, "", About: AboutContentDefaults.Create(),
               Agencies: AgencyContentDefaults.Create());

    /// <summary>سبدِ خالیِ صادق — برایِ وقتی سرور پاسخ نمی‌دهد.</summary>
    private static CartDto EmptyCart
        => new("", Array.Empty<CartItemDto>(), 0, 0, 0, 0, 0, null, "IRT");

    /// <summary>
    /// زبانهٔ «همه» در رابط یعنی «بی‌فیلتر». نسخهٔ ۱ مقدار را به enum تبدیل می‌کند و
    /// «all» را نمی‌شناسد (۴۰۰ می‌داد)؛ پس همان‌جا به null تبدیل می‌شود.
    /// </summary>
    private static string? StatusFilter(string? status)
        => string.IsNullOrWhiteSpace(status) || status.Equals("all", StringComparison.OrdinalIgnoreCase)
            ? null
            : status;

    /// <summary>خطایِ مشترکِ «نشست داریم ولی نسخهٔ ۱ جواب نداد».</summary>
    private void MarkUnauthorized(string what)
        => LastError = _v1.LastStatus is 401 or 403
            ? "نشستِ شما معتبر نیست؛ لطفاً دوباره وارد شوید."
            : $"دریافتِ {what} از سرور ممکن نشد.";

    /* ============================== داشبورد ============================== */

    /// <summary>وضعیتِ پایگاه‌داده؛ اگر سرور پاسخ نداد، کارت در پنل پنهان می‌مانَد.</summary>
    public async Task<DatabaseStatusDto?> GetDatabaseStatusAsync()
    {
        var status = await _v1.GetAsync<V1DatabaseStatus>("api/v1/admin/system/database");
        if (status is null) return null;

        return new DatabaseStatusDto(
            status.Provider ?? "—", status.Location, status.SizeBytes, status.Reachable,
            status.Counts?.Products ?? 0, status.Counts?.Categories ?? 0, status.Counts?.Users ?? 0,
            status.Counts?.Orders ?? 0, status.Counts?.Licenses ?? 0, status.Counts?.Articles ?? 0,
            status.ConnectionSource);
    }

    public async Task<AdminOverviewDto> GetAdminOverviewAsync()
    {
        var o = await _v1.GetAsync<V1AdminOverview>("api/v1/admin/overview");
        if (o is null)
        {
            MarkUnauthorized("نمایِ کلیِ مدیریت");
            return new AdminOverviewDto(
                0, 0, 0, 0, 0, 0, 0, 0,
                Array.Empty<RevenuePointDto>(), Array.Empty<TopProductDto>(),
                Array.Empty<OrderDto>(), Array.Empty<TicketDto>());
        }

        return new AdminOverviewDto(
            o.TotalProducts, o.TotalCustomers, o.OpenTickets, o.PendingReviews,
            o.ActiveLicenses, o.ExpiringLicenses,
            o.RevenueThisMonthToman, o.RevenueLastMonthToman,
            o.RevenueSeries.Select(r => new RevenuePointDto(r.Label, r.TotalToman)).ToList(),
            o.TopProducts.Select(t => new TopProductDto(
                t.ProductId.ToString(), t.Name, t.Slug, t.UnitsSold, t.RevenueToman, t.AccentColor)).ToList(),
            o.RecentOrders.Select(ToOrder).ToList(),
            o.RecentTickets.Select(ToTicket).ToList());
    }
    public async Task<CustomerOverviewDto> GetCustomerOverviewAsync()
    {
        var o = await _v1.GetAsync<V1CustomerOverview>("api/v1/account/overview");
        if (o is null)
        {
            MarkUnauthorized("نمایِ کلیِ حساب");
            return new CustomerOverviewDto(
                0, 0, 0, 0, 0, 0, 0,
                Array.Empty<OrderDto>(), Array.Empty<LicenseDto>(), Array.Empty<RevenuePointDto>());
        }

        return new CustomerOverviewDto(
            o.OrderCount, o.ActiveLicenses, o.ExpiringLicenses, o.OpenTickets,
            o.TotalSpentToman, o.AvailableDownloads, o.OutstandingInvoicesToman,
            o.RecentOrders.Select(ToOrder).ToList(),
            o.ExpiringLicensesList.Select(ToLicense).ToList(),
            o.SpendSeries.Select(p => new RevenuePointDto(p.Label, p.TotalToman)).ToList());
    }

    public async Task<Paged<CustomerDto>> GetCustomersAsync(
        int page = 1, int pageSize = 10, string? search = null, Role? role = null)
    {
        var url = "api/v1/admin/customers" + V1Query.Of(
            ("page", page), ("pageSize", pageSize), ("search", search),
            ("role", role?.ToString()));

        var result = await _v1.GetAsync<V1Paged<V1Customer>>(url);
        if (result is null)
        {
            MarkUnauthorized("کاربران");
            return Paged<CustomerDto>.Empty(pageSize);
        }

        return new Paged<CustomerDto>(result.Items.Select(ToCustomer).ToList(), Meta(result.Meta));
    }

    public async Task<Paged<CustomerDto>> SearchStoryCustomersAsync(int page, string? search)
    {
        var url = "api/v1/admin/customers" + V1Query.Of(("page", page), ("pageSize", 20), ("search", search));
        var result = await _v1.GetAsync<V1Paged<V1Customer>>(url);
        if (result is null)
        {
            MarkUnauthorized("مشتریان");
            throw new V1ApiException(LastError ?? "دریافت مشتریان ممکن نشد.", status: _v1.LastStatus);
        }
        return new Paged<CustomerDto>(result.Items.Select(ToCustomer).ToList(), Meta(result.Meta));
    }

    public async Task<Paged<ProductListItemDto>> SearchStoryProductsAsync(int page, string? search)
    {
        var url = "api/v1/products" + V1Query.Of(("page", page), ("pageSize", 20), ("search", search), ("sort", SortKey("name")));
        var result = await _v1.GetAsync<V1Paged<V1ProductListItem>>(url);
        if (result is null)
        {
            MarkUnauthorized("محصولات");
            throw new V1ApiException(LastError ?? "دریافت محصولات ممکن نشد.", status: _v1.LastStatus);
        }
        return new Paged<ProductListItemDto>(result.Items.Select(ToListItem).ToList(), Meta(result.Meta));
    }

    public async Task<CustomerDto> UpdateCustomerAsync(string id, string fullName, string? company, Role role, bool locked, string? phone = null)
    {
        var user = await _v1.SendAsync<V1Customer>("PUT",
            $"api/v1/admin/customers/{RequireGuid(id, "کاربر")}",
            new { role = role.ToString(), locked, fullName, company, phone });

        return ToCustomer(user);
    }

    public async Task<CustomerDto> SetCustomerAvatarAsync(string id, string? avatarUrl, string? previousUrl = null)
    {
        var user = await _v1.SendAsync<V1Customer>("PUT",
            $"api/v1/admin/customers/{RequireGuid(id, "مشتری")}/avatar",
            new { avatarUrl, previousUrl });

        return ToCustomer(user);
    }

    public async Task<CustomerDto> CreateCustomerAsync(NewCustomerInput input)
    {
        var user = await _v1.SendAsync<V1Customer>("POST", "api/v1/admin/customers", new
        {
            fullName = input.FullName,
            email = input.Email,
            password = input.Password,
            company = input.Company,
            phone = input.Phone
        });

        return ToCustomer(user);
    }

    /* ============================== تخفیف‌ها ============================= */

    /// <summary>نسخهٔ ۱ فهرست را صفحه‌بندی می‌کند؛ پنل همه را یک‌جا می‌خواهد.</summary>
    public async Task<IReadOnlyList<DiscountCodeDto>> GetDiscountCodesAsync()
    {
        var result = await _v1.GetAsync<V1Paged<V1Discount>>("api/v1/admin/discounts?pageSize=100");
        if (result is null)
        {
            MarkUnauthorized("کدهایِ تخفیف");
            return Array.Empty<DiscountCodeDto>();
        }

        return result.Items.Select(ToDiscount).ToList();
    }

    public async Task<DiscountCodeDto> UpsertDiscountAsync(DiscountCodeDto code)
    {
        var input = new
        {
            code = code.Code,
            description = code.Description,
            percentOff = code.PercentOff,
            maxRedemptions = code.MaxRedemptions,
            expiresAt = code.ExpiresAt,
            isActive = code.IsActive
        };

        var saved = Guid.TryParse(code.Id, out var gid) && gid != Guid.Empty
            ? await _v1.SendAsync<V1Discount>("PUT", $"api/v1/admin/discounts/{gid}", input)
            : await _v1.SendAsync<V1Discount>("POST", "api/v1/admin/discounts", input);

        return ToDiscount(saved);
    }

    public Task DeleteDiscountAsync(string id)
        => _v1.SendAsync("DELETE", $"api/v1/admin/discounts/{RequireGuid(id, "کدِ تخفیف")}");

    /* =========================== کاتالوگ (مدیر) ========================= */

    public async Task<ProductDetailDto> UpsertProductAsync(ProductDetailDto product)
    {
        var input = new
        {
            name = product.Name,
            slug = product.Slug,
            tagline = product.Tagline,
            description = product.Description,
            type = product.Type.ToString(),
            platforms = product.Platforms ?? new[] { "Windows" },
            platform = product.Platform,
            version = product.Version,
            basePriceToman = product.BasePriceToman,
            cloudEnabled = product.CloudEnabled,
            cloudMonthlyPriceToman = product.CloudMonthlyPriceToman,
            cloudAnnualPriceToman = product.CloudAnnualPriceToman,
            accentColor = product.AccentColor,
            heroImage = product.HeroImage,
            isFeatured = product.IsFeatured,
            isActive = product.IsActive,
            trialDays = product.TrialDays,
            popularity = product.Popularity,
            features = product.Features,
            systemRequirements = product.SystemRequirements,
            gallery = product.Gallery,
            demoVideoUrl = product.DemoVideoUrl,
            audience = product.Audience.ToString(),
            categoryId = RequireGuid(product.CategoryId, "دسته")
        };

        var saved = Guid.TryParse(product.Id, out var gid) && gid != Guid.Empty
            ? await _v1.SendAsync<V1ProductDetail>("PUT", $"api/v1/products/{gid}", input)
            : await _v1.SendAsync<V1ProductDetail>("POST", "api/v1/products", input);

        var detail = ToDetail(saved);
        await SyncPlansAsync(detail, product.Plans);
        return detail;
    }

    /// <summary>
    /// فرمِ محصول، طرح‌ها را همراهِ خودش می‌فرستد ولی API طرح‌ها را در مسیرِ جدا
    /// نگه می‌دارد. اینجا اختلاف جبران می‌شود: طرح‌هایِ تازه ساخته و طرح‌هایِ
    /// برداشته‌شده حذف می‌شوند، وگرنه بخشِ «طرح‌های قیمت» فقط تزئینی می‌بود.
    /// </summary>
    private async Task SyncPlansAsync(ProductDetailDto product, IReadOnlyList<PlanDto> wanted)
    {
        var toCreate = wanted.Where(p => !Guid.TryParse(p.Id, out _)).ToList();

        foreach (var plan in toCreate)
        {
            await _v1.SendAsync<V1Plan>("POST", $"api/v1/products/{RequireGuid(product.Id, "محصول")}/plans", new
            {
                name = plan.Name,
                tier = plan.Tier.ToString(),
                billingType = plan.BillingType.ToString(),
                priceToman = plan.PriceToman,
                seats = plan.Seats,
                description = plan.Description,
                isPopular = plan.IsPopular,
                licenseMonths = plan.LicenseMonths
            });
        }

        var keep = wanted.Where(p => Guid.TryParse(p.Id, out _)).Select(p => p.Id).ToHashSet();

        foreach (var old in product.Plans.Where(e => !keep.Contains(e.Id)))
            await _v1.SendAsync("DELETE", $"api/v1/plans/{RequireGuid(old.Id, "طرح")}");
    }

    public async Task FixAnnualPlanDurationAsync(string planId)
    {
        await _v1.SendAsync<V1Plan>("PUT", $"api/v1/plans/{RequireGuid(planId, "طرح")}/annual-duration", new { });
    }

    public Task DeleteProductAsync(string id)
        => _v1.SendAsync("DELETE", $"api/v1/products/{RequireGuid(id, "محصول")}");

    /* ================================ پیامک ================================
       مسیرها زیرِ api/v1/admin/sms هستند و فقط با نقشِ مدیر جواب می‌دهند. */
    public async Task<SmsSettingsDto> GetSmsSettingsAsync()
    {
        var s = await _v1.GetAsync<V1SmsSettings>("api/v1/admin/sms/settings");
        if (s is null) MarkUnauthorized("تنظیماتِ پیامک");
        return ToSmsSettings(s);
    }

    public async Task<SmsSettingsDto> SaveSmsSettingsAsync(SmsSettingsDto settings)
    {
        var saved = await _v1.SendAsync<V1SmsSettings>("PUT", "api/v1/admin/sms/settings", new
        {
            enabled = settings.Enabled,
            // کلیدِ خالی/ماسک‌شده یعنی «دست نزن» — سرور همان را نگه می‌دارد.
            apiKey = settings.ApiKeyMasked.Contains('•') ? null : settings.ApiKeyMasked,
            senderNumber = settings.SenderNumber,
            adminNumber = settings.AdminNumber,
            sdkSendEnabled = settings.SdkSendEnabled
        });

        return ToSmsSettings(saved);
    }

    public async Task<IReadOnlyList<SmsTemplateDto>> GetSmsTemplatesAsync()
    {
        var items = await _v1.GetAsync<List<V1SmsTemplate>>("api/v1/admin/sms/templates");
        if (items is null)
        {
            MarkUnauthorized("الگوهایِ پیامک");
            return Array.Empty<SmsTemplateDto>();
        }

        return items.Select(ToSmsTemplate).ToList();
    }

    public async Task<SmsTemplateDto> SaveSmsTemplateAsync(SmsTemplateDto template)
    {
        var saved = await _v1.SendAsync<V1SmsTemplate>("PUT",
            $"api/v1/admin/sms/templates/{RequireGuid(template.Id, "الگویِ پیامک")}",
            new { patternCode = template.PatternCode, body = template.Body, isActive = template.IsActive });

        return saved is null ? template : ToSmsTemplate(saved);
    }

    public async Task<Paged<SmsLogDto>> GetSmsLogsAsync(int page = 1, int pageSize = 20, string? search = null)
    {
        var url = "api/v1/admin/sms/logs" + V1Query.Of(("page", page), ("pageSize", pageSize), ("search", search));
        var result = await _v1.GetAsync<V1Paged<V1SmsLog>>(url);
        if (result is null)
        {
            MarkUnauthorized("گزارشِ پیامک");
            return Paged<SmsLogDto>.Empty(pageSize);
        }

        return new Paged<SmsLogDto>(
            result.Items.Select(l => new SmsLogDto(
                l.Id.ToString(), l.To, l.TemplateKey, l.TemplateTitle, l.PatternCode,
                l.Body, l.Status, l.Error, l.ProviderMessageId, l.Reference, l.CreatedAt)).ToList(),
            new PagedMeta(result.Meta.Page, result.Meta.PageSize, result.Meta.TotalCount, result.Meta.TotalPages));
    }

    public async Task<SmsTestResultDto> SendTestSmsAsync(string phone, string? templateKey = null)
    {
        var result = await _v1.SendAsync<V1SmsTestResult>("POST", "api/v1/admin/sms/test",
            new { phone, templateKey });

        return result is null
            ? new SmsTestResultDto(false, false, "پاسخی از سرور نرسید.", null)
            : new SmsTestResultDto(result.Success, result.Skipped, result.Message, result.ProviderMessageId);
    }

    /* ============================== چت‌بات (دورِ ۷۲) ============================== */

    public async Task<(bool Enabled, string Welcome)> GetChatWelcomeAsync()
    {
        var w = await _v1.GetAsync<V1ChatWelcome>("api/v1/chat/welcome");
        // نبودِ پاسخ (سرورِ خاموش) یعنی ویجت نباید مزاحم شود؛ متنِ پیش‌فرض هم لازم نیست.
        return w is null ? (false, "") : (w.Enabled, w.Welcome);
    }

    public async Task<ChatReplyDto> AskChatbotAsync(string message, string? sessionKey, string? pageUrl = null)
    {
        var reply = await _v1.SendAsync<V1ChatReply>("POST", "api/v1/chat/ask", new
        {
            message,
            sessionKey,
            pageUrl
        });

        return new ChatReplyDto(reply.ConversationId.ToString(), reply.Answer, reply.Source, reply.Matched,
            reply.LinkUrl, reply.LinkLabel, reply.Suggestions);
    }

    public async Task<ChatbotSettingsDto> GetChatbotSettingsAsync()
    {
        var s = await _v1.GetAsync<V1ChatbotSettings>("api/v1/admin/chat/settings");
        if (s is null) MarkUnauthorized("تنظیماتِ چت‌بات");
        return ToChatbotSettings(s);
    }

    public async Task<ChatbotSettingsDto> SaveChatbotSettingsAsync(ChatbotSettingsDto settings)
    {
        var saved = await _v1.SendAsync<V1ChatbotSettings>("PUT", "api/v1/admin/chat/settings", new
        {
            enabled = settings.Enabled,
            // کلیدِ خالی/ماسک‌شده یعنی «دست نزن» — همان قاعدهٔ پیامک.
            apiKey = settings.ApiKeyMasked.Contains('•') ? null : settings.ApiKeyMasked,
            baseUrl = settings.BaseUrl,
            model = settings.Model,
            welcome = settings.Welcome
        });

        return ToChatbotSettings(saved);
    }

    public async Task<Paged<ChatConversationDto>> GetChatConversationsAsync(
        int page = 1, int pageSize = 15, bool? unansweredOnly = null, string? search = null)
    {
        var url = "api/v1/admin/chat/conversations" + V1Query.Of(
            ("page", page), ("pageSize", pageSize),
            ("unansweredOnly", unansweredOnly == true ? "true" : null), ("search", search));

        var result = await _v1.GetAsync<V1Paged<V1ChatConversation>>(url);
        if (result is null)
        {
            MarkUnauthorized("گفت‌وگوهایِ چت‌بات");
            return Paged<ChatConversationDto>.Empty(pageSize);
        }

        return new Paged<ChatConversationDto>(
            result.Items.Select(c => new ChatConversationDto(
                c.Id.ToString(), c.UserName, c.GuestName, c.PageUrl,
                c.UserMessageCount, c.UnansweredCount, c.LastActivityAt, c.CreatedAt)).ToList(),
            Meta(result.Meta));
    }

    public async Task<ChatConversationDetailDto?> GetChatConversationAsync(string id)
    {
        if (!Guid.TryParse(id, out var guid)) return null;
        var c = await _v1.GetAsync<V1ChatConversationDetail>($"api/v1/admin/chat/conversations/{guid}");
        if (c is null) return null;

        return new ChatConversationDetailDto(c.Id.ToString(), c.UserName, c.GuestName, c.PageUrl, c.CreatedAt,
            c.Messages.Select(m => new ChatMessageDto(
                m.Id.ToString(), m.Role, m.Body, m.Source, m.LinkUrl, m.CreatedAt)).ToList());
    }

    public Task PromoteChatMessageAsync(string messageId, string? question = null, string? answer = null)
        => _v1.SendAsync("POST", $"api/v1/admin/chat/messages/{Guid.Parse(messageId)}/promote",
            new { question, answer });

    private static ChatbotSettingsDto ToChatbotSettings(V1ChatbotSettings? s) => s is null
        ? new ChatbotSettingsDto(true, false, "", "", "gpt-4o-mini", "", null)
        : new ChatbotSettingsDto(s.Enabled, s.HasApiKey, s.ApiKeyMasked, s.BaseUrl, s.Model, s.Welcome, s.UpdatedAt);

    private static SmsSettingsDto ToSmsSettings(V1SmsSettings? s) => s is null
        ? new SmsSettingsDto(false, "kavenegar", false, "", "", "", null)
        : new SmsSettingsDto(s.Enabled, s.Provider, s.HasApiKey, s.ApiKeyMasked,
            s.SenderNumber, s.AdminNumber, s.UpdatedAt, s.SdkSendEnabled);

    private static SmsTemplateDto ToSmsTemplate(V1SmsTemplate t) => new(
        t.Id.ToString(), t.Key, t.Title, t.Audience, t.PatternCode,
        t.Body, t.TokenHint, t.IsActive, t.UpdatedAt);

    /* ============================== اعلان‌ها ============================= */

    public async Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync()
    {
        var result = await _v1.GetAsync<V1Paged<V1Notification>>("api/v1/notifications?pageSize=50");
        if (result is null)
        {
            MarkUnauthorized("اعلان‌ها");
            return Array.Empty<NotificationDto>();
        }

        return result.Items.Select(n => new NotificationDto(
            n.Id.ToString(), n.UserId.ToString(), n.Title, n.Body,
            n.Kind, n.IsRead, n.CreatedAt, n.Link)).ToList();
    }

    public async Task MarkNotificationReadAsync(string id)
    {
        if (!Guid.TryParse(id, out var guid)) return;
        await _v1.SendAsync("POST", $"api/v1/notifications/{guid}/read");
    }

    /* =============================== محتوا ============================== */

    public async Task<Paged<ArticleDto>> GetArticlesAsync(int page = 1, int pageSize = 9, bool publishedOnly = true)
    {
        // پنلِ مدیریت پیش‌نویس‌ها را هم می‌خواهد؛ مسیرِ مدیریتی جداگانه است.
        var url = (publishedOnly ? "api/v1/articles" : "api/v1/admin/articles")
                + V1Query.Of(("page", page), ("pageSize", pageSize));
        var result = await _v1.GetAsync<V1Paged<V1Article>>(url);
        if (result is null)
        {
            MarkUnauthorized("مقاله‌ها");
            return Paged<ArticleDto>.Empty(pageSize);
        }

        return new Paged<ArticleDto>(
            result.Items.Select(ToArticle).ToList(),
            new PagedMeta(result.Meta.Page, result.Meta.PageSize, result.Meta.TotalCount, result.Meta.TotalPages));
    }

    public async Task<ArticleDto?> GetArticleBySlugAsync(string slug)
    {
        var a = await _v1.GetAsync<V1Article>($"api/v1/articles/{Uri.EscapeDataString(slug)}");
        return a is null ? null : ToArticle(a);
    }

    public async Task<ArticleDto> UpsertArticleAsync(ArticleInput input)
    {
        var body = new
        {
            title = input.Title,
            slug = input.Slug,
            excerpt = input.Excerpt,
            body = input.Body,
            category = input.Category,
            isPublished = input.IsPublished,
            readMinutes = input.ReadMinutes
        };

        var saved = Guid.TryParse(input.Id, out var gid) && gid != Guid.Empty
            ? await _v1.SendAsync<V1Article>("PUT", $"api/v1/admin/articles/{gid}", body)
            : await _v1.SendAsync<V1Article>("POST", "api/v1/admin/articles", body);

        return ToArticle(saved);
    }

    public Task DeleteArticleAsync(string id)
        => _v1.SendAsync("DELETE", $"api/v1/admin/articles/{RequireGuid(id, "مقاله")}");

    public async Task<IReadOnlyList<DemoRequestDto>> GetMyDemoRequestsAsync()
    {
        var result = await _v1.GetAsync<V1Paged<V1DemoRequest>>("api/v1/account/demo-requests?pageSize=100");
        if (result is null) { MarkUnauthorized("درخواست‌های دمو"); return Array.Empty<DemoRequestDto>(); }
        return result.Items.Select(d => new DemoRequestDto(d.Id.ToString(), d.ProductId?.ToString(), d.ProductName,
            d.Name, d.Email, d.Company, d.CompanySize, d.Phone, d.Message, d.Status, d.CreatedAt, d.Topic)).ToList();
    }

    public async Task<IReadOnlyList<DemoRequestDto>> GetDemoRequestsAsync(string? status = null)
    {
        var url = "api/v1/admin/demo-requests" + V1Query.Of(("pageSize", 100), ("status", StatusFilter(status)));
        var result = await _v1.GetAsync<V1Paged<V1DemoRequest>>(url);
        if (result is null)
        {
            MarkUnauthorized("درخواست‌هایِ دمو");
            return Array.Empty<DemoRequestDto>();
        }

        return result.Items.Select(d => new DemoRequestDto(
            d.Id.ToString(), d.ProductId?.ToString(), d.ProductName, d.Name, d.Email, d.Company,
            d.CompanySize, d.Phone, d.Message, d.Status, d.CreatedAt, d.Topic)).ToList();
    }

    public Task UpdateDemoRequestStatusAsync(string id, DemoRequestStatus status)
        => _v1.SendAsync("PATCH", $"api/v1/admin/demo-requests/{RequireGuid(id, "درخواستِ دمو")}/status",
            new { status = status.ToString() });

    /* ============================ فرم‌هایِ عمومی ========================== */

    public Task SubmitContactAsync(string name, string email, string? company, string topic, string message,
        string? phone = null)
        => _v1.SendAsync("POST", "api/v1/contact", new { name, email, company, topic, message, phone });

    public Task SubmitDemoRequestAsync(string? productId, string name, string email, string? company,
        string? companySize, string? message, string? topic = null, string? phone = null)
        => _v1.SendAsync("POST", "api/v1/demo-requests", new
        {
            productId = Guid.TryParse(productId, out var pid) ? pid : (Guid?)null,
            name, email, company, companySize, message, topic, phone
        });

    /* ============================== نگاشت‌ها ============================== */

    /// <summary>شناسهٔ متنیِ رابط را به Guid تبدیل می‌کند؛ پیامِ فارسی می‌دهد.</summary>
    private static Guid RequireGuid(string? id, string what)
        => Guid.TryParse(id, out var g) && g != Guid.Empty
            ? g
            : throw new InvalidOperationException($"شناسهٔ {what} معتبر نیست.");

    private static SiteSettingsDto ToSettings(V1Settings s) => new(
        s.SiteName, s.SupportEmail, s.SalesEmail, s.SupportPhone,
        s.HeroHeadline, s.HeroSubheading, s.TaxRateBps, s.TrialDays,
        s.MaintenanceMode, s.Announcement, s.LogoUrl, s.SupportHours,
        s.InstallationFeeEnabled, s.InstallationFeeToman, s.OfficeAddress, s.OfficeMapUrl,
        s.About, s.Agencies, s.SocialLinks, s.SiteRules);

    private static CategoryDto ToCategory(V1Category c) => new(
        c.Id.ToString(), c.Name, c.Slug, c.Description, c.Icon, c.ProductCount,
        c.Pricing is null ? null : new CategoryPricingDto(
            c.Pricing.PricePerUserToman, c.Pricing.PricePerExtraCompanyToman,
            c.Pricing.PriceAndroidToman, c.Pricing.PriceIosToman,
            c.Pricing.UsersIncluded, c.Pricing.CompaniesIncluded,
            c.Pricing.MaxUsers, c.Pricing.MaxExtraCompanies,
            c.Pricing.AllowMultiCompany, c.Pricing.AllowMobileAddons,
            c.Pricing.PackageWebPriceToman, c.Pricing.PackageAndroidPriceToman, c.Pricing.PackageIosPriceToman,
            c.Pricing.CloudWebPriceToman, c.Pricing.CloudAndroidPriceToman, c.Pricing.CloudIosPriceToman,
            c.Pricing.LocalDefaultPlatform, c.Pricing.CloudDefaultPlatform));

    private static CustomerDto ToCustomer(V1Customer c) => new(
        c.Id.ToString(), c.Email, c.FullName, c.Role, c.Company,
        c.Phone, c.Country, c.CreatedAt, null,
        c.OrderCount, c.TotalSpentToman, c.LicenseCount, c.AvatarUrl);

    private static DiscountCodeDto ToDiscount(V1Discount d) => new(
        d.Id.ToString(), d.Code, d.Description, d.PercentOff, d.MaxRedemptions,
        d.TimesRedeemed, d.ExpiresAt, d.IsActive, d.CreatedAt);

    private static string? SortKey(string? clientSort) => clientSort switch
    {
        "price-asc" => "price_asc",
        "price-desc" => "price_desc",
        "popular" => "popular",
        "newest" => "newest",
        "oldest" => "oldest",
        "name" => "name",
        "rating" => "popular",   // نسخهٔ ۱ مرتب‌سازی بر پایهٔ امتیاز ندارد
        _ => null,
    };

    private static ProductListItemDto ToListItem(V1ProductListItem p) => new(
        p.Id.ToString(), p.Slug, p.Name, p.Tagline, p.Type, p.Platform, p.Version,
        p.BasePriceToman, p.RatingAvg, p.RatingCount, p.Popularity, p.HeroImage, p.AccentColor,
        p.IsFeatured, p.IsActive, p.CreatedAt, p.CategoryName, p.CategorySlug, p.PlanCount,
        p.CategoryIcon,
        p.DiscountPercent, p.FinalPriceToman, p.CampaignTitle, p.CampaignEndsAt,
        p.Platforms, p.CloudBasePriceToman);

    private static ProductDetailDto ToDetail(V1ProductDetail d) => new(
        d.Id.ToString(), d.Slug, d.Name, d.Tagline, d.Description, d.Type, d.Audience, d.Platform, d.Version,
        d.BasePriceToman, d.RatingAvg, d.RatingCount, d.Popularity, d.AccentColor, d.HeroImage,
        d.IsActive, d.IsFeatured, d.TrialDays, d.CreatedAt,
        d.CategoryId.ToString(), d.CategoryName, d.CategorySlug,
        d.Features, d.SystemRequirements, d.Gallery, d.DemoVideoUrl,
        d.Plans.Select(ToPlan).ToList(),
        d.Versions.Select(v => new ProductVersionDto(
            v.Id.ToString(), v.Version, v.ReleasedAt, v.Notes, v.InstallerUrl, v.SizeMb, v.Platform)).ToList(),
        d.Reviews.Select(ToReview).ToList(),
        d.CategoryIcon,
        d.DiscountPercent, d.FinalPriceToman, d.CampaignTitle, d.CampaignEndsAt,
        d.IsBundle, d.BundleDiscountMode,
        d.CloudEnabled, d.CloudMonthlyPriceToman, d.CloudAnnualPriceToman,
        d.Platforms ?? Array.Empty<string>(), d.CloudBasePriceToman);

    private static PlanDto ToPlan(V1Plan p) => new(
        p.Id.ToString(), p.Name, p.Tier, p.BillingType, p.PriceToman, p.Seats,
        p.Description, p.IsPopular, p.LicenseMonths,
        p.FinalPriceToman, p.DiscountPercent);

    private static ReviewDto ToReview(V1Review r) => new(
        r.Id.ToString(), r.ProductId.ToString(), r.ProductName, r.AuthorName, r.AuthorCompany,
        r.Rating, r.Title, r.Body, r.Status, r.CreatedAt);

    private static ArticleDto ToArticle(V1Article a) => new(
        a.Id.ToString(), a.Slug, a.Title, a.Excerpt, a.Body, a.Category,
        a.IsPublished, a.PublishedAt, a.ReadMinutes);

    private static CartDto ToCart(V1Cart c) => new(
        c.Id.ToString(),
        c.Items.Select(i => new CartItemDto(
            i.Id.ToString(), i.PlanId.ToString(), i.Quantity, i.ProductId.ToString(),
            i.ProductName, i.ProductSlug, i.PlanName, i.Tier, i.BillingType,
            i.AccentColor, i.UnitPriceToman, i.LineTotalToman,
            i.Users, i.ExtraCompanies, i.IncludeAndroid, i.IncludeIos,
            i.ConfigurationSummary, i.CategoryIcon, i.CategorySlug, i.CategoryName,
            i.BaseUnitPriceToman, i.LineBaseTotalToman, i.DiscountPercent, i.LineDiscountToman,
            i.CampaignTitle, i.CampaignEndsAt, i.CloudMonths, i.CloudLabel,
            i.Platforms, i.BaseToman, i.UsersToman, i.CompaniesToman, i.AndroidToman, i.IosToman,
            i.IncludedUsers, i.PricingOrigin, i.RequiresReconfiguration)).ToList(),
        c.ItemCount, c.SubtotalToman, c.DiscountToman, c.TaxToman, c.TotalToman,
        c.DiscountCode, c.Currency, c.CampaignDiscountToman, c.CampaignTitle,
        c.InstallationFeeToman, c.CategoryCapacities?.Select(x => new CategoryCapacityChargeDto(
            x.CategoryId.ToString(), x.CategoryName, x.IncludedUsers, x.PreviousCapacity,
            x.ResultingCapacity, x.AdditionalUsers, x.PricePerUserToman, x.AmountToman, x.RequiresReview)).ToList(),
        c.CapacityUpgrades?.Select(x => new CartCategoryUpgradeDto(x.Id.ToString(), x.CategoryId.ToString(),
            x.CategoryName, x.RequestedUsers, x.RequiresReconfiguration)).ToList(),
        c.Packages?.Select(x => new PackageCartSelectionDto(x.Id.ToString(), x.CategoryId.ToString(), x.CategoryName,
            x.Platforms, x.Users, x.Companies, x.Products.Select(p => new PackageCartProductDto(p.Id.ToString(), p.Name)).ToList(),
            x.RequiresReconfiguration, x.HasCategoryConflict,
            x.Quote is null ? null : new PackageCartQuoteDto(x.Quote.OwnershipUnknown,
                x.Quote.Platforms.Select(p => new PackagePlatformPriceDto(p.Platform, p.AmountToman, p.AlreadyPurchased)).ToList(),
                x.Quote.Products.Select(p => new PackageProductPriceDto(p.ProductId.ToString(), p.Name, p.AmountToman, p.AlreadyPurchased)).ToList(),
                x.Quote.Addons.Select(a => new PackageAddonPriceDto(a.Key, a.Included, a.Previous, a.Requested, a.Resulting, a.Additional, a.RateToman, a.AmountToman)).ToList(),
                x.Quote.PlatformTotalToman, x.Quote.ProductTotalToman, x.Quote.AddonTotalToman, x.Quote.SubtotalToman), x.QuoteError, x.DeliveryType)).ToList());

    /// <summary>خطایِ آخرین عملیات (مثلاً رمزِ فعلیِ نادرست).</summary>
    public string? LastError { get; private set; }


    private static PagedMeta Meta(V1PageMeta m) =>
        new(m.Page, m.PageSize, m.TotalCount, m.TotalPages);

    private static UserDto ToUser(V1User u) => new(
        u.Id.ToString(), u.Email, u.FullName, u.Role,
        u.Company, u.Phone, u.Country, u.CreatedAt, u.LastLoginAt, u.AvatarUrl, u.PhoneVerified);

    private static LicenseDto ToLicense(V1License l) => new(
        l.Id.ToString(), l.LicenseKey, l.UserId.ToString(), l.UserName, l.UserEmail,
        l.ProductId.ToString(), l.ProductName, l.ProductSlug, l.PlanName,
        l.Seats, l.ActivationsUsed, l.Status, l.IssuedAt, l.ExpiresAt);

    private static InvoiceDto ToInvoice(V1Invoice i) => new(
        i.Id.ToString(), i.InvoiceNumber, i.OrderId.ToString(), i.Status,
        i.IssuedAt, i.DueAt, i.TotalToman, i.TaxToman,
        i.Order is null ? null : ToOrder(i.Order));

    private static DownloadDto ToDownload(V1Download d) => new(
        d.Id.ToString(), d.ProductId.ToString(), d.ProductName, d.ProductSlug,
        d.VersionId?.ToString(), d.Version, d.Kind, d.FileName, d.SizeMb,
        d.DownloadedAt, d.RequiresLicense);

    private static TicketDto ToTicket(V1Ticket t) => ToTicketSummary(t);

    private static TicketDto ToTicketSummary(V1TicketDetail t) => new(
        t.Id.ToString(), t.Reference, t.UserId.ToString(), t.UserName, t.ProductName,
        t.Subject, t.Category, t.Priority, t.Status, t.Environment,
        t.CreatedAt, t.UpdatedAt, t.Messages.Count);

    private static TicketDto ToTicketSummary(V1Ticket t) => new(
        t.Id.ToString(), t.Reference, t.UserId.ToString(), t.UserName, t.ProductName,
        t.Subject, t.Category, t.Priority, t.Status, t.Environment,
        t.CreatedAt, t.UpdatedAt, t.MessageCount);

    private static TicketDetailDto ToTicketDetail(V1TicketDetail t) => new(
        t.Id.ToString(), t.Reference, t.UserId.ToString(), t.UserName,
        t.ProductId?.ToString(), t.ProductName,
        t.Subject, t.Category, t.Priority, t.Status, t.Environment,
        t.CreatedAt, t.UpdatedAt,
        t.Messages.Select(m => new TicketMessageDto(
            m.Id.ToString(), m.TicketId.ToString(), m.AuthorName, m.IsStaff,
            m.Body, m.CreatedAt)).ToList());

    public async Task<OrderDto> CreateManualOrderAsync(ManualOrderDto input)
    {
        if (!Guid.TryParse(input.UserId, out var userId))
            throw new V1ApiException("انتخابِ مشتری لازم است.", "invalid_user", 400);

        var order = await _v1.SendAsync<V1Order>("POST", "api/v1/admin/orders", new
        {
            userId,
            requestId = input.RequestId,
            items = input.Items.Select(i => new
            {
                productId = Guid.TryParse(i.ProductId, out var pid) ? pid : Guid.Empty,
                planId = Guid.TryParse(i.PlanId, out var plid) ? plid : (Guid?)null,
                quantity = i.Quantity,
                users = i.Users,
                extraCompanies = i.ExtraCompanies,
                includeAndroid = i.IncludeAndroid,
                includeIos = i.IncludeIos,
                unitPriceToman = i.UnitPriceToman
            }),
            discountCode = input.DiscountCode,
            markPaid = input.MarkPaid,
            paymentMethod = input.PaymentMethod,
            transactionRef = input.TransactionRef,
            paidAt = input.PaidAt,
            notes = input.Notes,
            billingName = input.BillingName,
            billingCompany = input.BillingCompany,
            billingEmail = input.BillingEmail
        });

        return ToOrder(order);
    }

    internal static OrderDto ToOrder(V1Order o) => new(
        o.Id.ToString(), o.OrderNumber, o.UserId.ToString(), o.CustomerName, o.CustomerEmail,
        o.CustomerCompany, o.Status, o.SubtotalToman, o.DiscountToman, o.TaxToman, o.TotalToman,
        o.Currency, o.DiscountCode, o.PlacedAt, o.BillingName, o.BillingCompany, o.BillingEmail,
        o.BillingCountry, o.Notes,
        o.Items.Select(i => new OrderItemDto(
            i.Id.ToString(), i.ProductId.ToString(), i.PlanId.ToString(), i.ProductName,
            i.PlanName, i.BillingType, i.UnitPriceToman, i.Quantity, i.LineTotalToman,
            i.Users, i.ExtraCompanies, i.IncludeAndroid, i.IncludeIos, i.Configuration,
            i.UnitPriceBeforeDiscountToman, i.DiscountPercent, i.DiscountToman, i.CampaignTitle,
            i.CloudMonths)).ToList(),
        o.Payment is null ? null : new PaymentDto(
            o.Payment.Id.ToString(), o.Payment.OrderId.ToString(), o.Payment.Provider,
            o.Payment.Method, o.Payment.AmountToman, o.Payment.Status,
            o.Payment.TransactionRef, o.Payment.PaidAt),
        o.Invoice is null ? null : new InvoiceDto(
            o.Invoice.Id.ToString(), o.Invoice.InvoiceNumber, o.Invoice.OrderId.ToString(),
            o.Invoice.Status, o.Invoice.IssuedAt, o.Invoice.DueAt,
            o.Invoice.TotalToman, o.Invoice.TaxToman, null),
        o.CampaignDiscountToman, o.InstallationFeeToman,
        o.CategoryCapacities?.Select(x => new CategoryCapacityChargeDto(x.CategoryId.ToString(), x.CategoryName,
            x.IncludedUsers, x.PreviousCapacity, x.ResultingCapacity, x.AdditionalUsers,
            x.PricePerUserToman, x.AmountToman, x.RequiresReview)).ToList());

    /* --------------------------- کمپینِ تخفیف --------------------------- */

    public async Task<IReadOnlyList<CampaignDto>> GetCampaignsAsync()
    {
        var page = await _v1.GetAsync<V1Paged<V1Campaign>>("api/v1/admin/campaigns?pageSize=100");
        if (page is null)
        {
            MarkUnauthorized("فهرست کمپین‌ها");
            throw new V1ApiException(LastError ?? "دریافت فهرست کمپین‌ها ممکن نشد.", status: _v1.LastStatus);
        }
        return page.Items.Select(ToCampaign).ToList();
    }

    public async Task<CampaignDto?> SaveCampaignAsync(CampaignInputDto input, string? id = null)
    {
        var body = new
        {
            title = input.Title,
            occasion = input.Occasion,
            percentOff = input.PercentOff,
            maxDiscountPerUnitToman = input.MaxDiscountPerUnitToman,
            startsAt = input.StartsAt,
            endsAt = input.EndsAt,
            isActive = input.IsActive,
            includesBundles = input.IncludesBundles,
            stackWithCodes = input.StackWithCodes,
            note = input.Note,
            productIds = input.ProductIds,
            categoryIds = input.CategoryIds
        };

        var saved = string.IsNullOrWhiteSpace(id)
            ? await _v1.SendAsync<V1Campaign>("POST", "api/v1/admin/campaigns", body)
            : await _v1.SendAsync<V1Campaign>("PUT", $"api/v1/admin/campaigns/{RequireGuid(id, "کمپین")}", body);

        return saved is null ? null : ToCampaign(saved);
    }

    public Task DeleteCampaignAsync(string id)
        => _v1.SendAsync("DELETE", $"api/v1/admin/campaigns/{RequireGuid(id, "کمپین")}");

    public async Task<CampaignDto?> SetCampaignActiveAsync(string id, bool active)
    {
        var saved = await _v1.SendAsync<V1Campaign>("POST",
            $"api/v1/admin/campaigns/{RequireGuid(id, "کمپین")}/active?active={(active ? "true" : "false")}", new { });
        return saved is null ? null : ToCampaign(saved);
    }

    public async Task<IReadOnlyList<ActiveCampaignDto>> GetActiveCampaignsAsync()
    {
        var rows = await _v1.GetAsync<List<V1ActiveCampaign>>("api/v1/campaigns/active");
        return rows?.Select(ToActiveCampaign).ToList() ?? new List<ActiveCampaignDto>();
    }

    public async Task<CampaignReportDto?> GetCampaignReportAsync()
    {
        var report = await _v1.GetAsync<V1CampaignReport>("api/v1/admin/campaigns/report");
        if (report is null) return null;

        return new CampaignReportDto(
            report.Rows.Select(ToReportRow).ToList(),
            report.CampaignCount, report.OrderCount, report.UnitCount,
            report.GrossToman, report.DiscountToman, report.NetToman,
            report.FirstSaleAt, report.LastSaleAt, report.NonCampaignNetToman);
    }

    public async Task<BundleDto?> GetBundleAsync(string productId)
    {
        var b = await _v1.GetAsync<V1Bundle>($"api/v1/products/{RequireGuid(productId, "محصول")}/bundle");
        return b is null ? null : ToBundle(b);
    }

    public async Task<BundleDto?> SaveBundleAsync(string productId, string mode, IReadOnlyList<BundleModuleDto> items)
    {
        var b = await _v1.SendAsync<V1Bundle>("PUT",
            $"api/v1/products/{RequireGuid(productId, "محصول")}/bundle",
            new
            {
                mode,
                items = items.Select(i => new { productId = i.ProductId, quantity = i.Quantity })
            });

        return b is null ? null : ToBundle(b);
    }

    /* --------------------------- کمپینِ تخفیف --------------------------- */

    private static CampaignTargetDto ToCampaignTarget(V1CampaignTarget t) => new(
        t.ProductId?.ToString(), t.CategoryId?.ToString(), t.Name, t.Slug, t.IsBundle);

    private static CampaignDto ToCampaign(V1Campaign c) => new(
        c.Id.ToString(), c.Title, c.Occasion, c.PercentOff, c.MaxDiscountPerUnitToman,
        c.StartsAt, c.EndsAt, c.IsActive, c.IncludesBundles, c.StackWithCodes,
        c.Note, c.CreatedAt, c.Status,
        c.Targets.Select(ToCampaignTarget).ToList(), c.Conflicts);

    private static ActiveCampaignDto ToActiveCampaign(V1ActiveCampaign c) => new(
        c.Id.ToString(), c.Title, c.Occasion, c.PercentOff, c.StartsAt, c.EndsAt, c.IncludesBundles,
        c.ProductIds.Select(x => x.ToString()).ToList(),
        c.CategoryIds.Select(x => x.ToString()).ToList(),
        c.CategorySlugs ?? Array.Empty<string>(), c.TopProductSlug);

    private static CampaignReportRowDto ToReportRow(V1CampaignReportRow r) => new(
        r.CampaignId.ToString(), r.Title, r.Occasion, r.PercentOff, r.IsActive,
        r.StartsAt, r.EndsAt, r.SnapshotTitle, r.OrderCount, r.UnitCount,
        r.GrossToman, r.DiscountToman, r.NetToman, r.LastSaleAt, r.IsDeleted);

    private static BundleDto ToBundle(V1Bundle b) => new(
        b.ProductId.ToString(), b.Mode,
        b.Items.Select(i => new BundleModuleDto(
            i.ProductId.ToString(), i.Name, i.Slug, i.PriceToman, i.Quantity)).ToList());
}
