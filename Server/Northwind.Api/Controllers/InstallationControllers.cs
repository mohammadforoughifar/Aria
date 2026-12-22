using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Commerce;
using Northwind.Core.Services.Security;
using Northwind.Data.Enums;

namespace Northwind.Api.Controllers;

/// <summary>
/// نصب و راه‌اندازی — جایِ «دانلودِ مستقیم».
///
/// <para>
/// مشتری پس از خرید، برایِ هر ماژول یک درخواستِ نصب می‌دهد (حضوری یا آنلاین)
/// و تیمِ پشتیبانی آن را زمان‌بندی و انجام می‌دهد. فایلِ نصاب از سایت قابلِ
/// دریافت نیست؛ همین سرویس تنها راهِ رسیدن به نصب است.
/// </para>
/// </summary>
[ApiController]
[Route("api/v1/installations")]
[Authorize]
[Tags("Installations")]
public sealed class InstallationsController : ControllerBase
{
    private readonly IInstallationService _installations;
    private readonly ICurrentUser _current;

    public InstallationsController(IInstallationService installations, ICurrentUser current)
    {
        _installations = installations;
        _current = current;
    }

    /// <summary>ماژول‌هایی که خریده‌اید و می‌توانید برایشان نصب درخواست کنید.</summary>
    [HttpGet("installable")]
    [ProducesResponseType<IReadOnlyList<InstallableProductViewModel>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<InstallableProductViewModel>> Installable(CancellationToken ct)
        => _installations.InstallableAsync(_current.RequireId(), ct);

    /// <summary>درخواست‌هایِ نصبِ من.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<InstallationRequestViewModel>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<InstallationRequestViewModel>> Mine(CancellationToken ct)
        => _installations.ListMineAsync(_current.RequireId(), ct);

    /// <summary>شمارِ درخواست‌هایِ هر وضعیت (برایِ کارتِ پیشخوان).</summary>
    [HttpGet("summary")]
    [ProducesResponseType<InstallationSummaryViewModel>(StatusCodes.Status200OK)]
    public Task<InstallationSummaryViewModel> Summary(CancellationToken ct)
        => _installations.SummaryAsync(_current.RequireId(), ct);

    /// <summary>ثبتِ درخواستِ نصب برایِ یک ماژولِ خریداری‌شده.</summary>
    [HttpPost]
    [ProducesResponseType<InstallationRequestViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InstallationRequestViewModel>> Create(
        [FromBody] CreateInstallationInput input, CancellationToken ct)
    {
        var created = await _installations.CreateAsync(_current.RequireId(), input, ct);
        return Created($"/api/v1/installations/{created.Id}", created);
    }

    /// <summary>لغوِ درخواست توسطِ خودِ مشتری (تا زمانی که بسته نشده).</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<InstallationRequestViewModel>(StatusCodes.Status200OK)]
    public Task<InstallationRequestViewModel> Cancel(Guid id, CancellationToken ct)
        => _installations.CancelAsync(_current.RequireId(), id, ct);

    /* ---------------------------- بخشِ پشتیبانی ---------------------------- */

    /// <summary>محصولات واجد شرایط یک مشتری؛ فقط مدیر.</summary>
    [HttpGet("/api/v1/admin/customers/{customerId:guid}/installable-products")]
    [Authorize(Roles = "Admin")]
    public Task<IReadOnlyList<InstallableProductViewModel>> AdminInstallable(Guid customerId, CancellationToken ct)
        => _installations.AdminInstallableAsync(customerId, ct);

    /// <summary>ثبت درخواست به نام مشتری، با همان شرایط خرید و اعتبارسنجی درخواست مشتری.</summary>
    [HttpPost("/api/v1/admin/customers/{customerId:guid}/installations")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<InstallationRequestViewModel>> AdminCreate(
        Guid customerId, [FromBody] CreateInstallationInput input, CancellationToken ct)
    {
        var created = await _installations.AdminCreateAsync(customerId, input, ct);
        return Created($"/api/v1/admin/installations/{created.Id}", created);
    }

    /// <summary>فهرستِ همهٔ درخواست‌ها با صافیِ وضعیت و روش (فقط مدیر/پشتیبانی).</summary>
    [HttpGet("/api/v1/admin/installations")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<PagedViewModel<InstallationRequestViewModel>>(StatusCodes.Status200OK)]
    public Task<PagedViewModel<InstallationRequestViewModel>> AdminList(
        [FromQuery] ListQuery query,
        [FromQuery] InstallationStatus? status,
        [FromQuery] InstallationMethod? method,
        CancellationToken ct)
        => _installations.AdminListAsync(query, status, method, ct);

    /// <summary>زمان‌بندی، ثبتِ کارشناس، یادداشت و تغییرِ وضعیت (فقط مدیر/پشتیبانی).</summary>
    [HttpPatch("/api/v1/admin/installations/{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<InstallationRequestViewModel>(StatusCodes.Status200OK)]
    public Task<InstallationRequestViewModel> AdminUpdate(
        Guid id, [FromBody] UpdateInstallationInput input, CancellationToken ct)
        => _installations.UpdateAsync(id, input, ct);
}
