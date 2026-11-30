// پنلِ پیامک (دورِ ۴۱) — همهٔ مسیرها فقط برایِ مدیر.
//
// چرا مسیرِ جدا و نه افزودن به /api/v1/settings؟ چون آن یکی عمومی و بی‌نام است
// و کلیدِ API هرگز نباید در آن برود. این‌جا کلید فقط ماسک‌شده برمی‌گردد.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Messaging;

namespace Northwind.Api.Controllers;

[ApiController]
[Route("api/v1/admin/sms")]
[Tags("پیامک")]
[Authorize(Roles = "Admin")]
public sealed class SmsController : ControllerBase
{
    private readonly ISmsService _sms;

    public SmsController(ISmsService sms) => _sms = sms;

    [HttpGet("settings")]
    public Task<SmsSettingsViewModel> Settings(CancellationToken ct)
        => _sms.SettingsAsync(ct);

    [HttpPut("settings")]
    public Task<SmsSettingsViewModel> SaveSettings([FromBody] SmsSettingsInput input, CancellationToken ct)
        => _sms.UpdateSettingsAsync(input, ct);

    [HttpGet("templates")]
    public Task<IReadOnlyList<SmsTemplateViewModel>> Templates(CancellationToken ct)
        => _sms.TemplatesAsync(ct);

    [HttpPut("templates/{id:guid}")]
    public Task<SmsTemplateViewModel> SaveTemplate(Guid id, [FromBody] SmsTemplateInput input, CancellationToken ct)
        => _sms.UpdateTemplateAsync(id, input, ct);

    [HttpGet("logs")]
    public Task<PagedViewModel<SmsLogViewModel>> Logs([FromQuery] ListQuery query, CancellationToken ct)
        => _sms.LogsAsync(query, ct);

    [HttpPost("test")]
    public Task<SmsTestResultViewModel> Test([FromBody] SmsTestInput input, CancellationToken ct)
        => _sms.SendTestAsync(input, ct);
}
