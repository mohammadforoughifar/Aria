// هابِ اعلان — تنها کانالِ بی‌درنگِ برنامه.
//
// قاعده‌ها:
//   · [Authorize]: بدونِ توکنِ معتبر، اتصال برقرار نمی‌شود.
//   · عضویت در گروه‌ها **فقط** در OnConnectedAsync انجام می‌شود؛ اگر مشتری
//     بتواند خودش گروهی را انتخاب کند، می‌تواند اعلانِ دیگران را ببیند.
//   · دو گروه: گروهِ شخصیِ کاربر (u{guid:N}) و گروهِ نقشِ او (r_admin / r_customer).
//   · هاب هیچ متدِ فراخواندنی از سمتِ کلاینت ندارد: فقط سرور پیام می‌فرستد.

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Northwind.Core.Services.Realtime;
using Northwind.Data.Enums;

namespace Northwind.Api.Hubs;

[Authorize]
public sealed class NotifyHub : Hub
{
    private readonly ILogger<NotifyHub> _logger;

    public NotifyHub(ILogger<NotifyHub> logger) => _logger = logger;

    public override async Task OnConnectedAsync()
    {
        var user = Context.User;

        // شناسهٔ کاربر از کلیمِ استانداردِ NameIdentifier خوانده می‌شود — همان
        // چیزی که CurrentUser هم استفاده می‌کند.
        var raw = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(raw, out var userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.User(userId));
        }
        else
        {
            // توکن معتبر است ولی شناسه ندارد — اتصال می‌مانَد ولی اعلانِ شخصی نمی‌گیرد.
            _logger.LogWarning("اتصالِ هاب بدونِ شناسهٔ کاربر: {ConnectionId}", Context.ConnectionId);
        }

        var roleText = user?.FindFirstValue(ClaimTypes.Role);
        if (Enum.TryParse<Role>(roleText, ignoreCase: true, out var role))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Role(role));
        }

        // اتصالِ تازه به کلاینت خبر داده می‌شود تا بتواند شمارنده را تازه کند.
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // SignalR عضویت‌ها را خودش پاک می‌کند؛ این‌جا فقط لاگ — و اتصالِ دوباره
        // با OnConnectedAsync دوباره گروه‌ها را می‌سازد.
        if (exception is not null)
            _logger.LogDebug(exception, "اتصالِ هاب قطع شد: {ConnectionId}", Context.ConnectionId);

        await base.OnDisconnectedAsync(exception);
    }
}
