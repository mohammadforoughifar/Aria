// چت‌باتِ گفت‌وگویِ خودکار (دورِ ۷۲).
//
// دو گروهِ مسیر:
//   · عمومی — /api/v1/chat/* : پرسشِ مهمان و کاربرِ واردشده، با تاریخچهٔ نشست.
//     محدودیتِ نرخ در خودِ سرویس اعمال می‌شود تا مسیرِ پاسخ‌دهی سلاخی نشود.
//   · مدیر — /api/v1/admin/chat/* : تنظیماتِ کلیدِ هوش مصنوعی (ماسک‌شده)،
//     فهرست و جزئیاتِ گفت‌وگوها و «تبدیلِ پرسشِ بی‌پاسخ به پرسشِ پرتکرار».

using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Northwind.Core.Models.Chat;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Chat;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Security;

namespace Northwind.Api.Controllers;

[ApiController]
[Route("api/v1/chat")]
[Tags("چت‌بات")]
public sealed class ChatController : ControllerBase
{
    /* سقفِ نرخِ سبک و درون‌حافظه‌ای: ۱۲ پرسش در دقیقه برایِ هر نشست.
       هدف جلوگیری از سوءاستفادهٔ ساده است، نه محدودسازیِ دقیقِ توزیع‌شده. */
    private static readonly ConcurrentDictionary<string, Queue<DateTime>> Hits = new();
    private const int MaxPerMinute = 12;

    private readonly IChatbotService _chat;
    private readonly ICurrentUser _current;

    public ChatController(IChatbotService chat, ICurrentUser current)
    {
        _chat = chat;
        _current = current;
    }

    /// <summary>پرسش به چت‌بات — ورود لازم نیست؛ اگر کاربر وارد شده باشد گفت‌وگو به حسابش می‌چسبد.</summary>
    [HttpPost("ask")]
    [AllowAnonymous]
    public Task<ChatReplyViewModel> Ask([FromBody] AskChatbotInput input, CancellationToken ct)
    {
        var key = _current.Id?.ToString() ?? (string.IsNullOrWhiteSpace(input.SessionKey) ? ClientIp() : input.SessionKey!);
        Guard(key);

        return _chat.AskAsync(input, _current.Id, _current.IsAuthenticated ? _current.Email : null, ct);
    }

    /// <summary>پیامِ خوش‌آمدِ ویجت — عمومی، سبک و بی‌نیاز به ورود.</summary>
    [HttpGet("welcome")]
    [AllowAnonymous]
    public async Task<object> Welcome(CancellationToken ct)
    {
        var s = await _chat.SettingsAsync(ct);
        return new
        {
            enabled = s.Enabled,
            welcome = string.IsNullOrWhiteSpace(s.Welcome) ? ChatbotService.DefaultWelcome : s.Welcome
        };
    }

    /* ------------------------------ مدیریت ------------------------------ */

    [HttpGet("/api/v1/admin/chat/settings")]
    [Authorize(Roles = "Admin")]
    public Task<ChatbotSettingsViewModel> Settings(CancellationToken ct)
        => _chat.SettingsAsync(ct);

    [HttpPut("/api/v1/admin/chat/settings")]
    [Authorize(Roles = "Admin")]
    public Task<ChatbotSettingsViewModel> SaveSettings([FromBody] ChatbotSettingsInput input, CancellationToken ct)
        => _chat.UpdateSettingsAsync(input, ct);

    [HttpGet("/api/v1/admin/chat/conversations")]
    [Authorize(Roles = "Admin")]
    public Task<PagedViewModel<ChatConversationViewModel>> Conversations(
        [FromQuery] ListQuery query, [FromQuery] bool? unansweredOnly, CancellationToken ct)
        => _chat.ConversationsAsync(query, unansweredOnly, ct);

    [HttpGet("/api/v1/admin/chat/conversations/{id:guid}")]
    [Authorize(Roles = "Admin")]
    public Task<ChatConversationDetailViewModel> Conversation(Guid id, CancellationToken ct)
        => _chat.ConversationAsync(id, ct);

    [HttpPost("/api/v1/admin/chat/messages/{id:guid}/promote")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Promote(Guid id, [FromBody] PromoteFaqInput input, CancellationToken ct)
    {
        await _chat.PromoteToFaqAsync(id, input, ct);
        return NoContent();
    }

    /* ------------------------------ ابزار ------------------------------ */

    private string ClientIp()
        => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static void Guard(string key)
    {
        var now = DateTime.UtcNow;
        var window = Hits.GetOrAdd(key, _ => new Queue<DateTime>());

        lock (window)
        {
            while (window.Count > 0 && now - window.Peek() > TimeSpan.FromMinutes(1))
                window.Dequeue();

            if (window.Count >= MaxPerMinute)
                throw new TooManyRequestsException("کمی صبر کنید؛ پرسش‌هایِ شما زیاد پشتِ سرِ هم بود.", 20, "chat_rate_limited");

            window.Enqueue(now);
        }

        // پاک‌سازیِ دوره‌ایِ کلیدهای بی‌استفاده تا فرهنگ از حافظه بزرگ شود.
        if (Hits.Count > 5000)
        {
            foreach (var entry in Hits.Where(e => e.Value.Count == 0 || now - e.Value.Last() > TimeSpan.FromMinutes(10)).Take(2500))
                Hits.TryRemove(entry.Key, out _);
        }
    }
}
