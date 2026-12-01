using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Commerce;

namespace Northwind.Api.Controllers;

/// <summary>
/// کمپین‌هایِ تخفیفِ مناسبتی (یلدا، نوروز، بلک‌فرایدی و هر مناسبتِ دیگری که
/// مدیر تعریف می‌کند). رویِ محصول، دسته و پک‌هایِ سازمانی می‌نشیند.
/// </summary>
[ApiController]
[Route("api/v1")]
[Tags("کمپین‌های تخفیف")]
public sealed class CampaignsController : ControllerBase
{
    private readonly ICampaignService _campaigns;

    public CampaignsController(ICampaignService campaigns) => _campaigns = campaigns;

    /// <summary>کمپین‌هایِ فعالِ همین لحظه — برایِ نشان/نوارِ مناسبتی در ویترین.</summary>
    [HttpGet("campaigns/active")]
    [AllowAnonymous]
    public Task<IReadOnlyList<ActiveCampaignViewModel>> Active(CancellationToken ct)
        => _campaigns.ActiveAsync(ct);

    /* ------------------------------- پنلِ مدیر ------------------------------- */

    [HttpGet("admin/campaigns")]
    [Authorize(Roles = "Admin")]
    public Task<PagedViewModel<CampaignViewModel>> List([FromQuery] ListQuery query, CancellationToken ct)
        => _campaigns.ListAsync(query, ct);

    /// <summary>گزارشِ «هر کمپین چقدر فروخت» — فقط سفارش‌هایِ پرداخت‌شده.</summary>
    [HttpGet("admin/campaigns/report")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<CampaignReportViewModel>(StatusCodes.Status200OK)]
    public Task<CampaignReportViewModel> Report(CancellationToken ct)
        => _campaigns.ReportAsync(ct);

    [HttpGet("admin/campaigns/{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<CampaignViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status404NotFound)]
    public Task<CampaignViewModel> Get(Guid id, CancellationToken ct)
        => _campaigns.GetAsync(id, ct);

    [HttpPost("admin/campaigns")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<CampaignViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CampaignViewModel>> Create([FromBody] CampaignInput input, CancellationToken ct)
    {
        var created = await _campaigns.CreateAsync(input, ct);
        return Created($"/api/v1/admin/campaigns/{created.Id}", created);
    }

    [HttpPut("admin/campaigns/{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<CampaignViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status404NotFound)]
    public Task<CampaignViewModel> Update(Guid id, [FromBody] CampaignInput input, CancellationToken ct)
        => _campaigns.UpdateAsync(id, input, ct);

    /// <summary>روشن/خاموش‌کردنِ کمپین بدونِ پاک‌کردنِ تعریفش.</summary>
    [HttpPost("admin/campaigns/{id:guid}/active")]
    [Authorize(Roles = "Admin")]
    public Task<CampaignViewModel> SetActive(Guid id, [FromQuery] bool active, CancellationToken ct)
        => _campaigns.SetActiveAsync(id, active, ct);

    [HttpDelete("admin/campaigns/{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _campaigns.DeleteAsync(id, ct);
        return NoContent();
    }
}
