using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Northwind.Core.Services.Admin;
using Northwind.Core.Services.Identity;
using Northwind.Core.Services.Security;
using Northwind.Core.Models.Account;
using Northwind.Core.Models.Common;
using Northwind.Core.Models.Content;
using Northwind.Api.Storage;
using Northwind.Core.Services.Common;

namespace Northwind.Api.Controllers;

/* ============================ احراز هویت ============================ */

[ApiController]
[Route("api/v1/auth")]
[Tags("احراز هویت")]
public sealed class AuthController : ControllerBase
{
    private readonly IAccountService _accounts;

    public AuthController(IAccountService accounts) => _accounts = accounts;

    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResultViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResultViewModel>> Register([FromBody] RegisterInput input, CancellationToken ct)
    {
        var result = await _accounts.RegisterAsync(input, ct);
        return Created($"/api/v1/account/me", result);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResultViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status422UnprocessableEntity)]
    public Task<AuthResultViewModel> Login([FromBody] LoginInput input, CancellationToken ct)
        => _accounts.LoginAsync(input, ct);
}

/* ============================== حساب من ============================== */

[ApiController]
[Route("api/v1/account")]
[Tags("حساب کاربری")]
[Authorize]
public sealed class AccountController : ControllerBase
{
    private readonly IAccountService _accounts;
    private readonly ICurrentUser _current;
    private readonly IFileStorage _storage;

    public AccountController(IAccountService accounts, ICurrentUser current, IFileStorage storage)
    {
        _accounts = accounts;
        _current = current;
        _storage = storage;
    }

    [HttpGet("me")]
    public Task<UserViewModel> Me(CancellationToken ct)
        => _accounts.MeAsync(_current.RequireId(), ct);

    [HttpPut("me")]
    public Task<UserViewModel> UpdateProfile([FromBody] UpdateProfileInput input, CancellationToken ct)
        => _accounts.UpdateProfileAsync(_current.RequireId(), input, ct);

    /* ------------------------- تصویرِ پروفایل -------------------------
       همان مسیری که مدیر برایِ تصویرِ محصول دارد، این‌جا برایِ خودِ کاربر
       باز است: هر کسی فقط تصویرِ حسابِ خودش را عوض می‌کند. فایل در
       wwwroot/files می‌نشیند و نشانی‌اش رویِ همان کاربر ذخیره می‌شود.  */

    /// <summary>بارگذاریِ تصویرِ پروفایل — تصویرِ قبلی از دیسک پاک می‌شود.</summary>
    [HttpPost("avatar")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<UserViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status400BadRequest)]
    public async Task<UserViewModel> UploadAvatar(IFormFile? file, CancellationToken ct)
    {
        var userId = _current.RequireId();

        if (file is null || file.Length == 0)
            throw new BadRequestException("تصویری انتخاب نشده است؛ یک تصویر انتخاب و دوباره تلاش کنید.",
                "file_missing");

        var previous = await _accounts.MeAsync(userId, ct);

        await using var stream = file.OpenReadStream();
        var saved = await _storage.SaveAsync(stream, file.FileName, file.ContentType, file.Length, ct);

        var updated = await _accounts.SetAvatarAsync(userId, saved.Url, ct);

        // تصویرِ قبلی دیگر به کاری نمی‌آید.
        _storage.TryDelete(previous.AvatarUrl);

        return updated;
    }

    /// <summary>حذفِ تصویرِ پروفایل — از این پس حروفِ اولِ نام نشان داده می‌شود.</summary>
    [HttpDelete("avatar")]
    [ProducesResponseType<UserViewModel>(StatusCodes.Status200OK)]
    public async Task<UserViewModel> RemoveAvatar(CancellationToken ct)
    {
        var userId = _current.RequireId();
        var previous = await _accounts.MeAsync(userId, ct);

        var updated = await _accounts.SetAvatarAsync(userId, null, ct);
        _storage.TryDelete(previous.AvatarUrl);

        return updated;
    }

    [HttpPost("password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordInput input, CancellationToken ct)
    {
        await _accounts.ChangePasswordAsync(_current.RequireId(), input, ct);
        return NoContent();
    }

    /// <summary>خلاصهٔ پورتالِ مشتری — همهٔ کارت‌هایِ داشبورد در یک درخواست.</summary>
    [HttpGet("overview")]
    public Task<CustomerOverviewViewModel> Overview(CancellationToken ct)
        => _accounts.OverviewAsync(_current.RequireId(), ct);
}

/* ============================== پنلِ مدیر ============================== */

[ApiController]
[Route("api/v1/admin")]
[Tags("مدیریت")]
[Authorize(Roles = "Admin")]
public sealed class AdminController : ControllerBase
{
    private readonly IAdminService _admin;
    private readonly IAccountService _accounts;

    public AdminController(IAdminService admin, IAccountService accounts)
    {
        _admin = admin;
        _accounts = accounts;
    }

    /// <summary>شاخص‌ها، درآمدِ ۱۲ ماه، پرفروش‌ها و آخرین رویدادها.</summary>
    [HttpGet("overview")]
    public Task<AdminOverviewViewModel> Overview(CancellationToken ct)
        => _admin.OverviewAsync(ct);

    [HttpGet("customers")]
    public Task<PagedViewModel<CustomerViewModel>> Customers([FromQuery] ListQuery query, CancellationToken ct)
        => _accounts.ListCustomersAsync(query, ct);

    [HttpPut("customers/{id:guid}")]
    [ProducesResponseType<CustomerViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status409Conflict)]
    public Task<CustomerViewModel> UpdateCustomer(Guid id, [FromBody] UpdateCustomerInput input, CancellationToken ct)
        => _accounts.UpdateCustomerAsync(id, input, ct);
}
