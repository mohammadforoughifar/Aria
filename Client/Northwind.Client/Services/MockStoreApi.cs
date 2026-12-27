// پیاده‌سازیِ درون‌حافظه‌ایِ IStoreApi.
// تمام محاسباتِ تجاری (سبد، تخفیف، مالیات، تسویه، صدور لایسنس) اینجا زنده‌اند
// تا قالب با رفتارِ واقعی آزمایش شود؛ بعداً تنها منبعِ داده عوض می‌شود.

using Northwind.Client.Models;

using Northwind.Client.Contracts;
using Northwind.Client.Services.V1;

namespace Northwind.Client.Services;

public sealed class MockStoreApi : IStoreApi
{
    public string? LastError => null;

    private readonly StoreState _s;

    public MockStoreApi(StoreState state) => _s = state;

    private UserDto Me => _s.CurrentUser ?? _s.Users.First(u => u.Role == Role.Customer);
    private bool IsAdmin => Me.Role == Role.Admin;

    /* ------------------------------ Settings ----------------------------- */
    public Task<SiteSettingsDto> GetSettingsAsync() => Task.FromResult(_s.Settings);

    public Task<SiteSettingsDto> UpdateSettingsAsync(SiteSettingsDto settings)
    {
        _s.Settings = settings;
        return Task.FromResult(settings);
    }

    /* ------------------------------ Catalog ------------------------------ */

    public Task<Paged<ProductListItemDto>> GetProductsAsync(ProductQuery q)
    {
        IEnumerable<ProductDetailDto> items = _s.Products;

        if (!q.IncludeInactive) items = items.Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(q.Category) && q.Category != "all")
            items = items.Where(p => p.CategorySlug == q.Category);
        if (!string.IsNullOrWhiteSpace(q.Type) && q.Type != "all")
            items = items.Where(p => p.Type.ToString() == q.Type);
        if (q.Featured == true) items = items.Where(p => p.IsFeatured);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim();
            items = items.Where(p =>
                p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Tagline.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var desc = q.SortDir != "asc";
        items = q.SortBy switch
        {
            "oldest"     => items.OrderBy(p => p.CreatedAt),
            "price-asc"  => items.OrderBy(p => p.BasePriceToman),
            "price-desc" => items.OrderByDescending(p => p.BasePriceToman),
            "popular"    => items.OrderByDescending(p => p.Popularity),
            "rating"     => items.OrderByDescending(p => p.RatingAvg).ThenByDescending(p => p.RatingCount),
            "name"       => desc ? items.OrderByDescending(p => p.Name) : items.OrderBy(p => p.Name),
            _            => desc ? items.OrderByDescending(p => p.CreatedAt) : items.OrderBy(p => p.CreatedAt),
        };

        var total = items.Count();
        var page = Math.Max(1, q.Page);
        var size = Math.Clamp(q.PageSize, 1, 100);

        var slice = items.Skip((page - 1) * size).Take(size)
            .Select(p => new ProductListItemDto(
                p.Id, p.Slug, p.Name, p.Tagline, p.Type, p.Platform, p.Version, p.BasePriceToman,
                p.RatingAvg, p.RatingCount, p.Popularity, p.HeroImage, p.AccentColor,
                p.IsFeatured, p.IsActive, p.CreatedAt, p.CategoryName, p.CategorySlug, p.Plans.Count,
                _s.Categories.FirstOrDefault(c => c.Id == p.CategoryId)?.Icon ?? p.CategoryIcon))
            .ToList();

        return Task.FromResult(new Paged<ProductListItemDto>(slice,
            new PagedMeta(page, size, total, Math.Max(1, (int)Math.Ceiling(total / (double)size)))));
    }

    public Task<ProductDetailDto?> GetProductBySlugAsync(string slug)
        => Task.FromResult(_s.Products.FirstOrDefault(p => p.Slug == slug) is { } p ? WithReviews(p) : null);

    public Task<ProductDetailDto?> GetProductByIdAsync(string id)
        => Task.FromResult(_s.Products.FirstOrDefault(p => p.Id == id) is { } p ? WithReviews(p) : null);

    public Task<IReadOnlyList<ProductDetailDto>> GetProductsByIdsAsync(IEnumerable<string> ids)
    {
        var set = ids.ToHashSet();
        return Task.FromResult<IReadOnlyList<ProductDetailDto>>(
            _s.Products.Where(p => set.Contains(p.Id)).Select(WithReviews).ToList());
    }

    private ProductDetailDto WithReviews(ProductDetailDto p) =>
        p with { Reviews = _s.Reviews.Where(r => r.ProductId == p.Id && r.Status == ReviewStatus.Approved)
                                     .OrderByDescending(r => r.CreatedAt).ToList() };

    public Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false)
        => Task.FromResult<IReadOnlyList<CategoryDto>>(_s.Categories.ToList());

    public Task<CategoryDto> UpsertCategoryAsync(CategoryDto category)
    {
        var existing = _s.Categories.FirstOrDefault(c => c.Id == category.Id);
        if (existing is not null) _s.Categories[_s.Categories.IndexOf(existing)] = category;
        else _s.Categories.Add(category);
        return Task.FromResult(category);
    }

    public Task DeleteCategoryAsync(string id)
    {
        var c = _s.Categories.FirstOrDefault(x => x.Id == id);
        if (c is not null) _s.Categories.Remove(c);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TestimonialDto>> GetTestimonialsAsync(string? productId = null)
        => Task.FromResult<IReadOnlyList<TestimonialDto>>(
            _s.Testimonials
                .Where(t => t.IsPublished)
                .Where(t => string.IsNullOrWhiteSpace(productId)
                    ? t.ProductId is null
                    : t.ProductId == productId)
                .OrderBy(t => t.SortOrder).ToList());

    public Task<IReadOnlyList<TestimonialDto>> GetAdminTestimonialsAsync()
        => Task.FromResult<IReadOnlyList<TestimonialDto>>(
            _s.Testimonials.OrderBy(t => t.SortOrder).ToList());

    public Task<TestimonialDto> UpsertTestimonialAsync(TestimonialInput input)
    {
        var existing = _s.Testimonials.FirstOrDefault(t => t.Id == input.Id);
        var saved = new TestimonialDto(
            existing?.Id ?? Guid.NewGuid().ToString("n"),
            input.AuthorName, input.AuthorRole, input.Company, input.Quote, input.Rating,
            input.Kind, input.MediaUrl, input.PosterUrl, input.DurationSeconds,
            input.SortOrder, input.IsPublished, TestimonialStatus.Approved);

        if (existing is not null) _s.Testimonials.Remove(existing);
        _s.Testimonials.Add(saved);

        return Task.FromResult(saved);
    }

    public Task DeleteTestimonialAsync(string id)
    {
        var existing = _s.Testimonials.FirstOrDefault(t => t.Id == id);
        if (existing is not null) _s.Testimonials.Remove(existing);
        return Task.CompletedTask;
    }

    public Task<TestimonialDto> SetTestimonialStatusAsync(string id, TestimonialStatus status)
    {
        var existing = _s.Testimonials.First(t => t.Id == id);
        var updated = existing with { Status = status, IsPublished = status == TestimonialStatus.Approved };
        _s.Testimonials[_s.Testimonials.IndexOf(existing)] = updated;
        return Task.FromResult(updated);
    }

    public Task<TestimonialDto> SetTestimonialPublishedAsync(string id, bool isPublished)
    {
        var existing = _s.Testimonials.First(t => t.Id == id);
        var updated = existing with
        {
            IsPublished = isPublished,
            Status = isPublished ? TestimonialStatus.Approved : existing.Status
        };
        _s.Testimonials[_s.Testimonials.IndexOf(existing)] = updated;
        return Task.FromResult(updated);
    }

    public Task<IReadOnlyList<TestimonialDto>> GetCustomerTestimonialsAsync(string customerId)
        => Task.FromResult<IReadOnlyList<TestimonialDto>>(
            _s.Testimonials.Where(t => t.UserId == customerId).ToList());

    public Task<IReadOnlyList<TestimonialDto>> GetMyTestimonialsAsync()
        => Task.FromResult<IReadOnlyList<TestimonialDto>>(_s.Testimonials.ToList());

    public Task<TestimonialDto> SubmitMyTestimonialAsync(CustomerTestimonialInput input)
    {
        var saved = new TestimonialDto(
            Guid.NewGuid().ToString("n"), "من", "", "", input.Quote, 5,
            input.Kind, input.MediaUrl, input.PosterUrl, input.DurationSeconds,
            100, false, TestimonialStatus.Pending,
            AuthorAvatarUrl: Me.AvatarUrl);

        _s.Testimonials.Add(saved);
        return Task.FromResult(saved);
    }

    public Task<TestimonialDto> UpdateMyTestimonialAsync(string id, CustomerTestimonialInput input)
    {
        var existing = _s.Testimonials.First(t => t.Id == id);
        var updated = existing with
        {
            Kind = input.Kind, Quote = input.Quote, MediaUrl = input.MediaUrl,
            PosterUrl = input.PosterUrl, DurationSeconds = input.DurationSeconds,
            Status = TestimonialStatus.Pending, IsPublished = false
        };
        _s.Testimonials[_s.Testimonials.IndexOf(existing)] = updated;
        return Task.FromResult(updated);
    }

    public Task DeleteMyTestimonialAsync(string id)
    {
        var existing = _s.Testimonials.FirstOrDefault(t => t.Id == id);
        if (existing is not null) _s.Testimonials.Remove(existing);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<FaqDto>> GetFaqsAsync()
        => Task.FromResult<IReadOnlyList<FaqDto>>(_s.Faqs.ToList());

    /* ------------------------------- Cart -------------------------------- */

    public Task<CartDto> GetCartAsync(string sessionKey, string? discountCode = null)
        => Task.FromResult(BuildCart(sessionKey, discountCode));

    private CartDto BuildCart(string sessionKey, string? discountCode)
    {
        var lines = _s.CartLines.Where(c => c.SessionKey == sessionKey).ToList();

        var items = new List<CartItemDto>();
        foreach (var line in lines)
        {
            var product = _s.ProductOfPlan(line.PlanId);
            var plan = _s.FindPlan(line.PlanId);
            if (product is null || plan is null) continue;

            var cat = _s.Categories.FirstOrDefault(c => c.Id == product.CategoryId);

            // قیمتِ ردیف: ابری = قیمتِ دوره؛ لوکال = قیمتِ طرح.
            var unit = line.CloudMonths switch
            {
                1 when product.CloudMonthlyPriceToman > 0 => product.CloudMonthlyPriceToman,
                12 when product.CloudAnnualPriceToman > 0 => product.CloudAnnualPriceToman,
                _ => plan.PriceToman
            };

            items.Add(new CartItemDto(
                line.Id, line.PlanId, line.Quantity, product.Id, product.Name, product.Slug,
                plan.Name, plan.Tier, plan.BillingType, product.AccentColor,
                unit, unit * line.Quantity,
                CategoryIcon: cat?.Icon ?? product.CategoryIcon,
                CategorySlug: cat?.Slug ?? product.CategorySlug,
                CategoryName: cat?.Name ?? product.CategoryName,
                Users: line.Users,
                ExtraCompanies: line.ExtraCompanies,
                IncludeAndroid: line.IncludeAndroid,
                IncludeIos: line.IncludeIos,
                ConfigurationSummary: line.CloudMonths != 0 ? null : MockSummary(line),
                CloudMonths: line.CloudMonths,
                CloudLabel: line.CloudMonths == 1 ? "اشتراکِ ابری — ماهانه"
                          : line.CloudMonths == 12 ? "اشتراکِ ابری — سالانه"
                          : null,
                // حالتِ نمایشی موتورِ قیمت ندارد؛ همان مبلغِ ردیف «پایه» می‌شود.
                BaseToman: line.CloudMonths != 0 ? 0 : unit));
        }

        // تخفیفِ کمپین (حالتِ نمایشی): بالاترین درصدِ فعال برایِ هر ردیف.
        var priced = new List<CartItemDto>(items.Count);
        string? campaignTitle = null;
        decimal campaignDiscount = 0m;

        foreach (var item in items)
        {
            var percent = MockCampaignPercent(item.ProductId, item.CategorySlug);
            if (percent <= 0)
            {
                priced.Add(item);
                continue;
            }

            var net = Math.Floor(item.UnitPriceToman * (1 - percent / 100m) / 1000m) * 1000m;
            var lineDiscount = (item.UnitPriceToman - net) * item.Quantity;

            campaignDiscount += lineDiscount;
            campaignTitle ??= _mockCampaigns.FirstOrDefault(c =>
                MockCampaignStatus(c) == "active" && c.PercentOff == percent)?.Title;

            priced.Add(item with
            {
                UnitPriceToman = net,
                LineTotalToman = net * item.Quantity,
                BaseUnitPriceToman = item.UnitPriceToman,
                LineBaseTotalToman = item.UnitPriceToman * item.Quantity,
                DiscountPercent = percent,
                LineDiscountToman = lineDiscount,
                CampaignTitle = campaignTitle
            });
        }

        items = priced;

        var subtotal = items.Sum(i => i.LineBaseTotalToman);
        var discount = 0;
        string? applied = null;

        if (!string.IsNullOrWhiteSpace(discountCode))
        {
            var code = _s.Discounts.FirstOrDefault(d =>
                d.Code.Equals(discountCode, StringComparison.OrdinalIgnoreCase) && d.IsActive &&
                (d.ExpiresAt is null || d.ExpiresAt > DateTime.UtcNow));
            if (code is not null)
            {
                // کد رویِ باقی‌ماندهٔ پس از کمپین می‌نشیند.
                discount = (int)((subtotal - campaignDiscount) * code.PercentOff / 100);
                applied = code.Code;
            }
        }

        /* هزینهٔ نصب (حالتِ نمایشی): یک‌بار، اگر روشن باشد و ردیفِ لوکال باشد. */
        var installationFee = _s.Settings.InstallationFeeEnabled && items.Any(i => i.CloudMonths == 0)
            ? Math.Max(0, _s.Settings.InstallationFeeToman)
            : 0m;

        var taxable = Math.Max(0, subtotal - campaignDiscount - discount) + installationFee;
        var tax = (int)Math.Round(taxable * _s.Settings.TaxRateBps / 10_000m);

        return new CartDto(sessionKey, items, items.Sum(i => i.Quantity),
            subtotal, discount, tax, taxable + tax, applied, "USD",
            campaignDiscount, campaignTitle, installationFee);
    }

    /// <summary>خلاصهٔ خوانایِ پیکربندی، هم‌شکلِ سرور (حالتِ نمایشی).</summary>
    private static string? MockSummary(CartLine line)
    {
        if (line.Users <= 1 && line.ExtraCompanies == 0 && !line.IncludeAndroid && !line.IncludeIos) return null;

        var parts = new List<string> { $"نسخهٔ دسکتاپ، {Helpers.Fa.Num(line.Users)} کاربر" };

        if (line.ExtraCompanies > 0)
            parts.Add($"{Helpers.Fa.Num(line.ExtraCompanies)} شرکتِ اضافه (هر شرکت {Helpers.Fa.Num(line.Users)} کاربر)");

        if (line.IncludeAndroid) parts.Add("نسخهٔ اندروید");
        if (line.IncludeIos) parts.Add("نسخهٔ iOS");

        return string.Join(" • ", parts);
    }

    /// <summary>بالاترین درصدِ کمپینِ فعال برایِ یک محصول در حالتِ نمایشی.</summary>
    private int MockCampaignPercent(string productId, string? categorySlug)
    {
        var now = DateTime.UtcNow;
        var best = 0;

        foreach (var c in _mockCampaigns)
        {
            if (!c.IsActive || c.StartsAt > now || c.EndsAt < now) continue;

            var hits = c.Targets.Any(t => t.ProductId == productId)
                    || (categorySlug is not null && c.Targets.Any(t => t.Slug == categorySlug))
                    || (c.IncludesBundles && categorySlug == "bundles");

            if (hits && c.PercentOff > best) best = c.PercentOff;
        }

        return best;
    }

    /// <summary>حالتِ نمایشیِ درون‌حافظه‌ای قیمت‌گذاریِ سروری ندارد.</summary>
    public Task<ModuleQuoteDto?> QuoteModulesAsync(IReadOnlyList<ModuleSelectionDto> items)
        => Task.FromResult<ModuleQuoteDto?>(new ModuleQuoteDto(
            Array.Empty<ModuleQuoteLineDto>(), 0, 0m, "IRT"));

    public Task<CartDto> AddConfiguredToCartAsync(string sessionKey, ModuleSelectionDto selection, int quantity = 1)
    {
        /* حالتِ نمایشی: انتخابِ ابری هم نگه داشته می‌شود تا برچسبِ «اشتراکِ ابری»
           در سبد دیده شود؛ مبلغ از قیمتِ ابریِ همان محصول (اگر تعریف شده) یا از
           طرحِ قیمت می‌آید.                                                  */
        var existing = _s.CartLines.FirstOrDefault(c =>
            c.SessionKey == sessionKey && c.PlanId == selection.ProductId
            && c.CloudMonths == selection.CloudMonths);

        if (existing is not null) existing.Quantity += quantity;
        else _s.CartLines.Add(new CartLine
        {
            SessionKey = sessionKey,
            PlanId = selection.ProductId,
            Quantity = quantity,
            CloudMonths = selection.CloudMonths
        });

        return Task.FromResult(BuildCart(sessionKey, null));
    }

    public Task<CartDto> AddToCartAsync(string sessionKey, string planId, int quantity = 1)
    {
        var existing = _s.CartLines.FirstOrDefault(c => c.SessionKey == sessionKey && c.PlanId == planId);
        if (existing is not null) existing.Quantity += quantity;
        else _s.CartLines.Add(new CartLine { SessionKey = sessionKey, PlanId = planId, Quantity = quantity });
        return Task.FromResult(BuildCart(sessionKey, null));
    }

    public Task<CartDto> UpdateCartItemConfigurationAsync(string sessionKey, string itemId,
        ModuleSelectionDto selection)
    {
        /* حالتِ نمایشی موتورِ قیمتِ سروری ندارد: پیکربندی ذخیره می‌شود تا در
           سبد دیده شود و خلاصه‌اش ساخته شود؛ مبلغ همان قیمتِ طرح می‌ماند. */
        var line = _s.CartLines.FirstOrDefault(c => c.SessionKey == sessionKey && c.Id == itemId);
        if (line is not null)
        {
            line.Users = Math.Clamp(selection.Users, 1, 1000);
            line.ExtraCompanies = Math.Clamp(selection.ExtraCompanies, 0, 100);
            line.IncludeAndroid = selection.IncludeAndroid;
            line.IncludeIos = selection.IncludeIos;
        }

        return Task.FromResult(BuildCart(sessionKey, null));
    }

    public Task<CartDto> UpdateCartItemAsync(string sessionKey, string itemId, int quantity)
    {
        var line = _s.CartLines.FirstOrDefault(c => c.SessionKey == sessionKey && c.Id == itemId);
        if (line is not null)
        {
            if (quantity <= 0) _s.CartLines.Remove(line);
            else line.Quantity = Math.Min(quantity, 99);
        }
        return Task.FromResult(BuildCart(sessionKey, null));
    }

    public Task<CartDto> RemoveCartItemAsync(string sessionKey, string itemId)
    {
        var line = _s.CartLines.FirstOrDefault(c => c.SessionKey == sessionKey && c.Id == itemId);
        if (line is not null) _s.CartLines.Remove(line);
        return Task.FromResult(BuildCart(sessionKey, null));
    }

    public Task<CartDto> ApplyDiscountAsync(string sessionKey, string code)
        => Task.FromResult(BuildCart(sessionKey, code));

    /* ------------------------------ Orders ------------------------------- */

    public Task<Paged<OrderDto>> GetAdminOrdersAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null)
        => GetOrdersAsync(page, pageSize, status, search);

    public Task<Paged<LicenseDto>> GetAdminLicensesAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null)
        => GetLicensesAsync(page, pageSize, status, search);

    public Task<Paged<TicketDto>> GetAdminTicketsAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null)
        => GetTicketsAsync(page, pageSize, status, search);

    public Task<TicketDetailDto> UpdateAdminTicketStatusAsync(string id, TicketStatus status, string? reply = null)
        => AddTicketMessageAsync(id, string.IsNullOrWhiteSpace(reply) ? "وضعیت به‌روزرسانی شد." : reply, status);

    public Task<Paged<ReviewDto>> GetAdminReviewsAsync(int page = 1, int pageSize = 10, ReviewStatus? status = null)
        => GetReviewsAsync(page, pageSize, null, status);

    public Task<Paged<OrderDto>> GetOrdersAsync(int page = 1, int pageSize = 10, string? status = null, string? search = null)
    {
        IEnumerable<OrderDto> items = IsAdmin
            ? _s.Orders
            : _s.Orders.Where(o => o.UserId == Me.Id);

        if (!string.IsNullOrWhiteSpace(status) && status != "all")
            items = items.Where(o => o.Status.ToString() == status);
        if (!string.IsNullOrWhiteSpace(search))
            items = items.Where(o =>
                o.OrderNumber.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (o.CustomerName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));

        items = items.OrderByDescending(o => o.PlacedAt);
        return Task.FromResult(Page(items.ToList(), page, pageSize));
    }

    public Task<OrderDto?> GetOrderAsync(string id)
    {
        var order = _s.Orders.FirstOrDefault(o => o.Id == id);
        if (order is null) return Task.FromResult<OrderDto?>(null);
        if (!IsAdmin && order.UserId != Me.Id) return Task.FromResult<OrderDto?>(null);
        return Task.FromResult<OrderDto?>(order);
    }

    public Task<OrderDto> CheckoutAsync(CheckoutInput input)
    {
        var cart = BuildCart(input.SessionKey, input.DiscountCode);
        if (cart.Items.Count == 0)
            throw new InvalidOperationException("سبد خرید خالی است.");

        var orderId = $"o-{_s.Orders.Count + 1}-{Guid.NewGuid().ToString("N")[..6]}";
        var order = new OrderDto(
            orderId, _s.NextOrderNumber(), Me.Id, input.BillingName, input.BillingEmail, input.BillingCompany,
            OrderStatus.Paid, cart.SubtotalToman, cart.DiscountToman, cart.TaxToman, cart.TotalToman,
            "USD", cart.DiscountCode, DateTime.UtcNow,
            input.BillingName, input.BillingCompany, input.BillingEmail, input.BillingCountry, input.Notes,
            cart.Items.Select(i => new OrderItemDto(
                $"oi-{Guid.NewGuid().ToString("N")[..8]}", i.ProductId, i.PlanId, i.ProductName, i.PlanName,
                i.BillingType, i.UnitPriceToman, i.Quantity, i.LineTotalToman)).ToList(),
            new PaymentDto($"pay-{Guid.NewGuid().ToString("N")[..8]}", orderId, "MockGateway",
                input.PaymentMethod, cart.TotalToman, PaymentStatus.Succeeded,
                $"txn_{Guid.NewGuid().ToString("N")[..12]}", DateTime.UtcNow),
            null);

        var invoice = new InvoiceDto(
            $"inv-{_s.Invoices.Count + 1}-{Guid.NewGuid().ToString("N")[..6]}", _s.NextInvoiceNumber(),
            orderId, InvoiceStatus.Paid, DateTime.UtcNow, DateTime.UtcNow.AddDays(14),
            cart.TotalToman, cart.TaxToman, null);

        order = order with { Invoice = invoice };
        _s.Invoices.Add(invoice);

        foreach (var item in cart.Items)
        {
            var plan = _s.FindPlan(item.PlanId);
            var product = _s.ProductOfPlan(item.PlanId);
            if (plan is null || product is null) continue;

            for (var i = 0; i < item.Quantity; i++)
            {
                _s.Licenses.Add(new LicenseDto(
                    $"lic-{Guid.NewGuid().ToString("N")[..10]}", LicenseKey(), Me.Id, Me.FullName, Me.Email,
                    product.Id, product.Name, product.Slug, plan.Name, plan.Seats, 0,
                    LicenseStatus.Active, DateTime.UtcNow,
                    plan.BillingType == BillingType.Annual ? DateTime.UtcNow.AddYears(1) : null));
            }
        }

        if (cart.DiscountCode is not null)
        {
            var code = _s.Discounts.FirstOrDefault(d => d.Code == cart.DiscountCode);
            if (code is not null) _s.Discounts[_s.Discounts.IndexOf(code)] = code with { TimesRedeemed = code.TimesRedeemed + 1 };
        }

        _s.Orders.Add(order);
        _s.CartLines.RemoveAll(c => c.SessionKey == input.SessionKey);
        return Task.FromResult(order);
    }

    public Task<OrderDto> UpdateOrderStatusAsync(string id, OrderStatus status)
    {
        var order = _s.Orders.First(o => o.Id == id);
        var updated = order with { Status = status };
        _s.Orders[_s.Orders.IndexOf(order)] = updated;
        return Task.FromResult(updated);
    }

    public Task<OrderDto> CreateManualOrderAsync(ManualOrderDto input)
    {
        var buyer = _s.Users.FirstOrDefault(u => u.Id == input.UserId)
                    ?? _s.Users.First();

        var lines = new List<OrderItemDto>();
        decimal subtotal = 0;

        foreach (var line in input.Items)
        {
            var product = _s.Products.FirstOrDefault(p => p.Id == line.ProductId) ?? _s.Products.First();
            var plan = product.Plans.FirstOrDefault(pl => pl.Id == line.PlanId)
                       ?? product.Plans.OrderBy(pl => pl.PriceToman).FirstOrDefault();
            var unit = line.UnitPriceToman ?? plan?.PriceToman ?? product.BasePriceToman;
            var qty = Math.Clamp(line.Quantity, 1, 99);
            subtotal += unit * qty;

            lines.Add(new OrderItemDto(
                Guid.NewGuid().ToString(), product.Id, Guid.NewGuid().ToString(),
                product.Name, plan?.Name ?? "طرحِ پایه", plan?.BillingType ?? BillingType.Annual,
                unit, qty, unit * qty));
        }

        var discount = input.DiscountCode is { Length: > 0 } ? Math.Round(subtotal * 0.1m) : 0m;
        var tax = Math.Round((subtotal - discount) * 0.09m);
        var total = subtotal - discount + tax;
        var now = DateTime.UtcNow;

        var order = new OrderDto(
            Guid.NewGuid().ToString(), $"NW-{Random.Shared.Next(1400, 9999)}",
            buyer.Id, buyer.FullName, buyer.Email, buyer.Company,
            input.MarkPaid ? OrderStatus.Paid : OrderStatus.Pending,
            subtotal, discount, tax, total, "IRT",
            input.DiscountCode, now,
            input.BillingName ?? buyer.FullName, input.BillingCompany ?? buyer.Company, input.BillingEmail ?? buyer.Email,
            "IR", input.Notes,
            lines,
            input.MarkPaid
                ? new PaymentDto(Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), "manual",
                    string.IsNullOrWhiteSpace(input.PaymentMethod) ? "manual" : input.PaymentMethod,
                    total, PaymentStatus.Succeeded,
                    string.IsNullOrWhiteSpace(input.TransactionRef) ? $"MANUAL-{now:yyyyMMddHHmmss}" : input.TransactionRef,
                    input.PaidAt ?? now)
                : null,
            input.MarkPaid
                ? new InvoiceDto(Guid.NewGuid().ToString(), $"INV-{Random.Shared.Next(1000, 9999)}",
                    Guid.NewGuid().ToString(), InvoiceStatus.Paid, now, null, total, tax, null)
                : null);

        _s.Orders.Insert(0, order);
        return Task.FromResult(order);
    }

    /* ----------------------------- Invoices ------------------------------ */

    public Task<Paged<InvoiceDto>> GetInvoicesAsync(int page = 1, int pageSize = 10)
    {
        var items = (IsAdmin ? _s.Invoices : _s.Invoices.Where(i => OrderOf(i.OrderId)?.UserId == Me.Id))
            .OrderByDescending(i => i.IssuedAt)
            .Select(i => i with { Order = OrderOf(i.OrderId) })
            .ToList();
        return Task.FromResult(Page(items, page, pageSize));
    }

    public Task<InvoiceDto?> GetInvoiceAsync(string id)
    {
        var inv = _s.Invoices.FirstOrDefault(i => i.Id == id) is { } i2 ? i2 with { Order = OrderOf(i2.OrderId) } : null;
        return Task.FromResult(inv);
    }

    private OrderDto? OrderOf(string orderId) => _s.Orders.FirstOrDefault(o => o.Id == orderId);

    /* ----------------------------- Licenses ------------------------------ */

    public Task<Paged<LicenseDto>> GetLicensesAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null)
    {
        IEnumerable<LicenseDto> items = IsAdmin ? _s.Licenses : _s.Licenses.Where(l => l.UserId == Me.Id);

        if (!string.IsNullOrWhiteSpace(status) && status != "all")
            items = items.Where(l => l.Status.ToString() == status);
        if (!string.IsNullOrWhiteSpace(search))
            items = items.Where(l => l.ProductName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                                     (l.LicenseKey.Contains(search, StringComparison.OrdinalIgnoreCase)));

        items = items.OrderByDescending(l => l.IssuedAt);
        return Task.FromResult(Page(items.ToList(), page, pageSize));
    }

    public Task<LicenseDto> LicenseActionAsync(string id, string action, int? days = null, string? machineName = null)
    {
        var lic = _s.Licenses.First(l => l.Id == id);
        var updated = action switch
        {
            "revoke"     => lic with { Status = LicenseStatus.Revoked },
            "reactivate" => lic with { Status = LicenseStatus.Active },
            "extend"     => lic with { Status = LicenseStatus.Active,
                                       ExpiresAt = (lic.ExpiresAt is { } e && e > DateTime.UtcNow ? e : DateTime.UtcNow).AddDays(days ?? 365) },
            "activate"   => lic with { ActivationsUsed = Math.Min(lic.Seats, lic.ActivationsUsed + 1), Status = LicenseStatus.Active },
            _            => lic,
        };
        _s.Licenses[_s.Licenses.IndexOf(lic)] = updated;
        return Task.FromResult(updated);
    }

    /* ------------------------ نصب و راه‌اندازی ------------------------
       دانلودِ مستقیم در این نسخه بسته است؛ در قالب هم همان چرخهٔ واقعی
       شبیه‌سازی می‌شود: مشتری درخواستِ نصب می‌دهد و پشتیبانی وضعیت را عوض
       می‌کند.                                                          */

    private readonly List<InstallationDto> _installations = new();

    public Task<IReadOnlyList<InstallableProductDto>> GetInstallableProductsAsync()
    {
        var owned = _s.Licenses.Where(l => l.UserId == Me.Id && l.Status == LicenseStatus.Active)
                               .Select(l => l.ProductId).ToHashSet();

        var list = _s.Products.Where(p => owned.Contains(p.Id)).Select(p =>
        {
            var last = _installations.Where(i => i.ProductId == p.Id).OrderByDescending(i => i.CreatedAt).FirstOrDefault();
            return new InstallableProductDto(p.Id, p.Name, p.Slug, p.HeroImage, p.AccentColor, p.Platform,
                last?.Status, last?.CreatedAt);
        }).ToList();

        return Task.FromResult<IReadOnlyList<InstallableProductDto>>(list);
    }

    public Task<Paged<CustomerDto>> SearchInstallationCustomersAsync(int page, string? search)
    {
        if (!IsAdmin) throw new V1ApiException("این کار فقط برای مدیر مجاز است.", "forbidden", 403);
        return GetCustomersAsync(page, 20, search, Role.Customer);
    }

    public Task<IReadOnlyList<InstallableProductDto>> GetCustomerInstallableProductsAsync(string customerId)
    {
        if (!IsAdmin) throw new V1ApiException("این کار فقط برای مدیر مجاز است.", "forbidden", 403);
        if (!_s.Users.Any(u => u.Id == customerId && u.Role == Role.Customer))
            throw new V1ApiException("مشتری پیدا نشد.", "not_found", 404);
        var ids = _s.Licenses.Where(l => l.UserId == customerId && l.Status == LicenseStatus.Active).Select(l => l.ProductId)
            .Concat(_s.Orders.Where(o => o.UserId == customerId && o.Payment?.Status == PaymentStatus.Succeeded)
                .SelectMany(o => o.Items.Select(i => i.ProductId))).ToHashSet();
        return Task.FromResult<IReadOnlyList<InstallableProductDto>>(_s.Products.Where(p => ids.Contains(p.Id))
            .Select(p => new InstallableProductDto(p.Id, p.Name, p.Slug, p.HeroImage, p.AccentColor, p.Platform, null, null)).ToList());
    }

    public async Task<InstallationDto> CreateCustomerInstallationAsync(string customerId, CreateInstallationDto input)
    {
        var eligible = await GetCustomerInstallableProductsAsync(customerId);
        if (!eligible.Any(p => p.ProductId == input.ProductId))
            throw new V1ApiException("برای این محصول خرید یا مجوز فعال ثبت نشده است.", "not_purchased", 422);
        var user = _s.Users.First(u => u.Id == customerId);
        if (_installations.Any(i => i.CustomerEmail == user.Email && i.ProductId == input.ProductId &&
            i.Status is InstallationStatus.Pending or InstallationStatus.Scheduled or InstallationStatus.InProgress))
            throw new V1ApiException("برای این محصول درخواست باز وجود دارد.", "installation_already_open", 422);
        if (input.Method == InstallationMethod.InPerson && (string.IsNullOrWhiteSpace(input.City) || string.IsNullOrWhiteSpace(input.Address)))
            throw new V1ApiException("برای نصب حضوری، نشانی و شهر لازم است.", "address_required", 400);
        var row = await CreateInstallationAsync(input);
        var updated = row with { CustomerName = user.FullName, CustomerEmail = user.Email };
        _installations[_installations.IndexOf(row)] = updated;
        return updated;
    }

    public Task<IReadOnlyList<InstallationDto>> GetMyInstallationsAsync()
        => Task.FromResult<IReadOnlyList<InstallationDto>>(
            _installations.OrderByDescending(i => i.CreatedAt).ToList());

    public Task<InstallationSummaryDto?> GetInstallationSummaryAsync()
        => Task.FromResult<InstallationSummaryDto?>(new InstallationSummaryDto(
            _installations.Count(i => i.Status == InstallationStatus.Pending),
            _installations.Count(i => i.Status == InstallationStatus.Scheduled),
            _installations.Count(i => i.Status == InstallationStatus.InProgress),
            _installations.Count(i => i.Status == InstallationStatus.Completed),
            _installations.Count(i => i.Status == InstallationStatus.Canceled)));

    public Task<InstallationDto> CreateInstallationAsync(CreateInstallationDto input)
    {
        var product = _s.Products.First(p => p.Id == input.ProductId);
        var cat = _s.Categories.FirstOrDefault(c => c.Id == product.CategoryId);
        var row = new InstallationDto(
            $"ins-{Guid.NewGuid().ToString("N")[..8]}", product.Id, product.Name, product.Slug, product.HeroImage,
            null, input.Method, InstallationStatus.Pending, input.PreferredAt, null,
            input.Address, input.City, input.Phone, input.Notes, null, null, null,
            DateTime.UtcNow, Me.FullName, Me.Email,
            "در انتظارِ هماهنگی", input.Method == InstallationMethod.InPerson ? "حضوری" : "آنلاین (راه‌دوری)",
            cat?.Icon ?? product.CategoryIcon, cat?.Slug ?? product.CategorySlug,
            Me.AvatarUrl);

        _installations.Insert(0, row);
        return Task.FromResult(row);
    }

    public Task<InstallationDto> CancelInstallationAsync(string id)
    {
        var idx = _installations.FindIndex(i => i.Id == id);
        if (idx < 0) throw new V1ApiException("درخواست پیدا نشد.", "not_found", 404);

        var row = _installations[idx] with { Status = InstallationStatus.Canceled, StatusText = "لغو شده", CompletedAt = DateTime.UtcNow };
        _installations[idx] = row;
        return Task.FromResult(row);
    }

    public Task<Paged<InstallationDto>> GetInstallationsAsync(
        int page = 1, int pageSize = 20, InstallationStatus? status = null, InstallationMethod? method = null)
    {
        IEnumerable<InstallationDto> items = _installations;
        if (status is not null) items = items.Where(i => i.Status == status);
        if (method is not null) items = items.Where(i => i.Method == method);

        // تصویرِ مشتری از رویِ ایمیل؛ ردیف‌هایِ بدونِ کاربر تصویرِ پیش‌فرض می‌گیرند.
        var rows = items.OrderByDescending(i => i.CreatedAt)
            .Select(i => i.CustomerAvatarUrl is null && i.CustomerEmail is not null
                ? i with { CustomerAvatarUrl = _s.Users.FirstOrDefault(u => u.Email == i.CustomerEmail)?.AvatarUrl }
                : i)
            .ToList();

        return Task.FromResult(Page(rows, page, pageSize));
    }

    public Task<InstallationDto> UpdateInstallationAsync(string id, UpdateInstallationDto input)
    {
        var idx = _installations.FindIndex(i => i.Id == id);
        if (idx < 0) throw new V1ApiException("درخواست پیدا نشد.", "not_found", 404);

        var status = input.Cancel ? InstallationStatus.Canceled : input.Status;
        var row = _installations[idx] with
        {
            Status = status,
            ScheduledAt = input.Cancel ? null : input.ScheduledAt,
            TechnicianName = input.TechnicianName,
            SupportNote = input.SupportNote,
            StatusText = status switch
            {
                InstallationStatus.Pending => "در انتظارِ هماهنگی",
                InstallationStatus.Scheduled => "زمان‌بندی‌شده",
                InstallationStatus.InProgress => "در حالِ نصب",
                InstallationStatus.Completed => "نصب شد",
                _ => "لغو شده"
            },
            CompletedAt = status is InstallationStatus.Completed or InstallationStatus.Canceled ? DateTime.UtcNow : null
        };

        _installations[idx] = row;
        return Task.FromResult(row);
    }

    /* ------------------------ درخواستِ آموزش (دورِ ۶۴) ------------------------
       در حالتِ نمایشی همه در حافظه می‌مانَد؛ «دمویِ» درخواست‌هایِ نمایشی هم
       نشان داده می‌شود تا پنلِ مدیر از روزِ اول خالی نباشد.               */

    private readonly List<TrainingRequestDto> _training = new()
    {
        new("trn-demo-1", "TR-2026-0001", null, "رضا محمدی", "09121111111",
            "customer@northwindsoft.example", "بازرگانیِ نمونه", "تهران", "مدیریتِ انبار و گزارش‌هایِ تحلیلی",
            null, null, null, TrainingMode.Online, TrainingLevel.Intermediate, 4,
            DateTime.UtcNow.AddDays(4), TrainingTimeSlot.Morning,
            "دو نفر از انبار و دو نفر از حسابداری.", TrainingStatus.New, null, null, null,
            null, null, false, DateTime.UtcNow.AddDays(-1), "در انتظارِ تماس"),
        new("trn-demo-2", "TR-2026-0002", null, "شرکتِ پخشِ آریا", "09122222222",
            null, "پخشِ آریا", "اصفهان", "آموزشِ ویزیتورهایِ موبایل",
            null, null, null, TrainingMode.InPerson, TrainingLevel.Beginner, 12,
            DateTime.UtcNow.AddDays(2), TrainingTimeSlot.Afternoon,
            null, TrainingStatus.Scheduled, DateTime.UtcNow.AddDays(6), "سمیرا کاظمی",
            "سالنِ آموزشِ محلِ مشتری رزرو شد.", null, null, false,
            DateTime.UtcNow.AddDays(-3), "زمان‌بندی‌شده")
    };

    public Task<TrainingRequestDto> CreateTrainingRequestAsync(CreateTrainingRequestDto input)
    {
        var product = string.IsNullOrWhiteSpace(input.ProductId)
            ? null
            : _s.Products.FirstOrDefault(p => p.Id == input.ProductId);

        var row = new TrainingRequestDto(
            $"trn-{Guid.NewGuid().ToString("N")[..8]}",
            $"TR-{DateTime.UtcNow.Year}-{(_training.Count + 1):D4}",
            Me.Id, input.FullName, input.Phone, input.Email, input.Company, input.City,
            input.Topic, product?.Id, product?.Name, product?.Slug,
            input.Mode, input.Level, input.Participants, input.PreferredAt, input.TimeSlot, input.Notes,
            TrainingStatus.New, null, null, null, null, null, false,
            DateTime.UtcNow, "در انتظارِ تماس");

        _training.Insert(0, row);
        return Task.FromResult(row);
    }

    public Task<IReadOnlyList<TrainingRequestDto>> GetMyTrainingRequestsAsync()
        => Task.FromResult<IReadOnlyList<TrainingRequestDto>>(
            _training.Where(t => t.UserId == Me.Id).OrderByDescending(t => t.CreatedAt).ToList());

    public Task<TrainingSummaryDto?> GetTrainingSummaryAsync()
        => Task.FromResult<TrainingSummaryDto?>(new TrainingSummaryDto(
            _training.Count(t => t.Status == TrainingStatus.New),
            _training.Count(t => t.Status == TrainingStatus.Contacted),
            _training.Count(t => t.Status == TrainingStatus.Scheduled),
            _training.Count(t => t.Status == TrainingStatus.Completed),
            _training.Count(t => t.Status == TrainingStatus.Canceled),
            _training.Count(t => t.Status is TrainingStatus.New or TrainingStatus.Contacted or TrainingStatus.Scheduled),
            _training.Count(t => t.UserId == Me.Id)));

    public Task<TrainingRequestDto> CancelTrainingRequestAsync(string id)
    {
        var idx = _training.FindIndex(t => t.Id == id);
        if (idx < 0) throw new V1ApiException("درخواست پیدا نشد.", "not_found", 404);
        if (!_training[idx].CanCancel)
            throw new V1ApiException("این دوره زمان‌بندی شده است؛ برایِ لغو با آکادمی تماس بگیرید.",
                "training_scheduled_locked", 409);

        _training[idx] = _training[idx] with
        {
            Status = TrainingStatus.Canceled,
            StatusLabel = "لغوشده",
            CanceledByCustomer = true
        };

        return Task.FromResult(_training[idx]);
    }

    public Task<Paged<TrainingRequestDto>> GetTrainingRequestsAsync(
        int page = 1, int pageSize = 20, TrainingStatus? status = null, TrainingMode? mode = null, string? search = null)
    {
        IEnumerable<TrainingRequestDto> items = _training;
        if (status is not null) items = items.Where(t => t.Status == status);
        if (mode is not null) items = items.Where(t => t.Mode == mode);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            items = items.Where(t => t.RequestNumber.Contains(term, StringComparison.OrdinalIgnoreCase)
                                  || t.FullName.Contains(term)
                                  || t.Phone.Contains(term)
                                  || t.Topic.Contains(term));
        }

        return Task.FromResult(Page(items.OrderByDescending(t => t.CreatedAt).ToList(), page, pageSize));
    }

    public Task<TrainingRequestDto> UpdateTrainingRequestAsync(string id, UpdateTrainingRequestDto input)
    {
        var idx = _training.FindIndex(t => t.Id == id);
        if (idx < 0) throw new V1ApiException("درخواست پیدا نشد.", "not_found", 404);

        if (!input.Cancel && input.Status == TrainingStatus.Scheduled && input.ScheduledAt is null)
            throw new V1ApiException("برایِ وضعیتِ «زمان‌بندی‌شده» تاریخ و ساعتِ برگزاری لازم است.",
                "training_schedule_required", 400);

        var status = input.Cancel ? TrainingStatus.Canceled : input.Status;

        _training[idx] = _training[idx] with
        {
            Status = status,
            ScheduledAt = input.ScheduledAt,
            TrainerName = input.TrainerName,
            AdminNote = input.AdminNote,
            ContactedAt = status is TrainingStatus.Contacted or TrainingStatus.Scheduled or TrainingStatus.Completed
                ? (_training[idx].ContactedAt ?? DateTime.UtcNow) : _training[idx].ContactedAt,
            CompletedAt = status == TrainingStatus.Completed ? DateTime.UtcNow : _training[idx].CompletedAt,
            StatusLabel = status switch
            {
                TrainingStatus.New => "در انتظارِ تماس",
                TrainingStatus.Contacted => "تماس گرفته شد",
                TrainingStatus.Scheduled => "زمان‌بندی‌شده",
                TrainingStatus.Completed => "برگزار شد",
                _ => "لغوشده"
            }
        };

        return Task.FromResult(_training[idx]);
    }

    /* ------------------------------ Reviews ------------------------------ */

    public Task<Paged<ReviewDto>> GetReviewsAsync(int page = 1, int pageSize = 10, string? productId = null, ReviewStatus? status = null)
    {
        IEnumerable<ReviewDto> items = _s.Reviews;
        if (!string.IsNullOrWhiteSpace(productId)) items = items.Where(r => r.ProductId == productId);
        if (status is not null) items = items.Where(r => r.Status == status);
        items = items.OrderByDescending(r => r.CreatedAt);
        return Task.FromResult(Page(items.ToList(), page, pageSize));
    }

    public Task<ReviewDto> CreateReviewAsync(NewReviewInput input)
    {
        var product = _s.Products.First(p => p.Id == input.ProductId);
        var review = new ReviewDto($"r-{Guid.NewGuid().ToString("N")[..8]}", product.Id, product.Name,
            Me.FullName, Me.Company, input.Rating, input.Title, input.Body,
            ReviewStatus.Pending, DateTime.UtcNow);
        _s.Reviews.Insert(0, review);
        return Task.FromResult(review);
    }

    public Task<ReviewDto> ModerateReviewAsync(string id, ReviewStatus status)
    {
        var review = _s.Reviews.First(r => r.Id == id);
        var updated = review with { Status = status };
        _s.Reviews[_s.Reviews.IndexOf(review)] = updated;
        return Task.FromResult(updated);
    }

    public Task DeleteReviewAsync(string id)
    {
        var review = _s.Reviews.FirstOrDefault(r => r.Id == id);
        if (review is not null) _s.Reviews.Remove(review);
        return Task.CompletedTask;
    }

    /* ------------------------------ Tickets ------------------------------ */

    public Task<Paged<TicketDto>> GetTicketsAsync(int page = 1, int pageSize = 10, string? status = null, string? search = null)
    {
        IEnumerable<TicketDetailDto> items = IsAdmin ? _s.Tickets : _s.Tickets.Where(t => t.UserId == Me.Id);
        if (!string.IsNullOrWhiteSpace(status) && status != "all")
            items = items.Where(t => t.Status.ToString() == status);
        if (!string.IsNullOrWhiteSpace(search))
            items = items.Where(t => t.Subject.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                                     t.Reference.Contains(search, StringComparison.OrdinalIgnoreCase));

        var list = items.OrderByDescending(t => t.UpdatedAt)
            .Select(t => new TicketDto(t.Id, t.Reference, t.UserId, t.UserName, t.ProductName, t.Subject,
                t.Category, t.Priority, t.Status, t.Environment, t.CreatedAt, t.UpdatedAt, t.Messages.Count))
            .ToList();
        return Task.FromResult(Page(list, page, pageSize));
    }

    public Task<TicketDetailDto?> GetTicketAsync(string id)
    {
        var t = _s.Tickets.FirstOrDefault(x => x.Id == id);
        if (t is null) return Task.FromResult<TicketDetailDto?>(null);
        if (!IsAdmin && t.UserId != Me.Id) return Task.FromResult<TicketDetailDto?>(null);
        return Task.FromResult<TicketDetailDto?>(t);
    }

    public Task<TicketDto> CreateTicketAsync(NewTicketInput input)
    {
        var product = input.ProductId is null ? null : _s.Products.FirstOrDefault(p => p.Id == input.ProductId);
        var id = $"tk-{_s.Tickets.Count + 1}-{Guid.NewGuid().ToString("N")[..6]}";
        var detail = new TicketDetailDto(id, $"TK-{1050 + _s.Tickets.Count}", Me.Id, Me.FullName,
            product?.Id, product?.Name, input.Subject, input.Category, input.Priority,
            TicketStatus.Open, input.Environment, DateTime.UtcNow, DateTime.UtcNow,
            new[] { new TicketMessageDto($"m-{Guid.NewGuid().ToString("N")[..8]}", id, Me.FullName, false, input.Message, DateTime.UtcNow) });

        _s.Tickets.Insert(0, detail);
        return Task.FromResult(ToDto(detail));
    }

    public Task<TicketDetailDto> AddTicketMessageAsync(string id, string body, TicketStatus? status = null)
    {
        var t = _s.Tickets.First(x => x.Id == id);
        var messages = t.Messages.Append(new TicketMessageDto(
            $"m-{Guid.NewGuid().ToString("N")[..8]}", id, Me.FullName, IsAdmin, body, DateTime.UtcNow)).ToList();

        var updated = t with
        {
            Messages = messages,
            UpdatedAt = DateTime.UtcNow,
            Status = status ?? (IsAdmin ? TicketStatus.WaitingCustomer : TicketStatus.InProgress),
        };
        _s.Tickets[_s.Tickets.IndexOf(t)] = updated;
        return Task.FromResult(updated);
    }

    public Task<TicketDetailDto> CloseTicketAsync(string id)
    {
        var t = _s.Tickets.First(x => x.Id == id);
        var messages = t.Messages.Append(new TicketMessageDto(
            $"m-{Guid.NewGuid().ToString("N")[..8]}", id,
            IsAdmin ? Me.FullName : Me.FullName,
            IsAdmin,
            IsAdmin ? "تیکت توسطِ پشتیبانی بسته شد." : "تیکت توسطِ مشتری بسته شد.",
            DateTime.UtcNow)).ToList();

        var updated = t with { Messages = messages, UpdatedAt = DateTime.UtcNow, Status = TicketStatus.Closed };
        _s.Tickets[_s.Tickets.IndexOf(t)] = updated;
        return Task.FromResult(updated);
    }

    private static TicketDto ToDto(TicketDetailDto t) => new(t.Id, t.Reference, t.UserId, t.UserName, t.ProductName,
        t.Subject, t.Category, t.Priority, t.Status, t.Environment, t.CreatedAt, t.UpdatedAt, t.Messages.Count);

    /* ------------------------------- Auth -------------------------------- */

    public Task<UserDto?> LoginAsync(string identifier, string password)
    {
        var raw = (identifier ?? "").Trim();
        var mobile = Models.AuthInputNormalizer.NormalizeIranMobile(raw);

        var user = _s.Users.FirstOrDefault(u => u.Email.Equals(raw, StringComparison.OrdinalIgnoreCase))
            ?? (string.IsNullOrWhiteSpace(mobile)
                ? null
                : _s.Users.FirstOrDefault(u => !string.IsNullOrWhiteSpace(u.Phone)
                    && Models.AuthInputNormalizer.NormalizeIranMobile(u.Phone) == mobile));

        if (user is null || !_s.Passwords.TryGetValue(user.Email, out var pw) || pw != password)
            return Task.FromResult<UserDto?>(null);

        _s.CurrentUserId = user.Id;
        return Task.FromResult<UserDto?>(user);
    }

    public Task<UserDto?> RegisterAsync(string fullName, string email, string password, string? company, string? country)
    {
        if (_s.Users.Any(u => u.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
            return Task.FromResult<UserDto?>(null);

        var user = new UserDto($"u-{Guid.NewGuid().ToString("N")[..8]}", email, fullName, Role.Customer,
            company, null, country, DateTime.UtcNow, DateTime.UtcNow);

        _s.Users.Add(user);
        _s.Passwords[email] = password;
        _s.CurrentUserId = user.Id;
        return Task.FromResult<UserDto?>(user);
    }

    public Task<UserDto> UpdateProfileAsync(string fullName, string? company, string? phone, string? country, string? email = null)
    {
        var user = Me with { FullName = fullName, Company = company, Phone = phone, Country = country, Email = email ?? Me.Email };
        var idx = _s.Users.FindIndex(u => u.Id == user.Id);
        _s.Users[idx] = user;
        return Task.FromResult(user);
    }

    public Task<UserDto> UpdateAvatarAsync(Stream content, string fileName, string contentType)
    {
        var user = _s.Users.First(u => u.Id == _s.CurrentUserId);

        // بدونِ سرور فایلی ذخیره نمی‌شود؛ یک نشانیِ نمایشی می‌گذاریم تا
        // جریانِ «تصویر گذاشته شد» قابلِ آزمایش باشد.
        var ext = Path.GetExtension(fileName ?? "");
        var updated = user with { AvatarUrl = $"/files/{Guid.NewGuid():n}{ext}" };
        _s.Users[_s.Users.IndexOf(user)] = updated;

        return Task.FromResult(updated);
    }

    public Task<UserDto> RemoveAvatarAsync()
    {
        var user = _s.Users.First(u => u.Id == _s.CurrentUserId);
        var updated = user with { AvatarUrl = null };
        _s.Users[_s.Users.IndexOf(user)] = updated;

        return Task.FromResult(updated);
    }

    public Task<bool> ChangePasswordAsync(string current, string next)
    {
        if (!_s.Passwords.TryGetValue(Me.Email, out var pw) || pw != current) return Task.FromResult(false);
        _s.Passwords[Me.Email] = next;
        return Task.FromResult(true);
    }

    /* ----------------------------- Dashboard ----------------------------- */

    /// <summary>حالتِ نمایشیِ درون‌حافظه‌ای پایگاه‌داده ندارد.</summary>
    public Task<DatabaseStatusDto?> GetDatabaseStatusAsync() => Task.FromResult<DatabaseStatusDto?>(null);

    public Task<AdminOverviewDto> GetAdminOverviewAsync()
    {
        var now = DateTime.UtcNow;
        var thisMonth = _s.Orders.Where(o => o.PlacedAt.Month == now.Month && o.PlacedAt.Year == now.Year && o.Status != OrderStatus.Refunded);
        var lastMonth = _s.Orders.Where(o => o.PlacedAt.Month == now.AddMonths(-1).Month && o.PlacedAt.Year == now.AddMonths(-1).Year && o.Status != OrderStatus.Refunded);

        var series = Enumerable.Range(0, 12).Select(i =>
        {
            var m = now.AddMonths(i - 11);
            var label = m.ToString("MMM", System.Globalization.CultureInfo.InvariantCulture);
            var total = _s.Orders.Where(o => o.PlacedAt.Month == m.Month && o.PlacedAt.Year == m.Year && o.Status != OrderStatus.Refunded)
                                 .Sum(o => o.TotalToman);
            // برچسبِ ماه را به فارسی برمی‌گردانیم
            var fa = PersianMonthName(m.Month);
            return new RevenuePointDto(fa, total > 0 ? total : RandomRevenueFor(m));
        }).ToList();

        var top = _s.Orders.Where(o => o.Status != OrderStatus.Refunded)
            .SelectMany(o => o.Items)
            .GroupBy(i => i.ProductId)
            .Select(g =>
            {
                var p = _s.Products.FirstOrDefault(x => x.Id == g.Key);
                return new TopProductDto(g.Key, p?.Name ?? g.Key, p?.Slug ?? "", g.Sum(i => i.Quantity),
                    g.Sum(i => i.LineTotalToman), p?.AccentColor ?? "#4f46e5");
            })
            .OrderByDescending(x => x.RevenueToman)
            .Take(5).ToList();

        return Task.FromResult(new AdminOverviewDto(
            _s.Products.Count,
            _s.Users.Count(u => u.Role == Role.Customer),
            _s.Tickets.Count(t => t.Status is TicketStatus.Open or TicketStatus.InProgress),
            _s.Reviews.Count(r => r.Status == ReviewStatus.Pending),
            _s.Licenses.Count(l => l.Status == LicenseStatus.Active),
            _s.Licenses.Count(l => l.Status == LicenseStatus.Active && l.ExpiresAt is not null &&
                                   l.ExpiresAt < now.AddDays(45)),
            thisMonth.Sum(o => o.TotalToman),
            lastMonth.Sum(o => o.TotalToman),
            series, top,
            _s.Orders.OrderByDescending(o => o.PlacedAt).Take(6).ToList(),
            _s.Tickets.OrderByDescending(t => t.UpdatedAt).Take(5).Select(ToDto).ToList()));
    }

    public Task<CustomerOverviewDto> GetCustomerOverviewAsync()
    {
        var mine = _s.Orders.Where(o => o.UserId == Me.Id).ToList();
        var myLicenses = _s.Licenses.Where(l => l.UserId == Me.Id).ToList();
        var now = DateTime.UtcNow;

        var series = Enumerable.Range(0, 6).Select(i =>
        {
            var m = now.AddMonths(i - 5);
            return new RevenuePointDto(PersianMonthName(m.Month),
                mine.Where(o => o.PlacedAt.Month == m.Month && o.PlacedAt.Year == m.Year && o.Status != OrderStatus.Refunded)
                    .Sum(o => o.TotalToman));
        }).ToList();

        return Task.FromResult(new CustomerOverviewDto(
            mine.Count,
            myLicenses.Count(l => l.Status == LicenseStatus.Active),
            myLicenses.Count(l => l.Status == LicenseStatus.Active && l.ExpiresAt is not null && l.ExpiresAt < now.AddDays(45)),
            _s.Tickets.Count(t => t.UserId == Me.Id && t.Status is TicketStatus.Open or TicketStatus.InProgress),
            mine.Where(o => o.Status != OrderStatus.Refunded).Sum(o => o.TotalToman),
            _s.Products.Count,
            mine.Where(o => o.Status == OrderStatus.Pending).Sum(o => o.TotalToman),
            mine.OrderByDescending(o => o.PlacedAt).Take(5).ToList(),
            myLicenses.Where(l => l.ExpiresAt is not null).OrderBy(l => l.ExpiresAt).Take(4).ToList(),
            series));
    }

    /* -------------------------- Admin: customers ------------------------- */

    public Task<Paged<CustomerDto>> SearchStoryCustomersAsync(int page, string? search)
        => GetCustomersAsync(page, 20, search);

    public Task<Paged<ProductListItemDto>> SearchStoryProductsAsync(int page, string? search)
        => GetProductsAsync(new ProductQuery { Page = page, PageSize = 20, Search = search, SortBy = "name", SortDir = "asc" });

    public Task<Paged<CustomerDto>> GetCustomersAsync(
        int page = 1, int pageSize = 10, string? search = null, Role? role = null)
    {
        IEnumerable<UserDto> users = _s.Users;
        if (role is not null) users = users.Where(u => u.Role == role);
        if (!string.IsNullOrWhiteSpace(search))
            users = users.Where(u => u.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                                     u.Email.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                                     (u.Company?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));

        var list = users.Select(u =>
        {
            var orders = _s.Orders.Where(o => o.UserId == u.Id && o.Status != OrderStatus.Refunded).ToList();
            return new CustomerDto(u.Id, u.Email, u.FullName, u.Role, u.Company, u.Phone, u.Country,
                u.CreatedAt, u.LastLoginAt, orders.Count, orders.Sum(o => o.TotalToman),
                _s.Licenses.Count(l => l.UserId == u.Id), u.AvatarUrl);
        }).OrderByDescending(c => c.TotalSpentToman).ToList();

        return Task.FromResult(Page(list, page, pageSize));
    }

    public Task<CustomerDto> SetCustomerAvatarAsync(string id, string? avatarUrl, string? previousUrl = null)
    {
        var user = _s.Users.First(u => u.Id == id);
        var updated = user with { AvatarUrl = avatarUrl };
        _s.Users[_s.Users.IndexOf(user)] = updated;

        var orders = _s.Orders.Where(o => o.UserId == updated.Id && o.Status != OrderStatus.Refunded).ToList();
        return Task.FromResult(new CustomerDto(updated.Id, updated.Email, updated.FullName, updated.Role,
            updated.Company, updated.Phone, updated.Country, updated.CreatedAt, updated.LastLoginAt,
            orders.Count, orders.Sum(o => o.TotalToman),
            _s.Licenses.Count(l => l.UserId == updated.Id), updated.AvatarUrl));
    }

    public Task<CustomerDto> CreateCustomerAsync(NewCustomerInput input)
    {
        var created = new CustomerDto(
            Guid.NewGuid().ToString("n"), input.Email, input.FullName, Role.Customer,
            input.Company, input.Phone, null, DateTime.UtcNow, null, 0, 0, 0);

        return Task.FromResult(created);
    }

    public Task<CustomerDto> UpdateCustomerAsync(string id, string fullName, string? company, Role role, bool locked, string? phone = null)
    {
        var user = _s.Users.First(u => u.Id == id);
        var normalizedPhone = phone is null ? user.Phone : string.IsNullOrWhiteSpace(phone) ? null
            : Northwind.Shared.IranPhone.Normalize(phone) ?? throw new ArgumentException("شمارهٔ تماس معتبر نیست.");
        if (phone is not null && user.PhoneVerified && normalizedPhone != user.Phone)
            throw new ArgumentException("تغییر شمارهٔ تأییدشده نیاز به تأیید پیامکی دارد.");
        var updated = user with { FullName = fullName, Company = company, Role = role, Phone = normalizedPhone };
        _s.Users[_s.Users.IndexOf(user)] = updated;
        return Task.FromResult(new CustomerDto(updated.Id, updated.Email, updated.FullName, updated.Role,
            updated.Company, updated.Phone, updated.Country, updated.CreatedAt, updated.LastLoginAt, 0, 0, 0));
    }

    /* --------------------- حالتِ کمپین‌ها و پک‌ها --------------------- */

    /// <summary>کمپین‌هایِ تعریف‌شده در حالتِ نمایشی (درون‌حافظه‌ای).</summary>
    private readonly List<CampaignDto> _mockCampaigns = new();

    /// <summary>ترکیبِ پک‌هایِ سازمانی در حالتِ نمایشی.</summary>
    private readonly Dictionary<string, BundleDto> _mockBundles = new();

    /* ------------------------ Admin: discounts --------------------------- */

    public Task<IReadOnlyList<DiscountCodeDto>> GetDiscountCodesAsync()
        => Task.FromResult<IReadOnlyList<DiscountCodeDto>>(_s.Discounts.ToList());

    public Task<DiscountCodeDto> UpsertDiscountAsync(DiscountCodeDto code)
    {
        var existing = _s.Discounts.FirstOrDefault(d => d.Id == code.Id);
        if (existing is not null) _s.Discounts[_s.Discounts.IndexOf(existing)] = code;
        else _s.Discounts.Insert(0, code);
        return Task.FromResult(code);
    }

    public Task DeleteDiscountAsync(string id)
    {
        var d = _s.Discounts.FirstOrDefault(x => x.Id == id);
        if (d is not null) _s.Discounts.Remove(d);
        return Task.CompletedTask;
    }

    /* ---------------------- تخفیف‌های مناسبتی (کمپین) ---------------------- */

    public Task<IReadOnlyList<CampaignDto>> GetCampaignsAsync()
        => Task.FromResult<IReadOnlyList<CampaignDto>>(
            _mockCampaigns.Select(c => c with { Status = MockCampaignStatus(c) }).ToList());

    public Task<CampaignDto?> SaveCampaignAsync(CampaignInputDto input, string? id = null)
    {
        var now = DateTime.UtcNow;
        var existing = id is null ? null : _mockCampaigns.FirstOrDefault(c => c.Id == id);

        var targets = new List<CampaignTargetDto>();
        foreach (var pid in input.ProductIds)
        {
            var p = _s.Products.FirstOrDefault(x => x.Id == pid);
            if (p is not null)
                targets.Add(new CampaignTargetDto(pid, null, p.Name, p.Slug,
                    string.Equals(p.CategorySlug, "bundles", StringComparison.OrdinalIgnoreCase)));
        }
        foreach (var cid in input.CategoryIds)
        {
            var c = _s.Categories.FirstOrDefault(x => x.Id == cid);
            if (c is not null) targets.Add(new CampaignTargetDto(null, cid, c.Name, c.Slug, c.Slug == "bundles"));
        }

        var saved = new CampaignDto(
            existing?.Id ?? Guid.NewGuid().ToString(),
            input.Title, input.Occasion, input.PercentOff, input.MaxDiscountPerUnitToman,
            input.StartsAt, input.EndsAt, input.IsActive, input.IncludesBundles, input.StackWithCodes,
            input.Note, existing?.CreatedAt ?? now, "active", targets, Array.Empty<string>());

        if (existing is not null) _mockCampaigns[_mockCampaigns.IndexOf(existing)] = saved;
        else _mockCampaigns.Insert(0, saved);

        return Task.FromResult<CampaignDto?>(saved with { Status = MockCampaignStatus(saved) });
    }

    public Task DeleteCampaignAsync(string id)
    {
        var c = _mockCampaigns.FirstOrDefault(x => x.Id == id);
        if (c is not null) _mockCampaigns.Remove(c);
        return Task.CompletedTask;
    }

    public Task<CampaignDto?> SetCampaignActiveAsync(string id, bool active)
    {
        var c = _mockCampaigns.FirstOrDefault(x => x.Id == id);
        if (c is null) return Task.FromResult<CampaignDto?>(null);

        var updated = c with { IsActive = active };
        _mockCampaigns[_mockCampaigns.IndexOf(c)] = updated;
        return Task.FromResult<CampaignDto?>(updated with { Status = MockCampaignStatus(updated) });
    }

    public Task<IReadOnlyList<ActiveCampaignDto>> GetActiveCampaignsAsync()
        => Task.FromResult<IReadOnlyList<ActiveCampaignDto>>(
            _mockCampaigns
                .Where(c => MockCampaignStatus(c) == "active")
                .Select(c => new ActiveCampaignDto(
                    c.Id, c.Title, c.Occasion, c.PercentOff, c.StartsAt, c.EndsAt, c.IncludesBundles,
                    c.Targets.Where(t => t.ProductId is not null).Select(t => t.ProductId!).ToList(),
                    c.Targets.Where(t => t.CategoryId is not null).Select(t => t.CategoryId!).ToList(),
                    c.Targets.Where(t => t.CategoryId is not null && t.Slug is not null).Select(t => t.Slug!).ToList(),
                    c.Targets.Count(t => t.ProductId is not null) == 1 && c.Targets.All(t => t.CategoryId is null)
                        ? c.Targets.First(t => t.ProductId is not null).Slug
                        : null))
                .ToList());

    private static string MockCampaignStatus(CampaignDto c)
    {
        var now = DateTime.UtcNow;
        if (!c.IsActive) return "off";
        if (c.StartsAt > now) return "scheduled";
        if (c.EndsAt < now) return "expired";
        return "active";
    }

    /// <summary>
    /// گزارش در حالتِ نمایشی ساخته نمی‌شود (سفارش‌هایِ نمونه تاریخچهٔ تخفیف ندارند)؛
    /// همان ساختارِ خالی برگردانده می‌شود تا صفحه بدونِ خطا بالا بیاید.
    /// </summary>
    public Task<CampaignReportDto?> GetCampaignReportAsync()
        => Task.FromResult<CampaignReportDto?>(new CampaignReportDto(
            Array.Empty<CampaignReportRowDto>(), 0, 0, 0, 0m, 0m, 0m, null, null, 0m));

    /* ------------------------- پک‌هایِ سازمانی ------------------------- */

    public Task<BundleDto?> GetBundleAsync(string productId)
        => Task.FromResult<BundleDto?>(_mockBundles.TryGetValue(productId, out var b)
            ? b
            : new BundleDto(productId, "WholePack", Array.Empty<BundleModuleDto>()));

    public Task<BundleDto?> SaveBundleAsync(string productId, string mode, IReadOnlyList<BundleModuleDto> items)
    {
        var bundle = new BundleDto(productId, mode, items.ToList());
        _mockBundles[productId] = bundle;
        return Task.FromResult<BundleDto?>(bundle);
    }

    /* --------------------- Admin: catalog mutations ---------------------- */

    public Task<ProductDetailDto> UpsertProductAsync(ProductDetailDto product)
    {
        var existing = _s.Products.FirstOrDefault(p => p.Id == product.Id);
        if (existing is not null) _s.Products[_s.Products.IndexOf(existing)] = product;
        else _s.Products.Insert(0, product);
        return Task.FromResult(product);
    }

    public Task FixAnnualPlanDurationAsync(string planId)
    {
        var product = _s.Products.FirstOrDefault(p => p.Plans.Any(x => x.Id == planId))
            ?? throw new InvalidOperationException("طرح پیدا نشد.");
        var plan = product.Plans.First(p => p.Id == planId);
        if (plan.BillingType != BillingType.Annual)
            throw new InvalidOperationException("فقط اشتراک سالانه را می‌توان اصلاح کرد.");
        var updated = product with { Plans = product.Plans.Select(p => p.Id == planId ? p with { LicenseMonths = 12 } : p).ToList() };
        _s.Products[_s.Products.IndexOf(product)] = updated;
        return Task.CompletedTask;
    }

    public Task DeleteProductAsync(string id)
    {
        var p = _s.Products.FirstOrDefault(x => x.Id == id);
        if (p is not null) _s.Products.Remove(p);
        return Task.CompletedTask;
    }

    /* --------------------------- Content forms --------------------------- */

    /* -------------------------------- پیامک -------------------------------- */
    private bool _smsEnabled;
    private bool _smsSdkSendEnabled;
    private string _smsApiKeyMasked = "";
    private string _smsSender = "";
    private string _smsAdmin = "";
    private readonly List<SmsTemplateDto> _smsTemplates = new()
    {
        new(Guid.NewGuid().ToString(), "order-customer", "ثبتِ سفارش — پیامکِ مشتری", "customer", "",
            "{نام} عزیز، سفارشِ {شماره} به مبلغِ {مبلغ} تومان ثبت شد. {فروشگاه}",
            "token = نام · token2 = شمارهٔ سفارش · token3 = مبلغ (تومان)", true, null),
        new(Guid.NewGuid().ToString(), "consult-admin", "درخواستِ مشاوره — پیامکِ مدیر", "admin", "",
            "درخواستِ مشاورهٔ تازه: {نام} — {موبایل} — موضوع: {موضوع}",
            "token = نام · token2 = موبایل · token3 = موضوع", true, null)
    };
    private readonly List<SmsLogDto> _smsLogs = new();

    public Task<SmsSettingsDto> GetSmsSettingsAsync()
        => Task.FromResult(new SmsSettingsDto(_smsEnabled, "kavenegar", _smsApiKeyMasked.Length > 0,
            _smsApiKeyMasked, _smsSender, _smsAdmin, DateTime.UtcNow, _smsSdkSendEnabled));

    public Task<SmsSettingsDto> SaveSmsSettingsAsync(SmsSettingsDto settings)
    {
        _smsEnabled = settings.Enabled;
        _smsSdkSendEnabled = settings.SdkSendEnabled;
        if (!settings.ApiKeyMasked.Contains('•')) _smsApiKeyMasked = settings.ApiKeyMasked.Length == 0 ? "" : "••••" + settings.ApiKeyMasked[^Math.Min(4, settings.ApiKeyMasked.Length)..];
        _smsSender = settings.SenderNumber;
        _smsAdmin = settings.AdminNumber;
        return GetSmsSettingsAsync();
    }

    public Task<IReadOnlyList<SmsTemplateDto>> GetSmsTemplatesAsync()
        => Task.FromResult<IReadOnlyList<SmsTemplateDto>>(_smsTemplates.ToList());

    public Task<SmsTemplateDto> SaveSmsTemplateAsync(SmsTemplateDto template)
    {
        var index = _smsTemplates.FindIndex(t => t.Id == template.Id);
        if (index >= 0) _smsTemplates[index] = template;
        return Task.FromResult(template);
    }

    public Task<Paged<SmsLogDto>> GetSmsLogsAsync(int page = 1, int pageSize = 20, string? search = null)
        => Task.FromResult(new Paged<SmsLogDto>(_smsLogs.Take(pageSize).ToList(),
            new PagedMeta(1, pageSize, _smsLogs.Count, 1)));

    public Task<SmsTestResultDto> SendTestSmsAsync(string phone, string? templateKey = null)
    {
        var ok = _smsEnabled;
        var message = ok ? "پیامکِ آزمایشی فرستاده شد." : "پیامک خاموش است.";
        _smsLogs.Insert(0, new SmsLogDto(Guid.NewGuid().ToString(), phone, templateKey ?? "test",
            "ارسالِ آزمایشی", null, "پیامکِ آزمایشی", ok ? "sent" : "skipped",
            ok ? null : message, ok ? "1" : null, "test", DateTime.UtcNow));
        return Task.FromResult(new SmsTestResultDto(ok, !ok, message, ok ? "1" : null));
    }

    public Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync()
        => Task.FromResult<IReadOnlyList<NotificationDto>>(_s.Notifications
            .Where(n => n.UserId == _s.CurrentUserId).OrderByDescending(n => n.CreatedAt).ToList());

    public Task MarkNotificationReadAsync(string id)
    {
        var n = _s.Notifications.FirstOrDefault(x => x.Id == id);
        if (n is not null)
        {
            _s.Notifications[_s.Notifications.IndexOf(n)] = n with { IsRead = true };
        }
        return Task.CompletedTask;
    }

    public Task SubmitContactAsync(string name, string email, string? company, string topic, string message,
        string? phone = null)
        => Task.CompletedTask;

    public Task SubmitDemoRequestAsync(string? productId, string name, string email, string? company,
        string? companySize, string? message, string? topic = null, string? phone = null) => Task.CompletedTask;

    /* ------------------------------ helpers ------------------------------ */

    private static Paged<T> Page<T>(IReadOnlyList<T> items, int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = items.Count;
        var slice = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new Paged<T>(slice, new PagedMeta(page, pageSize, total, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize))));
    }

    private static string LicenseKey()
    {
        const string charset = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var rnd = Random.Shared;
        string Group(int n) => new(Enumerable.Range(0, n).Select(_ => charset[rnd.Next(charset.Length)]).ToArray());
        return $"NW-{Group(5)}-{Group(5)}-{Group(5)}-{Group(5)}";
    }

    private static readonly string[] PersianMonths =
        { "", "دی", "بهمن", "اسفند", "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر" };

    /// <summary>نام ماهِ شمسیِ متناظر با یک تاریخ میلادی (تقریبی، برای برچسبِ نمودار).</summary>
    private static string PersianMonthName(int gregorianMonth) => PersianMonths[gregorianMonth];

    private static int RandomRevenueFor(DateTime month)
    {
        // دادهٔ تاریخیِ نمایشی برای ماه‌های بدون سفارشِ واقعی
        var seed = month.Year * 100 + month.Month;
        return 180_000 + (seed * 7919 % 420_000);
    }

    /* ------------------- وبلاگ و درخواست‌های دمو (حافظه‌ای) ------------------ */
    // این پیاده‌سازی فقط برای توسعهٔ آفلاین است؛ مقدارِ پیش‌فرضِ DI بر Api متکی است.

    private static readonly List<ArticleDto> _articles = new()
    {
        new ArticleDto("a-mock-1", "erp-vs-accounting",
            "تفاوتِ ERP با نرم‌افزار حسابداری چیست؟",
            "حسابداری یک بخش است؛ ERP کلِ سازمان را در یک پایگاه‌دادهٔ واحد به هم می‌دوزد.",
            "نرم‌افزار حسابداری فقط رویدادهای مالی را ثبت می‌کند. ERP اما انبار، خرید، تولید و فروش را هم به همان داده وصل می‌کند؛ در نتیجه گزارشِ بهای تمام‌شده در لحظه به‌روز می‌شود.",
            "راهنما", true, DateTime.UtcNow.AddDays(-12), 6),
        new ArticleDto("a-mock-2", "license-models",
            "کدام مدلِ لایسنس برای شما به‌صرفه‌تر است؟",
            "یک‌باره در برابر اشتراک سالانه؛ محاسبهٔ نقطهٔ سر‌به‌سر.",
            "اگر افقِ استفادهٔ شما زیرِ سه سال است، مدلِ یک‌باره ارزان‌تر تمام می‌شود؛ بالاتر از آن، اشتراکِ سالانه به‌دلیلِ به‌روزرسانی‌های پیوسته مقرون‌به‌صرفه‌تر است.",
            "قیمت‌گذاری", true, DateTime.UtcNow.AddDays(-30), 5),
    };

    public Task<Paged<ArticleDto>> GetArticlesAsync(int page = 1, int pageSize = 9, bool publishedOnly = true)
    {
        var q = _articles.Where(a => !publishedOnly || a.IsPublished).ToList();
        var take = q.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new Paged<ArticleDto>(take,
            new PagedMeta(page, pageSize, q.Count, (int)Math.Ceiling(q.Count / (double)pageSize))));
    }

    public Task<ArticleDto?> GetArticleBySlugAsync(string slug)
        => Task.FromResult(_articles.FirstOrDefault(a => a.Slug == slug));

    public Task<ArticleDto> UpsertArticleAsync(ArticleInput input)
    {
        var dto = new ArticleDto(input.Id ?? "a-" + Guid.NewGuid().ToString("N")[..8], input.Slug,
            input.Title, input.Excerpt, input.Body, input.Category, input.IsPublished,
            DateTime.UtcNow, input.ReadMinutes <= 0 ? 4 : input.ReadMinutes);
        var i = _articles.FindIndex(a => a.Id == dto.Id);
        if (i >= 0) _articles[i] = dto; else _articles.Insert(0, dto);
        return Task.FromResult(dto);
    }

    public Task DeleteArticleAsync(string id)
    {
        _articles.RemoveAll(a => a.Id == id);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DemoRequestDto>> GetMyDemoRequestsAsync()
        => Task.FromResult<IReadOnlyList<DemoRequestDto>>(Array.Empty<DemoRequestDto>());

    public Task<IReadOnlyList<DemoRequestDto>> GetDemoRequestsAsync(string? status = null)
        => Task.FromResult<IReadOnlyList<DemoRequestDto>>(Array.Empty<DemoRequestDto>());

    public Task UpdateDemoRequestStatusAsync(string id, DemoRequestStatus status)
        => Task.CompletedTask;

    /* ============================== چت‌بات (دورِ ۷۲) ============================== */

    public Task<(bool Enabled, string Welcome)> GetChatWelcomeAsync()
        => Task.FromResult((true, "سلام! دستیارِ هوشمندِ فروغ آریا پارسیان هستم — در حالتِ نمایشی."));

    public Task<ChatReplyDto> AskChatbotAsync(string message, string? sessionKey, string? pageUrl = null)
        => Task.FromResult(new ChatReplyDto(Guid.NewGuid().ToString(), "این پاسخِ نمایشی است؛ با اتصالِ سرور، از دانشِ واقعیِ سایت پاسخ داده می‌شود.", "fallback", false));

    public Task<ChatbotSettingsDto> GetChatbotSettingsAsync()
        => Task.FromResult(new ChatbotSettingsDto(true, false, "", "", "gpt-4o-mini", "", null));

    public Task<ChatbotSettingsDto> SaveChatbotSettingsAsync(ChatbotSettingsDto settings)
        => Task.FromResult(settings);

    public Task<Paged<ChatConversationDto>> GetChatConversationsAsync(int page = 1, int pageSize = 15, bool? unansweredOnly = null, string? search = null)
        => Task.FromResult(Paged<ChatConversationDto>.Empty(pageSize));

    public Task<ChatConversationDetailDto?> GetChatConversationAsync(string id)
        => Task.FromResult<ChatConversationDetailDto?>(null);

    public Task PromoteChatMessageAsync(string messageId, string? question = null, string? answer = null)
        => Task.CompletedTask;
}
