using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Northwind.Core.Services.Commerce;
using Northwind.Core.Services.Security;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Common;
using Northwind.Data.Enums;

namespace Northwind.Api.Controllers;

/* ================================ سبد ================================ */

[ApiController]
[Route("api/v1/cart")]
[Tags("سبد خرید")]
public sealed class CartController : ControllerBase
{
    private readonly ICartService _cart;
    private readonly ICurrentUser _current;
    private readonly Northwind.Data.Persistence.NorthwindDbContext _db;

    public CartController(ICartService cart, ICurrentUser current, Northwind.Data.Persistence.NorthwindDbContext db)
    {
        _cart = cart;
        _current = current;
        _db = db;
    }

    /// <summary>
    /// سبدِ خودِ خریدار. کاربرِ واردشده ← از توکن؛ مهمان ← کلیدِ نشستِ خودش.
    /// نقش هیچ امتیازی نمی‌دهد: مدیر هم فقط سبدِ خودش را می‌بیند.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<CartViewModel> Get([FromQuery] string? sessionKey, [FromQuery] string? discountCode, CancellationToken ct)
        => _cart.GetAsync(sessionKey, _current.Id, discountCode, ct);

    [HttpPost("items")]
    [AllowAnonymous]
    [ProducesResponseType<CartViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status404NotFound)]
    public Task<CartViewModel> Add([FromBody] AddToCartInput input, CancellationToken ct)
        => _cart.AddAsync(input, _current.Id, ct);

    [HttpPut("items/{itemId:guid}")]
    [AllowAnonymous]
    public Task<CartViewModel> UpdateQuantity(Guid itemId, [FromBody] UpdateCartItemInput input,
        [FromQuery] string? sessionKey, [FromQuery] string? discountCode, CancellationToken ct)
        => _cart.UpdateQuantityAsync(sessionKey, _current.Id, itemId, input.Quantity, discountCode, ct);

    /// <summary>
    /// ویرایشِ پیکربندیِ یک ردیف: تعدادِ کاربر، شرکتِ اضافه و نسخهٔ موبایل.
    /// پاسخ، سبدِ کاملِ تازه‌قیمت‌گذاری‌شده است تا جمع‌ها همان لحظه درست شوند.
    /// </summary>
    [HttpPut("items/{itemId:guid}/configuration")]
    [AllowAnonymous]
    [ProducesResponseType<CartViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status404NotFound)]
    public Task<CartViewModel> UpdateConfiguration(Guid itemId, [FromBody] CartLineConfigInput input,
        [FromQuery] string? sessionKey, [FromQuery] string? discountCode, CancellationToken ct)
        => _cart.UpdateLineConfigurationAsync(sessionKey, _current.Id, itemId, input, discountCode, ct);

    [HttpPut("packages/{categoryId:guid}")]
    [AllowAnonymous]
    public async Task<CartViewModel> SetPackage(Guid categoryId, [FromBody] PackageCartSelectionInput input, CancellationToken ct)
    {
        await PackageCart.SaveAsync(_db, categoryId, input, _current.Id, ct);
        return await _cart.GetAsync(input.SessionKey, _current.Id, ct: ct);
    }

    [HttpDelete("packages/{id:guid}")]
    [AllowAnonymous]
    public async Task<CartViewModel> RemovePackage(Guid id, [FromQuery] string? sessionKey, CancellationToken ct)
    {
        await PackageCart.RemoveAsync(_db, id, sessionKey, _current.Id, ct);
        return await _cart.GetAsync(sessionKey, _current.Id, ct: ct);
    }

    [HttpDelete("items/{itemId:guid}")]
    [AllowAnonymous]
    public async Task<CartViewModel> Remove(Guid itemId, [FromQuery] string? sessionKey, CancellationToken ct)
    {
        var cart = await _cart.RemoveAsync(sessionKey, _current.Id, itemId, ct);
        return cart;
    }

    [HttpDelete]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Clear([FromQuery] string? sessionKey, CancellationToken ct)
    {
        await _cart.ClearAsync(sessionKey, _current.Id, ct);
        return NoContent();
    }

    /// <summary>پیش‌نمایشِ کدِ تخفیف رویِ سبد، بدونِ تغییرِ سبد.</summary>
    [HttpPost("discount")]
    [AllowAnonymous]
    [ProducesResponseType<CartViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CartViewModel> ApplyDiscount([FromBody] ApplyDiscountInput input, CancellationToken ct)
        => _cart.PreviewDiscountAsync(input.SessionKey, _current.Id, input.Code, ct);
}

/* ============================== سفارش‌ها ============================== */

[ApiController]
[Route("api/v1")]
[Tags("سفارش‌ها")]
[Authorize]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderService _orders;
    private readonly ICurrentUser _current;

    public OrdersController(IOrderService orders, ICurrentUser current)
    {
        _orders = orders;
        _current = current;
    }

    /// <summary>
    /// تسویه: سفارشِ درانتظار + پرداختِ ذخیره‌شده ساخته می‌شود؛ در حالت واقعی
    /// پاسخ RedirectUri درگاه را دارد و صدورِ نهایی پس از تأییدِ سرور-به-سرور
    /// در callback انجام می‌شود. بدونِ پیکربندیِ درگاه ۵۰۳ برمی‌گردد.
    /// </summary>
    [HttpPost("checkout")]
    [AllowAnonymous]
    [ProducesResponseType<CheckoutResultViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CheckoutResultViewModel>> Checkout([FromBody] CheckoutInput input, CancellationToken ct)
    {
        var result = await _orders.CheckoutAsync(input, _current.Id, ct);
        return Created($"/api/v1/orders/{result.Order.Id}", result);
    }

    /// <summary>
    /// برگشت از درگاه: فقط Authority و مبلغِ ذخیره‌شدهٔ سرور ملاک است؛ نتیجهٔ
    /// مرورگر هرگز پرداخت محسوب نمی‌شود. پس از تأیید، کاربر به صفحهٔ نتیجهٔ
    /// فروشگاه (ClientBaseUrl/checkout/result) هدایت می‌شود.
    /// </summary>
    [HttpGet("checkout/callback")]
    [AllowAnonymous]
    public async Task<IActionResult> PaymentCallback([FromQuery] string? authority, [FromQuery] string? status, CancellationToken ct)
    {
        var url = await _orders.HandlePaymentCallbackAsync(authority, status, ct);
        return Redirect(url);
    }

    [HttpPost("checkout/recover")]
    [AllowAnonymous]
    public Task<CheckoutRecoveryView> RecoverCheckout([FromBody] CheckoutRecoveryInput input, CancellationToken ct)
        => _orders.RecoverCheckoutAsync(input, _current.Id, ct);

    [HttpPost("admin/orders/recover")]
    [Authorize(Roles = "Admin")]
    public async Task<object> RecoverManual([FromBody] CheckoutRecoveryInput input, CancellationToken ct)
        => new { Order = await _orders.RecoverManualAsync(input.RequestId, _current.RequireId(), ct) };

    [HttpGet("orders")]
    public Task<PagedViewModel<OrderViewModel>> Mine(
        [FromQuery] ListQuery query, [FromQuery] OrderStatus? status, CancellationToken ct)
        => _orders.ListMineAsync(_current.RequireId(), query, status, ct);

    [HttpGet("orders/{id:guid}")]
    [ProducesResponseType<OrderViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status403Forbidden)]
    public Task<OrderViewModel> Get(Guid id, CancellationToken ct)
        => _orders.GetAsync(id, _current.Id ?? Guid.Empty, _current.IsAdmin, ct);

    [HttpGet("invoices")]
    public Task<PagedViewModel<InvoiceViewModel>> Invoices([FromQuery] ListQuery query, CancellationToken ct)
        => _orders.InvoicesMineAsync(_current.RequireId(), query, ct);

    [HttpGet("invoices/{id:guid}")]
    public Task<InvoiceViewModel> Invoice(Guid id, CancellationToken ct)
        => _orders.GetInvoiceAsync(id, _current.Id ?? Guid.Empty, _current.IsAdmin, ct);

    /* ------------------------------ مدیریت ------------------------------ */

    [HttpGet("admin/orders")]
    [Authorize(Roles = "Admin")]
    public Task<PagedViewModel<OrderViewModel>> All([FromQuery] ListQuery query, [FromQuery] OrderStatus? status, CancellationToken ct)
        => _orders.AdminListAsync(query, status, ct);

    /// <summary>
    /// ثبتِ سفارشِ دستی: فروشِ تلفنی/حضوری/حواله. مدیر مشتریِ موجود را انتخاب
    /// می‌کند، اقلام را می‌چیند و می‌گوید پرداخت شده یا نه.
    /// </summary>
    [HttpPost("admin/orders")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<OrderViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderViewModel>> CreateManual(
        [FromBody] ManualOrderInput input, CancellationToken ct)
    {
        var order = await _orders.CreateManualAsync(input, _current.RequireId(), ct);
        return Created($"/api/v1/orders/{order.Id}", order);
    }

    [HttpPatch("admin/orders/{id:guid}/status")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<OrderViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status409Conflict)]
    public Task<OrderViewModel> SetStatus(Guid id, [FromBody] UpdateOrderStatusInput input, CancellationToken ct)
        => _orders.UpdateStatusAsync(id, input.Status, ct);
}

/* =============================== لایسنس =============================== */

[ApiController]
[Route("api/v1/licenses")]
[Tags("لایسنس‌ها")]
[Authorize]
public sealed class LicensesController : ControllerBase
{
    private readonly ILicenseService _licenses;
    private readonly ICurrentUser _current;

    public LicensesController(ILicenseService licenses, ICurrentUser current)
    {
        _licenses = licenses;
        _current = current;
    }

    [HttpGet]
    public Task<PagedViewModel<LicenseViewModel>> Mine(
        [FromQuery] ListQuery query, [FromQuery] LicenseStatus? status, CancellationToken ct)
        => _licenses.ListMineAsync(_current.RequireId(), query, status, ct);

    [HttpGet("{id:guid}")]
    public Task<LicenseViewModel> Get(Guid id, CancellationToken ct)
        => _licenses.GetAsync(id, _current.Id ?? Guid.Empty, _current.IsAdmin, ct);

    /// <summary>فعال‌سازیِ یک نشست — ظرفیتِ لایسنس را مصرف می‌کند.</summary>
    [HttpPost("{id:guid}/action")]
    [ProducesResponseType<LicenseViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status422UnprocessableEntity)]
    public Task<LicenseViewModel> Action(Guid id, [FromBody] LicenseActionInput input, CancellationToken ct)
        => _licenses.ActionAsync(id, input, _current.Id ?? Guid.Empty, _current.IsAdmin, ct);

    /* ------------------------------ مدیریت ------------------------------ */

    [HttpGet("/api/v1/admin/licenses")]
    [Authorize(Roles = "Admin")]
    public Task<PagedViewModel<LicenseViewModel>> All([FromQuery] ListQuery query, [FromQuery] LicenseStatus? status, CancellationToken ct)
        => _licenses.AdminListAsync(query, status, ct);

    /* صدورِ دستیِ لایسنس برداشته شد: کلید فقط از مسیرِ خرید (تسویه‌حساب)
       ساخته می‌شود و مدیر از پنل کلید جدید صادر نمی‌کند.                     */
}

/* ============================== دریافت‌ها ============================== */

/// <summary>
/// دانلودِ مستقیم — **از دورِ ۱۷ بسته است**.
///
/// <para>
/// سیاستِ فروش این است: مشتری ماژول را می‌خرد و تیمِ پشتیبانی نرم‌افزار را
/// حضوری یا آنلاین رویِ سیستمش نصب و راه‌اندازی می‌کند. پس هیچ فایلی از سایت
/// به مشتری تحویل داده نمی‌شود و مسیرِ دانلود صریحاً ۴۰۳ می‌دهد تا هیچ کلاینتِ
/// قدیمی یا اسکریپتی نتواند از آن رد شود. جایِ آن: <c>/api/v1/installations</c>.
/// </para>
/// </summary>
[ApiController]
[Route("api/v1/downloads")]
[Tags("دریافت‌ها")]
public sealed class DownloadsController : ControllerBase
{
    /// <summary>پیامِ یکسانِ «دانلود بسته است».</summary>
    internal const string DisabledMessage =
        "دانلودِ مستقیم غیرفعال است. نصب و راه‌اندازی توسطِ تیمِ پشتیبانی انجام می‌شود؛ " +
        "از بخشِ «نصب و راه‌اندازی» در پورتال، درخواستِ خود را ثبت کنید.";

    /// <summary>فهرستِ فایل‌ها هم دیگر به مشتری داده نمی‌شود.</summary>
    [HttpGet("available")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult Available()
        => StatusCode(StatusCodes.Status403Forbidden,
            new { code = "downloads_disabled", message = DisabledMessage });

    /// <summary>تاریخچهٔ دریافت‌ها — دیگر رکوردی ثبت نمی‌شود، پس خالی است.</summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult History()
        => StatusCode(StatusCodes.Status403Forbidden,
            new { code = "downloads_disabled", message = DisabledMessage });

    /// <summary>ثبتِ دریافتِ فایل — بسته است.</summary>
    [HttpPost]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult Record()
        => StatusCode(StatusCodes.Status403Forbidden,
            new { code = "downloads_disabled", message = DisabledMessage });
}

/* ============================== کدِ تخفیف ============================== */

[ApiController]
[Route("api/v1")]
[Tags("تخفیف")]
public sealed class DiscountCodesController : ControllerBase
{
    private readonly IDiscountService _discounts;

    public DiscountCodesController(IDiscountService discounts) => _discounts = discounts;

    /// <summary>بررسیِ کد و برگرداندنِ مبلغِ تخفیف.</summary>
    [HttpPost("discounts/validate")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<object>> Validate([FromBody] ApplyDiscountInput input, [FromQuery] decimal subtotal = 0, CancellationToken ct = default)
    {
        var (code, percent, amount) = await _discounts.ValidateAsync(input.Code, subtotal, ct);
        return Ok(new { code, percentOff = percent, discountToman = amount });
    }

    [HttpGet("admin/discounts")]
    [Authorize(Roles = "Admin")]
    public Task<PagedViewModel<DiscountCodeViewModel>> List([FromQuery] ListQuery query, CancellationToken ct)
        => _discounts.ListAsync(query, ct);

    [HttpPost("admin/discounts")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<DiscountCodeViewModel>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DiscountCodeViewModel>> Create([FromBody] DiscountCodeInput input, CancellationToken ct)
    {
        var created = await _discounts.CreateAsync(input, ct);
        return Created($"/api/v1/admin/discounts/{created.Id}", created);
    }

    [HttpPut("admin/discounts/{id:guid}")]
    [Authorize(Roles = "Admin")]
    public Task<DiscountCodeViewModel> Update(Guid id, [FromBody] DiscountCodeInput input, CancellationToken ct)
        => _discounts.UpdateAsync(id, input, ct);

    [HttpDelete("admin/discounts/{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _discounts.DeleteAsync(id, ct);
        return NoContent();
    }
}
