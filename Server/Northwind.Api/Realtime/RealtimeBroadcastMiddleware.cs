// اعلامِ خودکارِ تغییرِ داده.
//
// چرا میان‌افزار و نه فراخوانی در هر سرویس؟ چون قاعدهٔ محصول این است: «هر عملِ
// نوشتن باید صفحه‌هایِ باز را تازه کند». اگر این کار را در تک‌تکِ متدهایِ نوشتن
// تکرار کنیم، اولین متدی که فراموش شود یک صفحهٔ کهنه می‌سازد. این‌جا یک نقطه
// است: هر درخواستِ POST/PUT/PATCH/DELETE رویِ /api/v1 که با کدِ ۲xx تمام شود،
// یک `datachanged` با نامِ حوزه می‌فرستد.
//
// آنچه فرستاده می‌شود فقط نامِ حوزه است، نه داده — کلاینت خودش از API می‌خواند
// (همان چیزی که سندِ معماری می‌خواهد).
//
// /api/v1/notifications عمداً مستثنی است: خواندن/خوانده‌کردنِ اعلان نباید
// خودش اعلان‌خواندن را به همه اعلام کند (حلقه).

using Northwind.Core.Services.Realtime;

namespace Northwind.Api.Realtime;

public sealed class RealtimeBroadcastMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RealtimeBroadcastMiddleware> _logger;

    /// <summary>ریشهٔ مسیر ← حوزهٔ داده. هر چه این‌جا نباشد اعلام نمی‌شود.</summary>
    private static readonly Dictionary<string, string> ScopeByRoot = new(StringComparer.OrdinalIgnoreCase)
    {
        ["orders"] = RealtimeScopes.Orders,
        ["installations"] = RealtimeScopes.Installations,
        ["tickets"] = RealtimeScopes.Tickets,
        ["testimonials"] = RealtimeScopes.Testimonials,
        ["demo-requests"] = RealtimeScopes.DemoRequests,
        ["demorequests"] = RealtimeScopes.DemoRequests,
        ["customers"] = RealtimeScopes.Customers,
        ["users"] = RealtimeScopes.Customers,
        ["products"] = RealtimeScopes.Catalog,
        ["categories"] = RealtimeScopes.Catalog,
        ["catalog"] = RealtimeScopes.Catalog,
        ["modules"] = RealtimeScopes.Catalog,
        ["discounts"] = RealtimeScopes.Discounts,
        ["discount-codes"] = RealtimeScopes.Discounts,
        ["settings"] = RealtimeScopes.Settings,
        ["store-settings"] = RealtimeScopes.Settings,
        ["reviews"] = RealtimeScopes.Reviews,
        ["articles"] = RealtimeScopes.Articles,
        ["blog"] = RealtimeScopes.Articles,
        ["contact"] = "contact",
        ["faq"] = "faq",
        ["pricing"] = "pricing"
    };

    public RealtimeBroadcastMiddleware(RequestDelegate next, ILogger<RealtimeBroadcastMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        await _next(context);

        try
        {
            if (!ShouldBroadcast(context)) return;

            var scope = ScopeFor(context.Request.Path);
            if (scope is null) return;

            var notify = context.RequestServices.GetService<INotifyService>();
            if (notify is null) return;

            await notify.BroadcastChangedAsync(scope, context.RequestAborted);
        }
        catch (Exception ex)
        {
            // اعلامِ تغییر هرگز نباید پاسخِ کاربر را خراب کند.
            _logger.LogWarning(ex, "اعلامِ تغییرِ داده ناموفق بود.");
        }
    }

    private static bool ShouldBroadcast(HttpContext context)
    {
        var method = context.Request.Method;
        if (!HttpMethods.IsPost(method) && !HttpMethods.IsPut(method)
            && !HttpMethods.IsPatch(method) && !HttpMethods.IsDelete(method))
            return false;

        if (!context.Request.Path.StartsWithSegments("/api/v1", StringComparison.OrdinalIgnoreCase))
            return false;

        // فقط نوشتنِ موفق.
        return context.Response.StatusCode is >= 200 and < 300;
    }

    /// <summary>
    /// ریشهٔ منابع را از مسیر بیرون می‌کشد:
    /// <c>/api/v1/admin/testimonials/{id}/publish</c> ← <c>testimonials</c>.
    /// </summary>
    public static string? ScopeFor(PathString path)
    {
        var segments = path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments is null) return null;

        var index = Array.FindIndex(segments, s => s.Equals("v1", StringComparison.OrdinalIgnoreCase));
        if (index < 0 || index + 1 >= segments.Length) return null;

        for (var i = index + 1; i < segments.Length; i++)
        {
            var s = segments[i];
            if (s.Equals("admin", StringComparison.OrdinalIgnoreCase)) continue;

            // «notifications» عمداً بیرون است؛ «account» هم (ورود/پروفایل) یک
            // تغییرِ شخصی است و تازه‌سازیِ صفحه‌هایِ دیگر را لازم ندارد.
            if (s.Equals("notifications", StringComparison.OrdinalIgnoreCase)) return null;
            if (s.Equals("account", StringComparison.OrdinalIgnoreCase)) return null;
            if (s.Equals("uploads", StringComparison.OrdinalIgnoreCase)) return null;

            return ScopeByRoot.TryGetValue(s, out var scope) ? scope : null;
        }

        return null;
    }
}
