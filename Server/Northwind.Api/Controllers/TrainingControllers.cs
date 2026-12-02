using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Commerce;
using Northwind.Core.Services.Security;
using Northwind.Data.Enums;

namespace Northwind.Api.Controllers;

/// <summary>
/// درخواستِ آموزش (آکادمی) — دورِ ۶۴.
///
/// <para>
/// ثبتِ درخواست **بدونِ ورود** هم ممکن است (فرمِ صفحهٔ «آموزش»)، ولی پیگیریِ
/// درخواست‌هایِ خود و لغوِ آن‌ها شناسهٔ کاربر لازم دارد. فهرست و ویرایشِ کامل
/// فقط برایِ مدیر/پشتیبانی است.
/// </para>
/// </summary>
[ApiController]
[Route("api/v1/training-requests")]
[Tags("Training")]
public sealed class TrainingRequestsController : ControllerBase
{
    private readonly ITrainingService _training;
    private readonly ICurrentUser _current;

    public TrainingRequestsController(ITrainingService training, ICurrentUser current)
    {
        _training = training;
        _current = current;
    }

    /// <summary>ثبتِ درخواستِ دوره — فرمِ صفحهٔ آموزش (مهمان یا کاربرِ واردشده).</summary>
    [HttpPost]
    [AllowAnonymous]
    [ProducesResponseType<TrainingRequestViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TrainingRequestViewModel>> Create(
        [FromBody] CreateTrainingRequestInput input, CancellationToken ct)
    {
        // فقط شناسهٔ کاربرِ معتبر را وصل می‌کنیم؛ توکنِ نامعتبر یعنی «مهمان»،
        // نه خطا — فرمِ عمومی نباید به‌خاطرِ نشستِ منقضی بشکند.
        var userId = _current.IsAuthenticated ? _current.Id : null;

        var created = await _training.CreateAsync(userId, input, ct);
        return Created($"/api/v1/training-requests/{created.Id}", created);
    }

    /// <summary>درخواست‌هایِ آموزشِ من.</summary>
    [HttpGet("mine")]
    [Authorize]
    [ProducesResponseType<IReadOnlyList<TrainingRequestViewModel>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<TrainingRequestViewModel>> Mine(CancellationToken ct)
        => _training.ListMineAsync(_current.RequireId(), ct);

    /// <summary>لغوِ درخواست توسطِ خودِ مشتری (تا پیش از زمان‌بندی).</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize]
    [ProducesResponseType<TrainingRequestViewModel>(StatusCodes.Status200OK)]
    public Task<TrainingRequestViewModel> Cancel(Guid id, CancellationToken ct)
        => _training.CancelAsync(_current.RequireId(), id, ct);

    /// <summary>شمارنده‌هایِ کارتِ پیشخوان — برایِ مدیر همهٔ درخواست‌ها، برایِ مشتری «مالِ من».</summary>
    [HttpGet("summary")]
    [Authorize]
    [ProducesResponseType<TrainingSummaryViewModel>(StatusCodes.Status200OK)]
    public Task<TrainingSummaryViewModel> Summary(CancellationToken ct)
        => _training.SummaryAsync(_current.IsAuthenticated ? _current.Id : null, ct);

    /* ------------------------------ آکادمی ------------------------------ */

    /// <summary>فهرستِ همهٔ درخواست‌هایِ آموزش با صافیِ وضعیت/شیوه و جست‌وجو.</summary>
    [HttpGet("/api/v1/admin/training-requests")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<PagedViewModel<TrainingRequestViewModel>>(StatusCodes.Status200OK)]
    public Task<PagedViewModel<TrainingRequestViewModel>> AdminList(
        [FromQuery] ListQuery query,
        [FromQuery] TrainingStatus? status,
        [FromQuery] TrainingMode? mode,
        [FromQuery] string? search,
        CancellationToken ct)
        => _training.AdminListAsync(query, status, mode, search, ct);

    /// <summary>زمان‌بندی، مدرس، مبلغِ اعلامی، یادداشت و تغییرِ وضعیت.</summary>
    [HttpPatch("/api/v1/admin/training-requests/{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<TrainingRequestViewModel>(StatusCodes.Status200OK)]
    public Task<TrainingRequestViewModel> AdminUpdate(
        Guid id, [FromBody] UpdateTrainingRequestInput input, CancellationToken ct)
        => _training.AdminUpdateAsync(id, input, ct);
}
