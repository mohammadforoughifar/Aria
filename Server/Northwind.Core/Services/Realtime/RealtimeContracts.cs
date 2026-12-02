// قراردادِ لایهٔ «بی‌درنگ» (realtime) — هستهٔ مشترکِ سرور و سرویس‌های کاری.
//
// چرا این‌جا (هسته)؟ چون سرویس‌هایِ کاری (سفارش، تیکت، نصب…) نباید چیزی از
// SignalR یا ASP.NET بدانند؛ فقط این رابط را صدا می‌زنند. پیاده‌سازی، که به
// IHubContext نیاز دارد، در لایهٔ API است.
//
// قاعده‌هایِ ثابتِ این قرارداد:
//   · نامِ متدها رویِ سیم: notify و datachanged (کوچک، بدونِ پیشوند).
//   · اعلانِ شخصی فقط به گروهِ «u{userId}» می‌رود؛ هرگز به Clients.All.
//   · datachanged هیچ داده‌ای با خود نمی‌برد؛ فقط نامِ «حوزه» (scope) را، تا
//     صفحه‌هایِ باز خودشان داده را از API بگیرند.
//   · نبودِ اتصال هرگز نباید نوشتن را بشکند: هر ارسال در try/catch است و ذخیرهٔ
//     اعلان در پایگاه‌داده مستقل از اتصال انجام می‌شود.

using Northwind.Data.Enums;

namespace Northwind.Core.Services.Realtime;

/// <summary>
/// نامِ حوزه‌هایِ داده که با <c>datachanged</c> اعلام می‌شوند. صفحه‌ها به همان
/// حوزه‌ای گوش می‌دهند که نمایش می‌دهند.
/// </summary>
public static class RealtimeScopes
{
    public const string Orders = "orders";
    public const string Tickets = "tickets";
    public const string Installations = "installations";
    public const string Testimonials = "testimonials";
    public const string DemoRequests = "demo-requests";
    public const string Training = "training";
    public const string Customers = "customers";
    public const string Catalog = "catalog";
    public const string Discounts = "discounts";
    public const string Settings = "settings";
    public const string Notifications = "notifications";
    public const string Reviews = "reviews";
    public const string Articles = "articles";

    /// <summary>همهٔ حوزه‌ها — برایِ اشتراکِ سادهٔ صفحه‌ای که به چند چیز وابسته است.</summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        Orders, Tickets, Installations, Testimonials, DemoRequests, Customers,
        Catalog, Discounts, Settings, Notifications, Reviews, Articles, Training
    };
}

/// <summary>شکلِ اعلانِ فوری رویِ سیم (camelCase در JSON).</summary>
public sealed record RealtimeNotification(
    Guid Id, string Title, string? Body, string Kind,
    string? Link, DateTime CreatedAt, string? FromName, string? FormName);

/// <summary>
/// فرستندهٔ اعلان/تغییر. هر متد «بی‌صدا» است: خطایِ اتصال را می‌بلعد و
/// لاگ می‌کند، وگرنه یک سوکتِ قطع‌شده ذخیرهٔ سفارش را خراب می‌کرد.
/// </summary>
public interface INotifyService
{
    /// <summary>اعلان برایِ یک کاربر: اول در پایگاه‌داده ذخیره، بعد به گروهِ شخصی.</summary>
    Task SendAsync(Guid userId, string title, string? body = null, string kind = "info",
        string? link = null, string? fromName = null, string? formName = null,
        CancellationToken ct = default);

    /// <summary>اعلان برایِ چند کاربر (مثلاً همهٔ مدیران).</summary>
    Task SendManyAsync(IEnumerable<Guid> userIds, string title, string? body = null, string kind = "info",
        string? link = null, string? fromName = null, string? formName = null,
        CancellationToken ct = default);

    /// <summary>اعلان برایِ همهٔ اعضایِ یک نقش (گروهِ r_{role}).</summary>
    Task SendToRoleAsync(Role role, string title, string? body = null, string kind = "info",
        string? link = null, string? fromName = null, string? formName = null,
        CancellationToken ct = default);

    /// <summary>اعلامِ تغییرِ داده — بدونِ داده، فقط نامِ حوزه.</summary>
    Task BroadcastChangedAsync(string scope, CancellationToken ct = default);
}

/// <summary>
/// نامِ گروه‌ها — یک‌جا تعریف می‌شود تا هاب و فرستنده هرگز دو نامِ مختلف نسازند.
/// </summary>
public static class RealtimeGroups
{
    /// <summary>گروهِ شخصیِ یک کاربر: <c>u{guid:N}</c>.</summary>
    public static string User(Guid userId) => "u" + userId.ToString("N");

    /// <summary>گروهِ یک نقش: <c>r_admin</c> یا <c>r_customer</c>.</summary>
    public static string Role(Role role) => "r_" + role.ToString().ToLowerInvariant();
}
