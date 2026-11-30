// پیاده‌سازیِ فرستندهٔ بی‌درنگ.
//
// سه اصلِ غیرقابل‌مذاکره:
//   ۱) اعلان **اول** در پایگاه‌داده ذخیره می‌شود، بعد فرستاده. اگر سوکت نبود،
//      کاربر بعداً در فهرستِ اعلان‌ها آن را می‌بیند.
//   ۲) هر فراخوانیِ هاب در try/catch است؛ خطایِ اتصال فقط لاگ می‌شود و هرگز به
//      ذخیرهٔ اصلی (سفارش/تیکت/نصب) برنمی‌گردد.
//   ۳) اعلانِ شخصی فقط به گروهِ خودِ کاربر می‌رود؛ Clients.All ممنوع است و
//      datachanged هیچ داده‌ای حمل نمی‌کند.

using Microsoft.AspNetCore.SignalR;
using Northwind.Api.Hubs;
using Northwind.Core.Services.Realtime;
using Northwind.Data.Entities.Support;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Api.Realtime;

public sealed class NotifyService : INotifyService
{
    /// <summary>فقط همین چهار مقدار در ستونِ Kind پذیرفته می‌شود.</summary>
    private static readonly string[] AllowedKinds = { "info", "success", "warning", "danger" };

    private readonly NorthwindDbContext _db;
    private readonly IHubContext<NotifyHub> _hub;
    private readonly ILogger<NotifyService> _logger;

    public NotifyService(NorthwindDbContext db, IHubContext<NotifyHub> hub, ILogger<NotifyService> logger)
    {
        _db = db;
        _hub = hub;
        _logger = logger;
    }

    public async Task SendAsync(Guid userId, string title, string? body = null, string kind = "info",
        string? link = null, string? fromName = null, string? formName = null,
        CancellationToken ct = default)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(title)) return;

        var notification = new Notification
        {
            UserId = userId,
            Title = title.Trim(),
            Body = string.IsNullOrWhiteSpace(body) ? null : body.Trim(),
            Kind = NormalizeKind(kind),
            Link = string.IsNullOrWhiteSpace(link) ? null : link.Trim()
        };

        // ۱) ذخیره — اگر این‌جا خطا بیاید، چیزی برایِ فرستادن هم نیست.
        try
        {
            _db.Notifications.Add(notification);
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ذخیرهٔ اعلان برایِ کاربر {UserId} ناموفق بود.", userId);
            return;
        }

        // ۲) فرستادن — خطایِ سوکت فقط لاگ می‌شود.
        try
        {
            await _hub.Clients
                .Group(RealtimeGroups.User(userId))
                .SendAsync("notify", new
                {
                    id = notification.Id,
                    title = notification.Title,
                    body = notification.Body,
                    kind = notification.Kind,
                    link = notification.Link,
                    createdAt = notification.CreatedAt,
                    fromName,
                    formName
                }, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "فرستادنِ اعلان به کاربر {UserId} ناموفق بود (اتصال قطع است؟).", userId);
        }
    }

    public async Task SendManyAsync(IEnumerable<Guid> userIds, string title, string? body = null, string kind = "info",
        string? link = null, string? fromName = null, string? formName = null,
        CancellationToken ct = default)
    {
        foreach (var id in userIds.Distinct().Where(i => i != Guid.Empty))
            await SendAsync(id, title, body, kind, link, fromName, formName, ct);
    }

    public async Task SendToRoleAsync(Role role, string title, string? body = null, string kind = "info",
        string? link = null, string? fromName = null, string? formName = null,
        CancellationToken ct = default)
    {
        /* اعلانِ نقش باید برایِ هر کاربر جدا ذخیره شود (ستونِ UserId و وضعیتِ
           خوانده‌شدن شخصی است)، پس فهرستِ کاربرانِ آن نقش خوانده و تک‌تک
           فرستاده می‌شود. گروهِ نقش (r_{role}) برایِ پیام‌هایِ عمومی‌تر باقی
           می‌مانَد. */
        List<Guid> ids;
        try
        {
            ids = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
                .ToListAsync(_db.Users.Where(u => u.Role == role).Select(u => u.Id), ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خواندنِ کاربرانِ نقشِ {Role} ناموفق بود.", role);
            return;
        }

        await SendManyAsync(ids, title, body, kind, link, fromName, formName, ct);
    }

    public async Task BroadcastChangedAsync(string scope, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scope)) return;

        try
        {
            // هیچ داده‌ای همراه نیست — فقط نامِ حوزه و زمان.
            await _hub.Clients.All.SendAsync("datachanged", new { scope, at = DateTime.UtcNow }, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "اعلامِ تغییرِ حوزهٔ {Scope} ناموفق بود (اتصال قطع است؟).", scope);
        }
    }

    private static string NormalizeKind(string? kind)
    {
        var k = (kind ?? "info").Trim().ToLowerInvariant();
        return AllowedKinds.Contains(k) ? k : "info";
    }
}
