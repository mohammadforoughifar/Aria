using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Northwind.Core.Services.Admin;
using Northwind.Core.Services.Content;
using Northwind.Core.Services.Identity;
using Northwind.Core.Services.Security;
using Northwind.Core.Models.Account;
using Northwind.Core.Models.Common;
using Northwind.Core.Models.Content;
using Northwind.Api.Storage;
using Northwind.Core.Services.Common;
using Northwind.Data.Enums;

namespace Northwind.Api.Controllers;

/* ============================ احراز هویت ============================ */

[ApiController]
[Route("api/v1/auth")]
[Tags("احراز هویت")]
public sealed class AuthController : ControllerBase
{
    private readonly IAccountService _accounts;
    private readonly MobileRegistrationService _mobile;
    private readonly IConfiguration _configuration;

    public AuthController(IAccountService accounts, MobileRegistrationService mobile, IConfiguration configuration)
    { _accounts = accounts; _mobile = mobile; _configuration = configuration; }

    [HttpPost("mobile/request")]
    [AllowAnonymous]
    public Task<MobileCodeRequestResult> RequestMobileCode([FromBody] MobileCodeRequestInput input, CancellationToken ct)
        => _mobile.RequestAsync(input.Phone, ct);

    [HttpPost("mobile/verify")]
    [AllowAnonymous]
    public Task<AuthResultViewModel> VerifyMobileCode([FromBody] MobileCodeVerifyInput input, CancellationToken ct)
        => _mobile.VerifyAsync(input.Phone, input.Code, ct);

    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResultViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status409Conflict)]
    public ActionResult<AuthResultViewModel> Register([FromBody] RegisterInput input, CancellationToken ct)
        => throw new BadRequestException("ثبت‌نام از طریق تأیید شماره موبایل انجام می‌شود.", "mobile_verification_required");

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResultViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status429TooManyRequests)]
    public Task<AuthResultViewModel> Login([FromBody] LoginInput input, CancellationToken ct)
        => _accounts.LoginAsync(input, ct);

    /* ساخت اولین ادمین روی پایگاه‌دادهٔ بدون مدیر (فاز ۶) — وقتی ادمینی هست، سرویس رد می‌کند. */
    [HttpGet("setup-status")]
    [AllowAnonymous]
    public Task<SetupStatusViewModel> SetupStatus(CancellationToken ct)
        => _accounts.SetupStatusAsync(_configuration["Auth:SetupToken"], ct);

    [HttpPost("setup-first-admin")]
    [AllowAnonymous]
    public Task<AuthResultViewModel> SetupFirstAdmin([FromBody] FirstAdminSetupInput input, CancellationToken ct)
        => _accounts.SetupFirstAdminAsync(input, _configuration["Auth:SetupToken"], ct);

    [HttpPost("forgot-password/request")]
    [AllowAnonymous]
    [ProducesResponseType<ForgotPasswordRequestResultViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status429TooManyRequests)]
    public Task<ForgotPasswordRequestResultViewModel> RequestPasswordReset(
        [FromBody] ForgotPasswordRequestInput input, CancellationToken ct)
        => _accounts.RequestPasswordResetAsync(input, ct);

    [HttpPost("forgot-password/reset")]
    [AllowAnonymous]
    [ProducesResponseType<ResetPasswordResultViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status429TooManyRequests)]
    public Task<ResetPasswordResultViewModel> ResetPassword(
        [FromBody] ResetPasswordInput input, CancellationToken ct)
        => _accounts.ResetPasswordAsync(input, ct);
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
    private readonly IContentService _content;

    public AccountController(IAccountService accounts, ICurrentUser current, IFileStorage storage,
        IContentService content)
    {
        _accounts = accounts;
        _current = current;
        _storage = storage;
        _content = content;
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

    /* ======================= تجربهٔ من (پنلِ مشتری) =======================
       مشتری متن/صدا/ویدیویِ خودش را می‌فرستد؛ رکورد با وضعیتِ «در انتظار»
       ذخیره می‌شود و تا مدیر تأییدش نکند در صفحهٔ اصلی دیده نمی‌شود.  */

    [HttpGet("testimonials")]
    public Task<IReadOnlyList<TestimonialViewModel>> MyTestimonials(CancellationToken ct)
        => _content.MyTestimonialsAsync(_current.RequireId(), ct);

    [HttpPost("testimonials")]
    [ProducesResponseType<TestimonialViewModel>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TestimonialViewModel>> SubmitTestimonial(
        [FromBody] CustomerTestimonialInput input, CancellationToken ct)
    {
        var created = await _content.SubmitMyTestimonialAsync(_current.RequireId(), input, ct);
        return Created($"/api/v1/account/testimonials/{created.Id}", created);
    }

    [HttpPut("testimonials/{id:guid}")]
    public Task<TestimonialViewModel> UpdateMyTestimonial(
        Guid id, [FromBody] CustomerTestimonialInput input, CancellationToken ct)
        => _content.UpdateMyTestimonialAsync(_current.RequireId(), id, input, ct);

    [HttpDelete("testimonials/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteMyTestimonial(Guid id, CancellationToken ct)
    {
        await _content.DeleteMyTestimonialAsync(_current.RequireId(), id, ct);
        return NoContent();
    }

    /// <summary>بارگذاریِ فایلِ صدا/ویدیویِ تجربه — مخصوصِ خودِ کاربر.</summary>
    [HttpPost("testimonials/media")]
    [RequestSizeLimit(FileStorage.MaxAnyBytes + 1024 * 1024)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<FileUploadResult>(StatusCodes.Status200OK)]
    public async Task<FileUploadResult> UploadTestimonialMedia(
        IFormFile? file, CancellationToken ct, [FromQuery] string? kind = null)
    {
        // مشتری فقط صدا و ویدیو می‌فرستد؛ تصویر از مسیرِ آواتار می‌آید.
        var media = (kind ?? "").Trim().ToLowerInvariant() switch
        {
            "audio" or "voice" => FileMediaKind.Audio,
            "video" => FileMediaKind.Video,
            _ => FileMediaKind.Audio
        };

        if (file is null || file.Length == 0)
            throw new BadRequestException("فایلی انتخاب نشده است؛ دوباره تلاش کنید.", "file_missing");

        await using var stream = file.OpenReadStream();
        var saved = await _storage.SaveAsync(stream, file.FileName, file.ContentType, file.Length, ct, media);

        return new FileUploadResult
        {
            Url = saved.Url,
            FileName = saved.FileName,
            SizeBytes = saved.SizeBytes,
            ContentType = saved.ContentType
        };
    }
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
    private readonly IFileStorage _storage;

    public AdminController(IAdminService admin, IAccountService accounts, IFileStorage storage)
    {
        _admin = admin;
        _accounts = accounts;
        _storage = storage;
    }

    /// <summary>شاخص‌ها، درآمدِ ۱۲ ماه، پرفروش‌ها و آخرین رویدادها.</summary>
    [HttpGet("overview")]
    public Task<AdminOverviewViewModel> Overview(CancellationToken ct)
        => _admin.OverviewAsync(ct);

    /// <summary>فهرستِ کاربران با جست‌وجو و صافیِ نقش (<c>role=Customer|Admin</c>).</summary>
    [HttpGet("customers")]
    public Task<PagedViewModel<CustomerViewModel>> Customers(
        [FromQuery] ListQuery query, [FromQuery] Role? role, CancellationToken ct)
        => _accounts.ListCustomersAsync(query, role, ct);

    /// <summary>ساختِ حسابِ مشتری از پنلِ مدیر — بعد از آن می‌شود تجربه‌اش را ثبت کرد.</summary>
    [HttpPost("customers")]
    [ProducesResponseType<CustomerViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CustomerViewModel>> CreateCustomer(
        [FromBody] CreateCustomerInput input, CancellationToken ct)
    {
        var created = await _accounts.CreateCustomerAsync(input, ct);
        return Created($"/api/v1/admin/customers/{created.Id}", created);
    }

    /// <summary>
    /// مدیر تصویرِ پروفایلِ مشتری را می‌گذارد. فایل پیش‌تر با
    /// <c>POST /api/v1/admin/files</c> بارگذاری شده و فقط نشانی‌اش این‌جا
    /// ثبت می‌شود؛ تصویرِ قبلی از دیسک پاک می‌شود. تهی = تصویرِ پیش‌فرض.
    /// </summary>
    [HttpPut("customers/{id:guid}/avatar")]
    [ProducesResponseType<CustomerViewModel>(StatusCodes.Status200OK)]
    public async Task<CustomerViewModel> SetCustomerAvatar(
        Guid id, [FromBody] CustomerAvatarInput input, CancellationToken ct)
    {
        var updated = await _accounts.SetCustomerAvatarAsync(id, input.AvatarUrl, ct);

        /* فایلِ قبلی اگر مالِ خودِ سایت بود و دیگر به کاری نمی‌آید، پاک می‌شود.
           نشانیِ قبلی را کلاینت می‌فرستد چون پیش از تغییر، آن را می‌داند. */
        if (!string.IsNullOrWhiteSpace(input.PreviousUrl)
            && !string.Equals(input.PreviousUrl, updated.AvatarUrl, StringComparison.OrdinalIgnoreCase))
            _storage.TryDelete(input.PreviousUrl);

        return updated;
    }

    [HttpPut("customers/{id:guid}")]
    [ProducesResponseType<CustomerViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status409Conflict)]
    public Task<CustomerViewModel> UpdateCustomer(Guid id, [FromBody] UpdateCustomerInput input, CancellationToken ct)
        => _accounts.UpdateCustomerAsync(id, input, ct);
}
