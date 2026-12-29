using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Northwind.Core.Mapping;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Messaging;
using Northwind.Core.Services.Payments;
using Northwind.Core.Services.Realtime;
using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Security;
using Northwind.Data.Entities.Identity;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Commerce;
using Northwind.Data.Entities.Support;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Commerce;

public interface IOrderService
{
    /// <summary>تسویه‌حساب: سبد → سفارش + پرداخت + فاکتور + لایسنس.</summary>
    /// <summary>
    /// تسویه‌حساب. <paramref name="userId"/> تهی یعنی «خریدِ مهمان»: سفارش به
    /// حسابی با ایمیلِ صورتحساب وصل می‌شود و اگر چنین حسابی نباشد ساخته می‌شود.
    /// </summary>
    Task<CheckoutResultViewModel> CheckoutAsync(CheckoutInput input, Guid? userId, CancellationToken ct = default);
    /// <summary>برگشت از درگاه: تطبیق پرداختِ ذخیره‌شده و صدورِ سفارش/بسته؛ آدرسِ صفحهٔ نتیجهٔ کلاینت را برمی‌گرداند.</summary>
    Task<string> HandlePaymentCallbackAsync(string? authority, string? status, CancellationToken ct = default);
    Task<CheckoutRecoveryView> RecoverCheckoutAsync(CheckoutRecoveryInput input, Guid? userId, CancellationToken ct = default);
    Task<OrderViewModel?> RecoverManualAsync(Guid requestId, Guid adminId, CancellationToken ct = default);

    Task<PagedViewModel<OrderViewModel>> ListMineAsync(Guid userId, ListQuery query, OrderStatus? status = null, CancellationToken ct = default);
    Task<OrderViewModel> GetAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct = default);

    Task<PagedViewModel<OrderViewModel>> AdminListAsync(ListQuery query, OrderStatus? status, CancellationToken ct = default);
    Task<OrderViewModel> UpdateStatusAsync(Guid id, OrderStatus status, CancellationToken ct = default);

    /// <summary>ثبتِ سفارشِ دستی از پنلِ مدیر (فروشِ تلفنی/حضوری/حواله).</summary>
    Task<OrderViewModel> CreateManualAsync(ManualOrderInput input, Guid adminId, CancellationToken ct = default);

    Task<PagedViewModel<InvoiceViewModel>> InvoicesMineAsync(Guid userId, ListQuery query, CancellationToken ct = default);
    Task<InvoiceViewModel> GetInvoiceAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct = default);
}

public sealed class OrderService : IOrderService
{
    private readonly NorthwindDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly IModulePricingService _pricing;
    private readonly INotifyService _notify;
    private readonly ISmsService _sms;
    private readonly ICampaignPricingService _campaigns;
    private readonly IHostEnvironment? _environment;
    private readonly IConfiguration? _configuration;
    private readonly ZarinpalGatewayFactory? _gatewayFactory;

    public OrderService(NorthwindDbContext db, IPasswordHasher hasher, IModulePricingService pricing,
        INotifyService notify, ISmsService sms, ICampaignPricingService campaigns,
        IHostEnvironment? environment = null, IConfiguration? configuration = null,
        ZarinpalGatewayFactory? gatewayFactory = null)
    {
        _db = db;
        _hasher = hasher;
        _pricing = pricing;
        _notify = notify;
        _sms = sms;
        _campaigns = campaigns;
        _environment = environment;
        _configuration = configuration;
        _gatewayFactory = gatewayFactory;
    }

    /// <summary>
    /// خریدار را مشخص می‌کند.
    ///
    /// اگر کاربر وارد شده باشد، همان است. اگر نه (خریدِ مهمان)، حسابِ موجود با
    /// ایمیلِ صورتحساب پیدا می‌شود و اگر نبود یک حسابِ مشتری ساخته می‌شود.
    /// چرا حساب بسازیم؟ چون سفارش، فاکتور و لایسنس باید صاحب داشته باشند و
    /// کاربر بعداً با همین ایمیل آن‌ها را در پنل ببیند. رمزِ چنین حسابی تصادفی
    /// است، پس تا وقتی خودش رمز تعیین نکند کسی نمی‌تواند با آن وارد شود.
    /// </summary>
    private async Task<User> ResolveBuyerAsync(CheckoutInput input, Guid? userId, CancellationToken ct)
    {
        if (userId is { } id && id != Guid.Empty)
            return await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw new NotFoundException("کاربر", id);

        var email = input.BillingEmail.Trim().ToLowerInvariant();

        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == email, ct);
        if (existing is not null)
            throw new BusinessRuleException("برای خرید با این ایمیل، ابتدا وارد حساب خود شوید.", "existing_account_sign_in_required");

        var buyer = new User
        {
            Email = email,
            FullName = string.IsNullOrWhiteSpace(input.BillingName) ? email : input.BillingName.Trim(),
            PasswordHash = _hasher.Hash(Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")),
            Role = Role.Customer,
            AccountType = input.AccountType,
            Company = input.BillingCompany ?? input.CompanyName,
            Country = input.BillingCountry,
            EconomicCode = input.EconomicCode,
            NationalId = input.NationalId
        };

        _db.Users.Add(buyer);
        return buyer;
    }

    private static string Digest(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static string CheckoutScope(Guid? userId, string sessionKey) => Digest(userId is { } uid && uid != Guid.Empty
        ? "checkout:user:" + uid.ToString("N")
        : "checkout:guest:" + (CartSession.GuestKey(sessionKey) ?? throw new BadRequestException("شناسهٔ سبد معتبر نیست.", "session_key_required")));
    private static string CheckoutPayload(CheckoutInput x) => Digest(new { x.DiscountCode, x.ExpectedTotalToman, x.PaymentMethod,
        x.BillingName, x.BillingCompany, x.BillingEmail, x.BillingMobile, x.BillingCountry, x.VatId, x.Notes,
        x.AccountType, x.EconomicCode, x.NationalId, x.CompanyName });
    private async Task<Order?> ReplayAsync(Guid requestId, string scope, string? payload, CancellationToken ct)
    {
        if (requestId == Guid.Empty) throw new BadRequestException("شناسهٔ یکتای درخواست لازم است؛ صفحه را تازه کنید.", "request_id_required");
        var order = await _db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.CategoryCapacities)
            .Include(o => o.Payment).Include(o => o.Invoice).Include(o => o.User)
            .FirstOrDefaultAsync(o => o.RequestId == requestId, ct);
        if (order is null) return null;
        if (order.RequestScopeHash != scope || (payload is not null && order.RequestPayloadHash != payload))
            throw new ConflictException("این شناسه برای درخواست دیگری استفاده شده است.", "request_id_conflict");
        return order;
    }

    public async Task<CheckoutRecoveryView> RecoverCheckoutAsync(CheckoutRecoveryInput input, Guid? userId, CancellationToken ct = default)
    {
        var order = await ReplayAsync(input.RequestId, CheckoutScope(userId, input.SessionKey), null, ct);
        if (order is null) return new CheckoutRecoveryView(null);
        var confirmed = order.Payment?.Status == PaymentStatus.Succeeded
            && string.Equals(order.Payment.Provider, "zarinpal", StringComparison.OrdinalIgnoreCase)
            && order.Status is OrderStatus.Paid or OrderStatus.Processing or OrderStatus.Completed;
        var redirect = !confirmed && order.Payment?.Status == PaymentStatus.Pending
            && string.Equals(order.Payment.Provider, "zarinpal", StringComparison.OrdinalIgnoreCase)
            && order.Payment.Authority is not null
            ? _gatewayFactory?.StartPayUri(order.Payment.Authority) : null;
        return new CheckoutRecoveryView(new CheckoutResultViewModel(order.ToViewModel(), confirmed,
            confirmed ? "وضعیت سفارش بازیابی شد."
                : redirect is not null ? "پرداخت این درخواست در انتظار تکمیل در درگاه است."
                : "پرداخت واقعی برای این درخواست تأیید نشده است.", redirect));
    }
    public async Task<OrderViewModel?> RecoverManualAsync(Guid requestId, Guid adminId, CancellationToken ct = default)
        => (await ReplayAsync(requestId, Digest("manual:admin:" + adminId.ToString("N")), null, ct))?.ToViewModel();

    public async Task<CheckoutResultViewModel> CheckoutAsync(CheckoutInput input, Guid? userId, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(input.CardNumber) || !string.IsNullOrWhiteSpace(input.CardName))
            throw new BadRequestException("اطلاعات کارت را در فروشگاه وارد نکنید.", "card_data_not_allowed");

        // Mock payments exist only in an explicitly opted-in Development environment;
        // everywhere else the real gateway must be configured or checkout stays unavailable (503).
        var mockAllowed = _environment?.IsDevelopment() == true
            && _configuration?.GetValue<bool>("Payments:AllowDevelopmentMockCheckout") == true;
        var gateway = mockAllowed ? null : _gatewayFactory?.Create();
        if (!mockAllowed && gateway is null)
            throw new PaymentGatewayUnavailableException("پرداخت اینترنتی هنوز آماده نیست. لطفاً بعداً تلاش کنید.");
        using var gatewayLease = gateway;

        var started = await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            return await StartCheckoutTransactionalAsync(input, userId, mockAllowed, ct);
        });

        if (started.Completed is not null) return started.Completed;
        var orderId = started.OrderId!.Value;

        if (mockAllowed)
        {
            if (!string.Equals(started.Provider, "mock", StringComparison.OrdinalIgnoreCase))
                throw new PaymentGatewayUnavailableException("پرداخت اینترنتی هنوز آماده نیست. لطفاً بعداً تلاش کنید.");
            await ConfirmOrderAsync(orderId, $"MOCK-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..28], started.Mobile, ct);
            var confirmedOrder = await LoadOrderResultAsync(orderId, ct);
            return new CheckoutResultViewModel(confirmedOrder, true, "پرداخت با موفقیت انجام شد.");
        }

        if (!string.Equals(started.Provider, "zarinpal", StringComparison.OrdinalIgnoreCase))
            throw new PaymentGatewayUnavailableException("پرداخت اینترنتی هنوز آماده نیست. لطفاً بعداً تلاش کنید.");

        // Resume an already-issued attempt for this immutable pending order.
        var pending = await _db.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.OrderId == orderId, ct);
        if (pending?.Status == PaymentStatus.Pending && pending.Authority is not null)
        {
            var resumedOrder = await LoadOrderResultAsync(orderId, ct);
            return new CheckoutResultViewModel(resumedOrder, false, "در حال انتقال به درگاه پرداخت…",
                _gatewayFactory!.StartPayUri(pending.Authority));
        }
        // A previous attempt whose outcome is unknown must be reconciled, never blindly re-requested.
        if (started.AttemptPreExisted && pending?.Status == PaymentStatus.Pending)
            throw new BusinessRuleException("وضعیت درخواست پرداخت قبلی مشخص نیست؛ برای ادامه با پشتیبانی تماس بگیرید.", "payment_outcome_unknown");

        ZarinpalGateway.PaymentRequest request;
        try
        {
            request = await gateway!.RequestAsync(started.Total, ct);
        }
        catch (ZarinpalRejectedException)
        {
            await MarkPaymentFailedAsync(orderId, ct);
            throw new BusinessRuleException("درگاه پرداخت این درخواست را نپذیرفت؛ دوباره تلاش کنید.", "payment_rejected");
        }
        catch (ZarinpalUnknownOutcomeException)
        {
            throw new BusinessRuleException("وضعیت درخواست پرداخت مشخص نیست؛ برای ادامه با پشتیبانی تماس بگیرید.", "payment_outcome_unknown");
        }

        await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            var payment = await _db.Payments.FirstAsync(p => p.OrderId == orderId, ct);
            if (payment.Status == PaymentStatus.Succeeded) return;
            payment.Authority = request.Authority;
            payment.Status = PaymentStatus.Pending;
            await _db.SaveChangesAsync(ct);
        });

        var pendingOrder = await LoadOrderResultAsync(orderId, ct);
        return new CheckoutResultViewModel(pendingOrder, false, "در حال انتقال به درگاه پرداخت…", request.RedirectUri.ToString());
    }

    private async Task<StartedCheckout> StartCheckoutTransactionalAsync(CheckoutInput input, Guid? userId, bool mock, CancellationToken ct)
    {
        // Prices and the pending-order snapshot are read and recorded in one
        // serializable transaction. Payment confirmation (invoice, capacity,
        // entitlements, cart clearing) happens later in ConfirmOrderAsync.
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var scope = CheckoutScope(userId, input.SessionKey);
        var payload = CheckoutPayload(input);
        var expectedProvider = mock ? "mock" : "zarinpal";

        Order? rebuildOrder = null;
        var replay = await ReplayAsync(input.RequestId, scope, payload, ct);
        if (replay is not null)
        {
            if (replay.Status is OrderStatus.Cancelled or OrderStatus.Refunded)
                throw new ConflictException("سفارش این درخواست بعداً لغو یا مسترد شده است؛ وضعیت آن را در حساب خود بررسی کنید.", "order_no_longer_active");
            if (replay.Payment is null)
                throw new ConflictException("این شناسهٔ درخواست قبلاً ثبت شده است.", "duplicate_request");
            if (!string.Equals(replay.Payment.Provider, expectedProvider, StringComparison.OrdinalIgnoreCase))
                throw new ConflictException("این شناسهٔ درخواست قبلاً با درگاه دیگری ثبت شده است.", "duplicate_request");
            if (replay.Payment.Status == PaymentStatus.Succeeded)
            {
                if (replay.Status is OrderStatus.Paid or OrderStatus.Processing or OrderStatus.Completed)
                {
                    await tx.RollbackAsync(ct);
                    return new StartedCheckout(replay.Id,
                        new CheckoutResultViewModel(replay.ToViewModel(), true, "سفارش قبلاً ثبت شده است."),
                        null, replay.TotalToman, replay.Payment.Provider, true);
                }
                throw new ConflictException("وضعیت پرداخت این سفارش نیاز به بررسی دارد.", "pending_order_review_required");
            }
            if (replay.Payment.Status == PaymentStatus.Pending)
            {
                await tx.RollbackAsync(ct);
                return new StartedCheckout(replay.Id, null, null, replay.TotalToman, replay.Payment.Provider, true);
            }
            if (replay.Payment.Status != PaymentStatus.Failed)
                throw new ConflictException("این شناسهٔ درخواست قبلاً ثبت شده است.", "duplicate_request");

            // A known-failed attempt may be rebuilt from the current cart under
            // the same RequestId. Clear its snapshot now; the transaction rolls
            // everything back if re-pricing below fails.
            rebuildOrder = await _db.Orders.Include(o => o.Payment).Include(o => o.Items)
                .Include(o => o.CategoryCapacities).Include(o => o.User)
                .FirstAsync(o => o.Id == replay.Id, ct);
            var staleSelections = await _db.PackageCartSelections.Where(x => x.OrderId == rebuildOrder.Id).ToListAsync(ct);
            foreach (var stale in staleSelections) stale.OrderId = null;
            _db.OrderItems.RemoveRange(rebuildOrder.Items);
            _db.OrderCategoryCapacities.RemoveRange(rebuildOrder.CategoryCapacities);
            rebuildOrder.Payment!.Authority = null;
            rebuildOrder.Payment.TransactionRef = null;
            rebuildOrder.Payment.PaidAt = null;
            rebuildOrder.Payment.Status = PaymentStatus.Pending;
            await _db.SaveChangesAsync(ct);
        }
        else
        {
            // One in-flight payment per buyer/session scope: never start a second
            // charge while one is pending (its result may still be unknown).
            var inFlight = await _db.Orders.AsNoTracking().Include(o => o.Payment)
                .FirstOrDefaultAsync(o => o.RequestScopeHash == scope && o.Status == OrderStatus.Pending
                    && o.Payment != null && o.Payment.Status == PaymentStatus.Pending, ct);
            if (inFlight?.Payment is not null)
            {
                if (!string.Equals(inFlight.Payment.Provider, expectedProvider, StringComparison.OrdinalIgnoreCase))
                    throw new ConflictException("این شناسهٔ درخواست قبلاً با درگاه دیگری ثبت شده است.", "duplicate_request");
                if (inFlight.Payment.Authority is not null)
                {
                    await tx.RollbackAsync(ct);
                    return new StartedCheckout(inFlight.Id, null, null, inFlight.TotalToman, inFlight.Payment.Provider, true);
                }
                throw new BusinessRuleException("وضعیت درخواست پرداخت قبلی مشخص نیست؛ برای ادامه با پشتیبانی تماس بگیرید.", "payment_outcome_unknown");
            }
        }

        var packageRows = await PackageCart.Owned(_db, input.SessionKey, userId)
            .Include(x => x.Category).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        if (mock && packageRows.Count > 0)
            throw new BusinessRuleException("تسویهٔ آزمایشی فقط برای اقلام معمولی است؛ بسته‌ها پس از فعال‌شدن درگاه پرداخت می‌شوند.", "package_checkout_not_available");

        var user = rebuildOrder?.User
            ?? (rebuildOrder is null ? await ResolveBuyerAsync(input, userId, ct)
                : await _db.Users.FirstAsync(u => u.Id == rebuildOrder.UserId, ct));
        if (user.Locked)
            throw new ForbiddenException("حسابِ شما قفل است.");
        var buyerId = user.Id;

        // For older signed-in clients only, use their profile when no mobile was supplied.
        var mobile = SmsPhone.Normalize(input.BillingMobile)
            ?? (string.IsNullOrWhiteSpace(input.BillingMobile) && userId is { } id && id != Guid.Empty
                ? SmsPhone.Normalize(user.Phone) : null)
            ?? throw new BadRequestException("شماره موبایل معتبر برای دریافت پیامک سفارش لازم است.", "invalid_mobile");
        if (string.IsNullOrWhiteSpace(user.Phone)) user.Phone = mobile;

        var guestKey = CartSession.GuestReadKey(input.SessionKey);
        var signedIn = userId is { } caller && caller != Guid.Empty;

        var cartItems = await _db.CartItems
            .Include(c => c.Product).ThenInclude(pr => pr!.Category)
            .Where(c => c.UserId == buyerId
                || (c.UserId == null && guestKey != null && c.SessionKey == guestKey))
            .ToListAsync(ct);

        var upgrades = await CategoryUpgradeCart.LoadAsync(_db, signedIn ? buyerId : null, ct);
        if (cartItems.Count == 0 && upgrades.Count == 0 && packageRows.Count == 0)
            throw new BusinessRuleException("سبدِ خرید خالی است.", "cart_empty");
        var upgradeViews = await CategoryUpgradeCart.DescribeAsync(_db, upgrades, signedIn ? buyerId : null, ct);
        if (upgradeViews.Any(x => x.RequiresReconfiguration))
            throw new BusinessRuleException("ظرفیت یا شرایط این افزایش تغییر کرده است؛ آن را حذف و دوباره انتخاب کنید.", "category_upgrade_reconfigure_required");

        // Package selections are revalidated and re-priced here from server
        // catalog + entitlement data; a missing/failed quote fails closed.
        var packageSelections = await PackageCart.DescribeAsync(_db, input.SessionKey, userId, ct);
        if (packageSelections.Any(x => x.RequiresReconfiguration || x.HasCategoryConflict))
            throw new BusinessRuleException("یک یا چند بسته نیازمند انتخاب دوباره است؛ آن‌ها را حذف و دوباره انتخاب کنید.", "package_selection_invalid");
        var packageQuotes = await PackageCartQuote.BuildAsync(_db, packageSelections, buyerId, ct);
        var packageBase = 0m;
        foreach (var row in packageRows)
        {
            if (!packageQuotes.TryGetValue(row.Id, out var priced) || priced.Quote is null)
                throw new BusinessRuleException("قیمت یک یا چند بسته در حال حاضر قابل محاسبه نیست؛ سبد را تازه کنید و دوباره تلاش کنید.", "package_pricing_unavailable");
            packageBase += priced.Quote.SubtotalToman;
        }

        foreach (var item in cartItems)
            CartPricing.ValidateCheckout(_pricing, item);

        var settings = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var taxBps = settings?.TaxRateBps ?? 0;

        var quotes = new Dictionary<Guid, CampaignQuote>();
        foreach (var item in cartItems.Where(c => c.Product is not null))
        {
            var product = item.Product!;
            quotes[item.Id] = await _campaigns.QuoteAsync(new CampaignProductRef(product.Id, product.CategoryId,
                CartPricing.BaseUnitPrice(item), string.Equals(product.Category?.Slug, "bundles", StringComparison.OrdinalIgnoreCase)), ct);
        }

        var lines = cartItems
            .Where(c => c.Product is not null)
            .Select(c =>
            {
                var baseUnit = CartPricing.BaseUnitPrice(c);
                var quote = quotes.TryGetValue(c.Id, out var q) && q.HasDiscount
                    ? q
                    : CampaignQuote.None(baseUnit);

                return new
                {
                    Item = c,
                    Product = c.Product!,
                    BaseUnitPrice = baseUnit,
                    UnitPrice = quote.UnitPriceToman,
                    DiscountPerUnit = quote.DiscountPerUnitToman,
                    Quote = quote,
                    LineTotal = quote.UnitPriceToman * c.Quantity
                };
            })
            .ToList();

        var capacityCharges = await CategoryCartQuote.BuildAsync(_db, cartItems, signedIn ? buyerId : null, ct, upgrades);
        if (capacityCharges.Any(x => x.RequiresReview))
            throw new BusinessRuleException("ظرفیت خریدهای قبلی این دسته باید توسط پشتیبانی بررسی شود.", "category_capacity_review_required");
        var legacySubtotal = lines.Sum(l => l.BaseUnitPrice * l.Item.Quantity) + capacityCharges.Sum(x => x.AmountToman);
        var campaignDiscount = lines.Sum(l => l.DiscountPerUnit * l.Item.Quantity);
        var afterCampaign = legacySubtotal - campaignDiscount;

        DiscountCode? discount = null;
        if (!string.IsNullOrWhiteSpace(input.DiscountCode))
        {
            var normalized = input.DiscountCode.Trim().ToUpperInvariant();
            discount = await _db.DiscountCodes.FirstOrDefaultAsync(d => d.Code.ToUpper() == normalized, ct);

            if (discount is null)
                throw new BusinessRuleException("کدِ تخفیف معتبر نیست.", "discount_not_found");
            if (!discount.IsActive)
                throw new BusinessRuleException("کدِ تخفیف غیرفعال است.", "discount_inactive");
            if (discount.ExpiresAt is not null && discount.ExpiresAt < DateTime.UtcNow)
                throw new BusinessRuleException("کدِ تخفیف منقضی شده است.", "discount_expired");
            if (discount.MaxRedemptions > 0 && discount.TimesRedeemed >= discount.MaxRedemptions)
                throw new BusinessRuleException("ظرفیتِ کدِ تخفیف پر شده است.", "discount_exhausted");
        }

        // The code applies to the combined legacy + package remainder.
        var combinedAfterCampaign = afterCampaign + packageBase;
        var discountToman = discount is null ? 0m : Money.Round(combinedAfterCampaign * (discount.PercentOff / 100m));

        /* Installation is charged once when any local line (legacy or package) is present. */
        var installationFee = CloudPricing.InstallationFee(settings,
            lines.Any(l => l.Item.CloudMonths == 0) || packageRows.Any(p => p.DeliveryType == 1));

        var tax = Money.Round((combinedAfterCampaign - discountToman + installationFee) * (taxBps / 10_000m));
        var total = combinedAfterCampaign - discountToman + installationFee + tax;
        // Final rounding rule for the gateway: nearest whole rial (0.1 Toman).
        total = Math.Round(total, 1, MidpointRounding.AwayFromZero);
        if (!mock && total < 1000m)
            throw new BusinessRuleException("مبلغ نهایی کمتر از حداقل مبلغ قابل پرداخت در درگاه است.", "payment_amount_below_minimum");
        if (input.ExpectedTotalToman is null || input.ExpectedTotalToman.Value != total)
            throw new BusinessRuleException("مبلغ سبد تغییر کرده است؛ سبد را تازه کنید و مبلغ را دوباره بررسی کنید.", "cart_total_changed");

        var now = DateTime.UtcNow;
        Order order;
        if (rebuildOrder is null)
        {
            order = new Order
            {
                OrderNumber = await NextOrderNumberAsync(ct),
                RequestId = input.RequestId, RequestScopeHash = scope, RequestPayloadHash = payload,
                UserId = buyerId,
                Status = OrderStatus.Pending,
                SubtotalToman = legacySubtotal + packageBase,
                CampaignDiscountToman = campaignDiscount,
                DiscountToman = discountToman,
                TaxToman = tax,
                TotalToman = total,
                InstallationFeeToman = installationFee,
                Currency = "IRT",
                DiscountCode = discount?.Code,
                PlacedAt = now,
                AccountType = input.AccountType,
                BillingName = input.BillingName,
                BillingCompany = input.BillingCompany ?? input.CompanyName,
                BillingEmail = input.BillingEmail,
                BillingCountry = input.BillingCountry,
                EconomicCode = input.EconomicCode,
                NationalId = input.NationalId,
                Notes = input.Notes
            };
            order.Payment = new Payment
            {
                Provider = expectedProvider,
                Method = string.IsNullOrWhiteSpace(input.PaymentMethod) ? "card" : input.PaymentMethod,
                AmountToman = total,
                Status = PaymentStatus.Pending
            };
            _db.Orders.Add(order);
        }
        else
        {
            order = rebuildOrder;
            order.Status = OrderStatus.Pending;
            order.SubtotalToman = legacySubtotal + packageBase;
            order.CampaignDiscountToman = campaignDiscount;
            order.DiscountToman = discountToman;
            order.TaxToman = tax;
            order.TotalToman = total;
            order.InstallationFeeToman = installationFee;
            order.DiscountCode = discount?.Code;
            order.UpdatedAt = now;
            order.AccountType = input.AccountType;
            order.BillingName = input.BillingName;
            order.BillingCompany = input.BillingCompany ?? input.CompanyName;
            order.BillingEmail = input.BillingEmail;
            order.BillingCountry = input.BillingCountry;
            order.EconomicCode = input.EconomicCode;
            order.NationalId = input.NationalId;
            order.Notes = input.Notes;
            order.Payment!.AmountToman = total;
            order.Payment.Provider = expectedProvider;
            order.Payment.Method = string.IsNullOrWhiteSpace(input.PaymentMethod) ? "card" : input.PaymentMethod;
            order.Payment.Status = PaymentStatus.Pending;
        }

        foreach (var line in lines)
        {
            order.Items.Add(new OrderItem
            {
                ProductId = line.Product.Id,
                ProductName = line.Product.Name,
                BillingType = line.Item.CloudMonths == 12 ? BillingType.Annual : BillingType.OneTime,
                UnitPriceToman = line.UnitPrice,
                Quantity = line.Item.Quantity,
                LineTotalToman = line.LineTotal,
                Users = capacityCharges.First(x => x.CategoryId == line.Product.CategoryId).ResultingCapacity,
                ExtraCompanies = line.Item.ExtraCompanies,
                IncludeAndroid = line.Item.IncludeAndroid,
                IncludeIos = line.Item.IncludeIos,
                UnitPriceBeforeDiscountToman = line.BaseUnitPrice,
                DiscountPercent = line.Quote.PercentOff,
                DiscountToman = line.DiscountPerUnit * line.Item.Quantity,
                CampaignTitle = line.Quote.Title,
                CampaignId = line.Quote.CampaignId,
                CloudMonths = line.Item.CloudMonths
            });
        }

        foreach (var charge in capacityCharges)
        {
            order.CategoryCapacities.Add(new OrderCategoryCapacity {
                CategoryId = charge.CategoryId, CategoryName = charge.CategoryName,
                IncludedUsers = charge.IncludedUsers, PreviousCapacity = charge.PreviousCapacity,
                ResultingCapacity = charge.ResultingCapacity, AdditionalUsers = charge.AdditionalUsers,
                PricePerUserToman = charge.PricePerUserToman, AmountToman = charge.AmountToman });
        }

        // One priced OrderItem per product included in a purchased package: the
        // product's own quote amount plus an equal share of the package
        // platform/add-on overhead, so the rows sum to the package total. Real
        // ownership is recorded only in UserPackageEntitlements at confirmation.
        foreach (var row in packageRows)
        {
            var selection = packageSelections.First(x => x.Id == row.Id);
            var quote = packageQuotes[row.Id].Quote!;
            var category = row.Category
                ?? throw new BusinessRuleException("قیمت یک یا چند بسته در حال حاضر قابل محاسبه نیست؛ سبد را تازه کنید و دوباره تلاش کنید.", "package_pricing_unavailable");
            if (quote.Products.Count == 0)
                throw new BusinessRuleException("یک یا چند بسته محصولی ندارد؛ آن‌ها را از سبد حذف کنید.", "package_products_invalid");
            var effectivePlatforms = row.Platforms | PackageCart.DefaultPlatform(category, row.DeliveryType);
            var overhead = quote.PlatformTotalToman + quote.AddonTotalToman;
            var share = Money.Round(overhead / quote.Products.Count);
            var remainder = overhead - share * quote.Products.Count;
            for (var i = 0; i < quote.Products.Count; i++)
            {
                var productQuote = quote.Products[i];
                var amount = productQuote.AmountToman + share + (i == 0 ? remainder : 0m);
                order.Items.Add(new OrderItem
                {
                    ProductId = productQuote.ProductId,
                    ProductName = productQuote.Name,
                    BillingType = BillingType.OneTime,
                    UnitPriceBeforeDiscountToman = amount,
                    UnitPriceToman = amount,
                    Quantity = 1,
                    LineTotalToman = amount,
                    Users = Math.Max(row.Users, Math.Max(1, category.UsersIncluded)),
                    ExtraCompanies = Math.Max(0, row.Companies - Math.Max(1, category.CompaniesIncluded)),
                    IncludeAndroid = (effectivePlatforms & 2) != 0,
                    IncludeIos = (effectivePlatforms & 4) != 0,
                    CloudMonths = row.DeliveryType == 2 ? 1 : 0
                });
            }
            // Link (do not delete) the selection: it leaves the cart now and is
            // consumed into an entitlement only after verified payment.
            row.OrderId = order.Id;
        }

        // Adopt guest legacy rows into the buyer account so confirmation can
        // clear exactly this checkout's rows; SessionKey is preserved so a
        // failed payment can hand the rows back to the guest cart.
        foreach (var item in cartItems.Where(c => c.UserId is null))
            item.UserId = buyerId;

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new StartedCheckout(order.Id, null, mobile, total, order.Payment!.Provider);
    }

    private sealed record StartedCheckout(Guid? OrderId, CheckoutResultViewModel? Completed, string? Mobile,
        decimal Total, string? Provider, bool AttemptPreExisted = false);

    /// <summary>
    /// Applies every paid-order effect exactly once inside one serializable
    /// transaction: payment success, invoice, discount redemption, legacy
    /// category capacity and package entitlements. Notifications run after commit.
    /// </summary>
    private async Task<(bool ConfirmedNow, string OrderNumber, decimal Total, Guid BuyerId)> ConfirmOrderAsync(
        Guid orderId, string transactionRef, string? mobile, CancellationToken ct)
        => await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            var order = await _db.Orders.Include(o => o.Payment).Include(o => o.Invoice)
                    .Include(o => o.Items).Include(o => o.CategoryCapacities).Include(o => o.User)
                    .FirstOrDefaultAsync(o => o.Id == orderId, ct)
                ?? throw new NotFoundException("سفارش", orderId);
            var orderNumber = order.OrderNumber;
            var total = order.TotalToman;
            var buyerId = order.UserId;
            if (order.Payment is not null && order.Payment.Status == PaymentStatus.Succeeded)
                return (false, orderNumber, total, buyerId);
            if (order.Status != OrderStatus.Pending)
                return (false, orderNumber, total, buyerId);

            var now = DateTime.UtcNow;
            order.Payment ??= new Payment { Provider = "mock", Method = "card", AmountToman = order.TotalToman };
            order.Payment.Status = PaymentStatus.Succeeded;
            order.Payment.TransactionRef = transactionRef;
            order.Payment.PaidAt = now;
            order.Status = OrderStatus.Paid;
            order.Invoice ??= new Invoice
            {
                InvoiceNumber = await NextInvoiceNumberAsync(ct),
                Status = InvoiceStatus.Paid,
                IssuedAt = now,
                TotalToman = order.TotalToman,
                TaxToman = order.TaxToman
            };
            if (!string.IsNullOrWhiteSpace(order.DiscountCode))
            {
                var discount = await _db.DiscountCodes.FirstOrDefaultAsync(x => x.Code.ToUpper() == order.DiscountCode.ToUpper(), ct);
                if (discount is not null) discount.TimesRedeemed++;
            }
            foreach (var charge in order.CategoryCapacities)
            {
                var capacity = await _db.CategoryCapacities.FirstOrDefaultAsync(x => x.UserId == buyerId && x.CategoryId == charge.CategoryId, ct);
                if (capacity is null)
                {
                    capacity = new CategoryCapacity { UserId = buyerId, CategoryId = charge.CategoryId };
                    _db.CategoryCapacities.Add(capacity);
                }
                if (charge.ResultingCapacity > capacity.Seats)
                    capacity.Seats = charge.ResultingCapacity;
                // Even an existing capacity must be applied to newly purchased products by support.
                capacity.ActivationPending = true;
            }
            await ApplyPackageEntitlementsAsync(order, ct);

            // Clear exactly the cart rows this order snapshot consumed: legacy
            // rows were adopted into the buyer account at checkout start.
            var purchasedKeys = order.Items.Select(i => (i.ProductId, i.CloudMonths)).ToHashSet();
            var purchasedCartItems = await _db.CartItems.Where(c => c.UserId == buyerId).ToListAsync(ct);
            _db.CartItems.RemoveRange(purchasedCartItems
                .Where(c => purchasedKeys.Contains((c.ProductId, c.CloudMonths))));
            var resultingByCategory = order.CategoryCapacities
                .GroupBy(c => c.CategoryId).ToDictionary(g => g.Key, g => g.Max(c => c.ResultingCapacity));
            var purchasedUpgrades = await _db.CartCategoryUpgrades.Where(u => u.UserId == buyerId).ToListAsync(ct);
            _db.CartCategoryUpgrades.RemoveRange(purchasedUpgrades
                .Where(u => resultingByCategory.TryGetValue(u.CategoryId, out var resulting) && u.RequestedUsers <= resulting));

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await NotifyOrderConfirmedAsync(buyerId, orderNumber, total,
                mobile ?? SmsPhone.Normalize(order.User?.Phone), order.User?.FullName, ct);
            return (true, orderNumber, total, buyerId);
        });

    /// <summary>
    /// Writes package ownership from the pending order's linked cart selections.
    /// Called only inside a confirmation transaction; the linked rows are
    /// deleted afterwards so a selection can be consumed exactly once.
    /// </summary>
    private async Task ApplyPackageEntitlementsAsync(Order order, CancellationToken ct)
    {
        var selections = await _db.PackageCartSelections.Where(x => x.OrderId == order.Id).ToListAsync(ct);
        if (selections.Count == 0) return;

        foreach (var selection in selections)
        {
            var category = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == selection.CategoryId, ct);
            if (category is null) continue;

            var deliveryType = selection.DeliveryType == 2 ? PackageDeliveryType.Cloud : PackageDeliveryType.Local;
            var effectivePlatforms = selection.Platforms | PackageCart.DefaultPlatform(category, selection.DeliveryType);
            List<Guid> productIds;
            try { productIds = JsonSerializer.Deserialize<List<Guid>>(selection.ProductIdsJson) ?? new List<Guid>(); }
            catch (JsonException) { productIds = new List<Guid>(); }

            var resultingUsers = Math.Max(selection.Users, Math.Max(1, category.UsersIncluded));
            var resultingCompanies = Math.Max(selection.Companies, Math.Max(1, category.CompaniesIncluded));
            var entitlement = await _db.UserPackageEntitlements.Include(x => x.Products)
                .FirstOrDefaultAsync(x => x.UserId == order.UserId && x.CategoryId == selection.CategoryId
                    && x.DeliveryType == deliveryType, ct);
            if (entitlement is null)
            {
                entitlement = new UserPackageEntitlement
                {
                    UserId = order.UserId,
                    CategoryId = selection.CategoryId,
                    DeliveryType = deliveryType,
                    Platforms = effectivePlatforms,
                    Users = resultingUsers,
                    Companies = resultingCompanies,
                    Status = PackageEntitlementStatus.Active
                };
                _db.UserPackageEntitlements.Add(entitlement);
            }
            else
            {
                entitlement.Platforms |= effectivePlatforms;
                entitlement.Users = Math.Max(entitlement.Users, resultingUsers);
                entitlement.Companies = Math.Max(entitlement.Companies, resultingCompanies);
                if (entitlement.Status != PackageEntitlementStatus.ReviewRequired)
                    entitlement.Status = PackageEntitlementStatus.Active;
            }

            var owned = entitlement.Products.Select(p => p.ProductId).ToHashSet();
            foreach (var productId in productIds.Distinct())
            {
                if (productId == Guid.Empty || owned.Contains(productId)) continue;
                entitlement.Products.Add(new UserPackageEntitlementProduct { ProductId = productId });
            }
        }

        _db.PackageCartSelections.RemoveRange(selections);
    }

    private async Task MarkPaymentFailedAsync(Guid orderId, CancellationToken ct)
        => await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            var payment = await _db.Payments.Include(p => p.Order).ThenInclude(o => o.Items)
                .FirstOrDefaultAsync(p => p.OrderId == orderId, ct);
            if (payment is null || payment.Status != PaymentStatus.Pending || payment.Order is null) return;
            payment.Status = PaymentStatus.Failed;

            // Hand the reserved cart back: unlink package selections and return
            // guest-adopted legacy rows to the guest cart (signed-in rows are
            // already visible under the buyer account and stay untouched).
            var selections = await _db.PackageCartSelections.Where(x => x.OrderId == orderId).ToListAsync(ct);
            foreach (var selection in selections) selection.OrderId = null;
            var buyerId = payment.Order.UserId;
            var purchasedKeys = payment.Order.Items.Select(i => (i.ProductId, i.CloudMonths)).ToHashSet();
            var adopted = await _db.CartItems.Where(c => c.UserId == buyerId).ToListAsync(ct);
            foreach (var item in adopted.Where(c => purchasedKeys.Contains((c.ProductId, c.CloudMonths))
                && c.SessionKey != CartSession.ForUser(buyerId)))
                item.UserId = null;

            await _db.SaveChangesAsync(ct);
        });

    private async Task NotifyOrderConfirmedAsync(Guid buyerId, string orderNumber, decimal total, string? mobile, string? buyerName, CancellationToken ct)
    {
        await _notify.SendAsync(
            buyerId,
            "سفارشِ شما ثبت شد",
            $"سفارش {orderNumber} با موفقیت پرداخت شد و فاکتور آن صادر شد.",
            "success",
            "/dashboard/orders",
            ct: ct);
        await _notify.SendToRoleAsync(
            Role.Admin,
            "سفارشِ تازه ثبت شد",
            $"سفارش {orderNumber} به مبلغِ {total:N0} تومان ثبت شد.",
            "success",
            "/dashboard/admin/orders",
            ct: ct);
        if (!string.IsNullOrWhiteSpace(mobile))
            await _sms.NotifyOrderPlacedAsync(buyerId, mobile, buyerName, orderNumber, total, ct);
    }

    private async Task<OrderViewModel> LoadOrderResultAsync(Guid orderId, CancellationToken ct)
    {
        var order = await _db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.CategoryCapacities)
            .Include(o => o.Payment).Include(o => o.Invoice).Include(o => o.User)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct) ?? throw new NotFoundException("سفارش", orderId);
        return order.ToViewModel();
    }

    public async Task<string> HandlePaymentCallbackAsync(string? authority, string? status, CancellationToken ct)
    {
        var factory = _gatewayFactory;
        if (factory is null || !factory.IsConfigured || factory.ClientBaseUrl is null)
            throw new PaymentGatewayUnavailableException("پرداخت اینترنتی در دسترس نیست.");

        string ResultUrl(Guid? requestId, string value) => factory.ClientResultUrl(requestId, value);

        if (string.IsNullOrWhiteSpace(authority) || authority.Length > 128
            || authority.Any(c => !char.IsAsciiLetterOrDigit(c)))
            return ResultUrl(null, "invalid");

        var payment = await _db.Payments.AsNoTracking().Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.Authority == authority, ct);
        if (payment?.Order is null) return ResultUrl(null, "unknown");
        var requestId = payment.Order.RequestId;

        if (payment.Status == PaymentStatus.Succeeded
            && payment.Order.Status is OrderStatus.Paid or OrderStatus.Processing or OrderStatus.Completed)
            return ResultUrl(requestId, "success");
        if (payment.Order.Status != OrderStatus.Pending)
            return ResultUrl(requestId, "failed");

        if (!string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase))
        {
            await MarkPaymentFailedAsync(payment.OrderId, ct);
            return ResultUrl(requestId, "failed");
        }

        using var gateway = factory.Create();
        if (gateway is null) return ResultUrl(requestId, "unavailable");

        ZarinpalGateway.Verification verification;
        try
        {
            verification = await gateway.VerifyAsync(authority, payment.AmountToman, ct);
        }
        catch (ZarinpalRejectedException)
        {
            await MarkPaymentFailedAsync(payment.OrderId, ct);
            return ResultUrl(requestId, "failed");
        }
        catch (ZarinpalUnknownOutcomeException)
        {
            return ResultUrl(requestId, "unknown");
        }

        await ConfirmOrderAsync(payment.OrderId, verification.ReferenceId.ToString(), null, ct);
        return ResultUrl(requestId, "success");
    }

    public async Task<PagedViewModel<OrderViewModel>> ListMineAsync(Guid userId, ListQuery query,
        OrderStatus? status = null, CancellationToken ct = default)
    {
        var q = _db.Orders.AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.CategoryCapacities)
            .Include(o => o.Payment)
            .Include(o => o.Invoice)
            .Where(o => o.UserId == userId);

        if (status is not null) q = q.Where(o => o.Status == status);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(o => EF.Functions.Like(o.OrderNumber, $"%{s}%")
                          || EF.Functions.Like(o.BillingName ?? "", $"%{s}%"));
        }

        return await q.OrderByDescending(o => o.PlacedAt)
                      .ToPagedAsync(query, o => o.ToViewModel(), ct);
    }

    public async Task<OrderViewModel> GetAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var order = await _db.Orders.AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.CategoryCapacities)
            .Include(o => o.Payment)
            .Include(o => o.Invoice)
            .Include(o => o.User)
            .FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new NotFoundException("سفارش", id);

        if (!isAdmin && order.UserId != userId)
            throw new ForbiddenException("این سفارش به شما تعلق ندارد.");

        return order.ToViewModel();
    }

    public async Task<PagedViewModel<OrderViewModel>> AdminListAsync(ListQuery query, OrderStatus? status, CancellationToken ct = default)
    {
        var q = _db.Orders.AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.CategoryCapacities)
            .Include(o => o.Payment)
            .Include(o => o.Invoice)
            .Include(o => o.User)
            .AsQueryable();

        if (status is not null) q = q.Where(o => o.Status == status);

        if (query.Search is not null)
        {
            var s = query.Search;
            q = q.Where(o => EF.Functions.Like(o.OrderNumber, $"%{s}%")
                          || EF.Functions.Like(o.BillingEmail, $"%{s}%"));
        }

        q = q.OrderByDescending(o => o.PlacedAt);
        return await q.ToPagedAsync(query, o => o.ToViewModel(), ct);
    }

    public Task<OrderViewModel> UpdateStatusAsync(Guid id, OrderStatus status, CancellationToken ct = default)
        => _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            return await UpdateStatusTransactionalAsync(id, status, ct);
        });

    private async Task<OrderViewModel> UpdateStatusTransactionalAsync(Guid id, OrderStatus status, CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var order = await _db.Orders.Include(o => o.Items).Include(o => o.CategoryCapacities)
            .Include(o => o.Payment).Include(o => o.Invoice).Include(o => o.User)
            .FirstOrDefaultAsync(o => o.Id == id, ct) ?? throw new NotFoundException("سفارش", id);
        var previous = order.Status;
        if (previous == status) return order.ToViewModel();
        var allowed = previous switch {
            OrderStatus.Pending => status is OrderStatus.Paid or OrderStatus.Cancelled,
            OrderStatus.Paid => status is OrderStatus.Processing or OrderStatus.Completed or OrderStatus.Refunded,
            OrderStatus.Processing => status is OrderStatus.Completed or OrderStatus.Refunded,
            OrderStatus.Completed => status is OrderStatus.Refunded,
            _ => false
        };
        if (!allowed) throw new ConflictException("تغییر وضعیت مجاز نیست؛ سفارش پرداخت‌شده فقط پس از بازپرداخت قابل استرداد است.", "invalid_transition");

        if (previous == OrderStatus.Pending && status == OrderStatus.Paid)
        {
            if (order.CategoryCapacities.Count == 0)
                throw new ConflictException("این سفارش قدیمی باید قبل از پرداخت توسط پشتیبانی بررسی و دوباره ثبت شود.", "pending_order_review_required");
            var ids = order.CategoryCapacities.Select(x => x.CategoryId).ToArray();
            var categories = await _db.Categories.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
            if (categories.Count != ids.Length)
                throw new ConflictException("دستهٔ سفارش تغییر کرده است؛ سفارش را دوباره ثبت کنید.", "pending_order_changed");
            var requests = order.CategoryCapacities.Select(x => new CartCategoryUpgrade {
                CategoryId = x.CategoryId, Category = categories[x.CategoryId], RequestedUsers = x.ResultingCapacity }).ToList();
            var current = await CategoryCartQuote.BuildAsync(_db, Array.Empty<CartItem>(), order.UserId, ct, requests);
            if (current.Any(x => x.RequiresReview))
                throw new ConflictException("ظرفیت قبلی نیاز به بررسی پشتیبانی دارد.", "category_capacity_review_required");
            if (current.Any(c => {
                var old = order.CategoryCapacities.First(x => x.CategoryId == c.CategoryId);
                return c.IncludedUsers != old.IncludedUsers || c.PreviousCapacity != old.PreviousCapacity ||
                    c.ResultingCapacity != old.ResultingCapacity || c.AdditionalUsers != old.AdditionalUsers ||
                    c.PricePerUserToman != old.PricePerUserToman || c.AmountToman != old.AmountToman;
            })) throw new ConflictException("ظرفیت یا تعرفه تغییر کرده است؛ سفارش را لغو و با مبلغ جدید ثبت کنید.", "pending_order_changed");
            if (order.Payment is not null || order.Invoice is not null)
                throw new ConflictException("وضعیت پرداخت این سفارش نیاز به بررسی دارد.", "pending_order_review_required");
            if (order.DiscountCode is not null)
            {
                var discount = await _db.DiscountCodes.FirstOrDefaultAsync(x => x.Code.ToUpper() == order.DiscountCode.ToUpper(), ct);
                if (discount is null || !discount.IsActive || (discount.ExpiresAt is not null && discount.ExpiresAt < DateTime.UtcNow) ||
                    (discount.MaxRedemptions > 0 && discount.TimesRedeemed >= discount.MaxRedemptions))
                    throw new ConflictException("کد تخفیف دیگر معتبر نیست؛ سفارش را دوباره ثبت کنید.", "pending_discount_changed");
                discount.TimesRedeemed++;
            }
            foreach (var c in current)
            {
                var capacity = await _db.CategoryCapacities.FirstOrDefaultAsync(x => x.UserId == order.UserId && x.CategoryId == c.CategoryId, ct);
                if (capacity is null) { capacity = new CategoryCapacity { UserId = order.UserId, CategoryId = c.CategoryId }; _db.CategoryCapacities.Add(capacity); }
                capacity.Seats = Math.Max(capacity.Seats, c.ResultingCapacity);
                capacity.ActivationPending = true;
            }
            var now = DateTime.UtcNow;
            order.Payment = new Payment { Provider = "manual", Method = "manual", AmountToman = order.TotalToman,
                Status = PaymentStatus.Succeeded, PaidAt = now, TransactionRef = $"MANUAL-{Guid.NewGuid():N}" };
            order.Invoice = new Invoice { InvoiceNumber = await NextInvoiceNumberAsync(ct), Status = InvoiceStatus.Paid,
                IssuedAt = now, TotalToman = order.TotalToman, TaxToman = order.TaxToman };
        }
        if (status == OrderStatus.Refunded)
        {
            // This records a completed full refund only. It cannot move money at an external gateway.
            if (order.Payment is not null && order.Payment.Provider is not ("mock" or "manual"))
                throw new ConflictException("بازپرداخت درگاه باید ابتدا از مسیر تأییدشدهٔ همان درگاه انجام شود.", "refund_provider_unavailable");
            if (order.Payment is not null) order.Payment.Status = PaymentStatus.Refunded;
            if (order.Invoice is not null) order.Invoice.Status = InvoiceStatus.Void;
            var categoryIds = order.CategoryCapacities.Select(x => x.CategoryId).ToHashSet();
            var productIds = order.Items.Select(x => x.ProductId).ToArray();
            foreach (var catId in await _db.Products.Where(p => productIds.Contains(p.Id)).Select(p => p.CategoryId).Distinct().ToListAsync(ct))
                categoryIds.Add(catId);
            foreach (var catId in categoryIds)
            {
                var capacity = await _db.CategoryCapacities.FirstOrDefaultAsync(x => x.UserId == order.UserId && x.CategoryId == catId, ct);
                if (capacity is null) { capacity = new CategoryCapacity { UserId = order.UserId, CategoryId = catId, Seats = 0 }; _db.CategoryCapacities.Add(capacity); }
                capacity.ReviewRequired = true;
            }
        }
        if (previous == OrderStatus.Pending && status == OrderStatus.Cancelled)
        {
            // Release the cart reserved by this pending checkout.
            var selections = await _db.PackageCartSelections.Where(x => x.OrderId == order.Id).ToListAsync(ct);
            foreach (var selection in selections) selection.OrderId = null;
            var purchasedKeys = order.Items.Select(i => (i.ProductId, i.CloudMonths)).ToHashSet();
            var adopted = await _db.CartItems.Where(c => c.UserId == order.UserId).ToListAsync(ct);
            foreach (var item in adopted.Where(c => purchasedKeys.Contains((c.ProductId, c.CloudMonths))
                && c.SessionKey != CartSession.ForUser(order.UserId)))
                item.UserId = null;
            if (order.Payment?.Status == PaymentStatus.Pending)
            {
                order.Payment.Status = PaymentStatus.Failed;
                order.Payment.Authority = null;
            }
        }
        order.Status = status;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await _notify.SendAsync(order.UserId, "وضعیتِ سفارشِ شما تغییر کرد",
            $"سفارش {order.OrderNumber}: {RealtimeText.Order(status)}", RealtimeText.Tone(status), "/dashboard/orders", ct: ct);
        return order.ToViewModel();
    }

    public async Task<PagedViewModel<InvoiceViewModel>> InvoicesMineAsync(Guid userId, ListQuery query, CancellationToken ct = default)
    {
        var q = _db.Invoices.AsNoTracking()
            .Include(i => i.Order)
            .Where(i => i.Order!.UserId == userId)
            .OrderByDescending(i => i.IssuedAt);

        return await q.ToPagedAsync(query, i => i.ToViewModel(), ct);
    }

    public async Task<InvoiceViewModel> GetInvoiceAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var invoice = await _db.Invoices.AsNoTracking()
            .Include(i => i.Order).ThenInclude(o => o!.Items)
            .Include(i => i.Order).ThenInclude(o => o!.CategoryCapacities)
            .Include(i => i.Order).ThenInclude(o => o!.Payment)
            .Include(i => i.Order).ThenInclude(o => o!.User)
            .FirstOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new NotFoundException("فاکتور", id);

        if (!isAdmin && invoice.Order?.UserId != userId)
            throw new ForbiddenException("این فاکتور به شما تعلق ندارد.");

        return invoice.ToViewModel() with { Order = invoice.Order?.ToViewModel() };
    }

    /* ------------------------------ شماره‌گذاری ------------------------------ */

    /* ═══════════════════ ثبتِ سفارشِ دستی توسطِ مدیر ═══════════════════
       فروشِ تلفنی/حضوری/حواله: مدیر مشتری را انتخاب می‌کند، اقلام را می‌چیند و
       می‌گوید پرداخت انجام شده یا نه. مبالغ همان‌جا و از رویِ داده حساب
       می‌شوند؛ اگر مدیر مبلغِ توافقی بدهد، همان ملاک است. فاکتور فقط برایِ
       سفارشِ پرداخت‌شده صادر می‌شود و لایسنس — مثلِ مسیرِ سایت — ساخته
       نمی‌شود (کلیدها در سامانهٔ صدورِ جداگانه صادر می‌شوند).              */
    public Task<OrderViewModel> CreateManualAsync(ManualOrderInput input, Guid adminId, CancellationToken ct = default)
        => _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            return await CreateManualTransactionalAsync(input, adminId, ct);
        });

    private async Task<OrderViewModel> CreateManualTransactionalAsync(ManualOrderInput input, Guid adminId, CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var scope = Digest("manual:admin:" + adminId.ToString("N"));
        var payload = Digest(input);
        var existing = await ReplayAsync(input.RequestId, scope, payload, ct);
        if (existing is not null) return existing.ToViewModel();
        if (input.Items.Count == 0)
            throw new BadRequestException("سفارش باید دستِ‌کم یک قلم داشته باشد.", "no_items");

        if (input.Items.Count > 50)
            throw new BadRequestException("تعدادِ اقلامِ یک سفارش حداکثر ۵۰ است.", "too_many_items");

        var buyer = await _db.Users.FirstOrDefaultAsync(u => u.Id == input.UserId, ct)
            ?? throw new NotFoundException("مشتری", input.UserId);

        var settings = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var taxBps = settings?.TaxRateBps ?? 0;

        /* ---------------- اقلام: قیمتِ هر قلم ---------------- */
        var lines = new List<(Product Product, ManualOrderLineInput Input, decimal UnitPrice)>();

        foreach (var line in input.Items)
        {
            var product = await _db.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == line.ProductId, ct)
                ?? throw new NotFoundException("ماژول", line.ProductId);

            var category = product.Category ?? throw new BadRequestException("دستهٔ محصول پیدا نشد.", "category_missing");
            // Validate the requested configuration, then price product/addons at the
            // category's included seats. Additional seats are quoted once below.
            var selection = new ModuleSelection { ProductId = product.Id, Users = Math.Max(category.UsersIncluded, line.Users),
                ExtraCompanies = line.ExtraCompanies, IncludeAndroid = line.IncludeAndroid, IncludeIos = line.IncludeIos };
            _ = _pricing.Calculate(product, category, selection);
            selection.Users = Math.Max(1, category.UsersIncluded);
            var catalogPrice = _pricing.Calculate(product, category, selection).TotalToman;
            decimal unit;
            if (line.CloudMonths != 0)
            {
                if (!CloudPricing.IsValid(line.CloudMonths))
                    throw new BadRequestException("دورهٔ ابری نامعتبر است.", "cloud_period_invalid");
                if (!product.CloudEnabled)
                    throw new BusinessRuleException($"ماژول «{product.Name}» نسخهٔ ابری ندارد.", "cloud_not_available");
                catalogPrice = CloudPricing.UnitPrice(product, line.CloudMonths);
                if (catalogPrice <= 0 && line.UnitPriceToman is null)
                    throw new BusinessRuleException($"قیمت اشتراک ابری «{product.Name}» ثبت نشده است.", "cloud_price_missing");
            }
            // A negotiated price applies to the product line only, never the shared seats.
            unit = line.UnitPriceToman is { } manualPrice ? Math.Max(0, manualPrice) : catalogPrice;

            lines.Add((product, line, unit));
        }

        var capacitySelections = lines.Select(l => new CartItem {
            Product = l.Product, ProductId = l.Product.Id, Users = Math.Max(l.Product.Category!.UsersIncluded, l.Input.Users),
            PricingOrigin = CartPricingOrigin.CategoryShared }).ToList();
        var capacityCharges = await CategoryCartQuote.BuildAsync(_db, capacitySelections, buyer.Id, ct);
        if (capacityCharges.Any(x => x.RequiresReview))
            throw new BusinessRuleException("ظرفیت خریدهای قبلی این دسته باید توسط پشتیبانی بررسی شود.", "category_capacity_review_required");

        /* ---------------- تخفیفِ کمپین (مناسبت) ----------------
           فقط رویِ اقلامی که قیمتشان از کاتالوگ آمده؛ مبلغِ توافقیِ مدیر
           (UnitPriceToman) عمداً تخفیف نمی‌خورد — آن خودش تخفیف است. */
        var campaignRefs = lines
            .Where(l => l.Input.UnitPriceToman is null)
            .Select(l => new CampaignProductRef(
                l.Product.Id, l.Product.CategoryId, l.UnitPrice,
                string.Equals(l.Product.Category?.Slug, "bundles", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var campaignQuotes = await _campaigns.QuoteManyAsync(campaignRefs, ct);

        CampaignQuote QuoteOf(Product product, ManualOrderLineInput line, decimal baseUnit)
            => line.UnitPriceToman is null
               && campaignQuotes.TryGetValue(product.Id, out var q) && q.HasDiscount
                ? q
                : CampaignQuote.None(baseUnit);

        var subtotal = lines.Sum(l => l.UnitPrice * Math.Clamp(l.Input.Quantity, 1, 99)) + capacityCharges.Sum(x => x.AmountToman);
        var campaignDiscount = lines
            .Sum(l => QuoteOf(l.Product, l.Input, l.UnitPrice).DiscountPerUnitToman * Math.Clamp(l.Input.Quantity, 1, 99));
        var afterCampaign = subtotal - campaignDiscount;

        /* ---------------- تخفیفِ کد ---------------- */
        DiscountCode? discount = null;
        if (!string.IsNullOrWhiteSpace(input.DiscountCode))
        {
            var code = input.DiscountCode.Trim().ToUpperInvariant();
            discount = await _db.DiscountCodes.FirstOrDefaultAsync(d => d.Code.ToUpper() == code, ct)
                ?? throw new BusinessRuleException("کدِ تخفیف معتبر نیست.", "discount_not_found");

            if (!discount.IsActive)
                throw new BusinessRuleException("کدِ تخفیف غیرفعال است.", "discount_inactive");
            if (discount.ExpiresAt is not null && discount.ExpiresAt < DateTime.UtcNow)
                throw new BusinessRuleException("کدِ تخفیف منقضی شده است.", "discount_expired");
            if (discount.MaxRedemptions > 0 && discount.TimesRedeemed >= discount.MaxRedemptions)
                throw new BusinessRuleException("ظرفیتِ کدِ تخفیف پر شده است.", "discount_exhausted");
        }

        var discountToman = discount is null ? 0m : Money.Round(afterCampaign * (discount.PercentOff / 100m));

        /* هزینهٔ نصب: در سفارشِ دستی هم همان قاعده — یک‌بار، اگر روشن باشد و
           ردیفی لوکال (غیرِابری) در فاکتور باشد. */
        var installationFee = CloudPricing.InstallationFee(settings, lines.Any(l => l.Input.CloudMonths == 0));

        var tax = Money.Round((afterCampaign - discountToman + installationFee) * (taxBps / 10_000m));
        var total = afterCampaign - discountToman + installationFee + tax;

        try
        {
            var now = DateTime.UtcNow;
            var paidAt = (input.PaidAt ?? now).ToUniversalTime();

            var order = new Order
            {
                OrderNumber = await NextOrderNumberAsync(ct),
                RequestId = input.RequestId, RequestScopeHash = scope, RequestPayloadHash = payload,
                UserId = buyer.Id,
                Status = input.MarkPaid ? OrderStatus.Paid : OrderStatus.Pending,
                SubtotalToman = subtotal,
                CampaignDiscountToman = campaignDiscount,
                DiscountToman = discountToman,
                TaxToman = tax,
                TotalToman = total,
                InstallationFeeToman = installationFee,
                Currency = "IRT",
                DiscountCode = discount?.Code,
                PlacedAt = now,
                AccountType = buyer.AccountType,
                BillingName = string.IsNullOrWhiteSpace(input.BillingName) ? buyer.FullName : input.BillingName.Trim(),
                BillingCompany = string.IsNullOrWhiteSpace(input.BillingCompany) ? buyer.Company : input.BillingCompany.Trim(),
                BillingEmail = string.IsNullOrWhiteSpace(input.BillingEmail) ? buyer.Email ?? "" : input.BillingEmail.Trim(),
                BillingCountry = buyer.Country,
                Notes = string.IsNullOrWhiteSpace(input.Notes)
                    ? $"ثبتِ دستی توسطِ مدیر ({adminId})."
                    : $"{input.Notes.Trim()}\n— ثبتِ دستی توسطِ مدیر ({adminId})."
            };

            foreach (var line in lines)
            {
                var qty = Math.Clamp(line.Input.Quantity, 1, 99);
                var quote = QuoteOf(line.Product, line.Input, line.UnitPrice);

                order.Items.Add(new OrderItem
                {
                    ProductId = line.Product.Id,
                    ProductName = line.Product.Name,
                    BillingType = line.Input.CloudMonths == 12 ? BillingType.Annual : BillingType.OneTime,
                    UnitPriceToman = quote.UnitPriceToman,
                    Quantity = qty,
                    LineTotalToman = quote.UnitPriceToman * qty,
                    Users = capacityCharges.First(x => x.CategoryId == line.Product.CategoryId).ResultingCapacity,
                    CloudMonths = line.Input.CloudMonths,
                    ExtraCompanies = line.Input.ExtraCompanies,
                    IncludeAndroid = line.Input.IncludeAndroid,
                    IncludeIos = line.Input.IncludeIos,
                    UnitPriceBeforeDiscountToman = line.UnitPrice,
                    DiscountPercent = quote.PercentOff,
                    DiscountToman = quote.DiscountPerUnitToman * qty,
                    CampaignTitle = quote.Title,
                    CampaignId = quote.CampaignId
                });
            }

            foreach (var charge in capacityCharges)
            {
                order.CategoryCapacities.Add(new OrderCategoryCapacity {
                    CategoryId = charge.CategoryId, CategoryName = charge.CategoryName,
                    IncludedUsers = charge.IncludedUsers, PreviousCapacity = charge.PreviousCapacity,
                    ResultingCapacity = charge.ResultingCapacity, AdditionalUsers = charge.AdditionalUsers,
                    PricePerUserToman = charge.PricePerUserToman, AmountToman = charge.AmountToman });
                if (input.MarkPaid)
                {
                    var capacity = await _db.CategoryCapacities.FirstOrDefaultAsync(x => x.UserId == buyer.Id && x.CategoryId == charge.CategoryId, ct);
                    if (capacity is null) { capacity = new CategoryCapacity { UserId = buyer.Id, CategoryId = charge.CategoryId }; _db.CategoryCapacities.Add(capacity); }
                    capacity.Seats = Math.Max(capacity.Seats, charge.ResultingCapacity);
                    capacity.ActivationPending = true;
                }
            }

            if (input.MarkPaid)
            {
                order.Payment = new Payment
                {
                    Provider = "manual",
                    Method = string.IsNullOrWhiteSpace(input.PaymentMethod) ? "manual" : input.PaymentMethod,
                    AmountToman = total,
                    Status = PaymentStatus.Succeeded,
                    TransactionRef = string.IsNullOrWhiteSpace(input.TransactionRef)
                        ? $"MANUAL-{paidAt:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..30]
                        : input.TransactionRef.Trim(),
                    PaidAt = paidAt
                };

                order.Invoice = new Invoice
                {
                    InvoiceNumber = await NextInvoiceNumberAsync(ct),
                    Status = InvoiceStatus.Paid,
                    IssuedAt = paidAt,
                    TotalToman = total,
                    TaxToman = tax
                };

                if (discount is not null) discount.TimesRedeemed += 1;
            }

            _db.Orders.Add(order);

            _db.Notifications.Add(new Notification
            {
                UserId = buyer.Id,
                Title = input.MarkPaid ? "سفارشِ شما ثبت شد" : "سفارشِ جدید در انتظارِ پرداخت",
                Body = input.MarkPaid
                    ? $"سفارش {order.OrderNumber} توسطِ پشتیبانی ثبت و فاکتور آن صادر شد."
                    : $"سفارش {order.OrderNumber} توسطِ پشتیبانی ثبت شد و در انتظارِ پرداخت است.",
                Kind = input.MarkPaid ? "success" : "info",
                Link = "/dashboard/orders"
            });

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await _db.Entry(order).Reference(o => o.User).LoadAsync(ct);
            // The order is already committed; SMS failures must not undo it.
            await _sms.NotifyOrderPlacedAsync(buyer.Id, buyer.Phone, buyer.FullName,
                order.OrderNumber, order.TotalToman, ct);
            return order.ToViewModel();
        }
        catch
        {
            // Disposal rolls back only an uncommitted transaction. A retry with the
            // same request key retrieves a transaction that already committed.
            throw;
        }
    }

    private async Task<string> NextOrderNumberAsync(CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        var count = await _db.Orders.CountAsync(ct) + 1;

        for (var i = 0; i < 1000; i++)
        {
            var candidate = $"NW-{year}-{count + i:D4}";
            if (!await _db.Orders.AnyAsync(o => o.OrderNumber == candidate, ct)) return candidate;
        }

        return $"NW-{year}-{Guid.NewGuid():N}"[..16];
    }

    private async Task<string> NextInvoiceNumberAsync(CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        var count = await _db.Invoices.CountAsync(ct) + 1;

        for (var i = 0; i < 1000; i++)
        {
            var candidate = $"INV-{year}-{count + i:D4}";
            if (!await _db.Invoices.AnyAsync(x => x.InvoiceNumber == candidate, ct)) return candidate;
        }

        return $"INV-{year}-{Guid.NewGuid():N}"[..16];
    }

}

/// <summary>سازندهٔ کلیدِ لایسنس به شکلِ <c>XXXX-XXXX-XXXX-XXXX</c>.</summary>
internal static class LicenseKeyGenerator
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // بدونِ I/O/0/1 برایِ خوانایی

    public static string New()
    {
        var chars = new char[19];
        var pos = 0;
        for (var group = 0; group < 4; group++)
        {
            for (var i = 0; i < 4; i++)
                chars[pos++] = Alphabet[Random.Shared.Next(Alphabet.Length)];
            if (group < 3) chars[pos++] = '-';
        }
        return new string(chars);
    }

}
