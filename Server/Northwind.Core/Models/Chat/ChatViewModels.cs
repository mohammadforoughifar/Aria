// قراردادهایِ لایهٔ کاریِ چت‌بات (دورِ ۷۲).
//
// ویجتِ گفت‌وگویِ خودکار: کاربر می‌پرسد، سرویس اول در «دانشِ داخلی» می‌گردد
// (پرسش‌های پرتکرار، محصولات و قیمت‌ها، مقالات، «دربارهٔ ما» و تماس) و اگر
// جوابی پیدا نشد و کلیدِ هوش مصنوعی تنظیم شده باشد، پاسخ را از مدل می‌گیرد.
// کلیدِ API فقط ماسک‌شده به پنل برمی‌گردد و هرگز در پاسخِ عمومی نیست.

using System.ComponentModel.DataAnnotations;

namespace Northwind.Core.Models.Chat;

/* ------------------------------- پرسش/پاسخ ------------------------------- */

public sealed class AskChatbotInput
{
    /// <summary>شناسهٔ مهمان (از localStorage)؛ اگر کاربر واردشده باشد نادیده گرفته می‌شود.</summary>
    [MaxLength(64)]
    public string? SessionKey { get; set; }

    [Required(ErrorMessage = "متنِ پرسش لازم است.")]
    [MaxLength(1000)]
    public string Message { get; set; } = "";

    /// <summary>آدرسِ صفحه‌ای که کاربر در آن پرسیده است (اختیاری، برای بافت).</summary>
    [MaxLength(400)]
    public string? PageUrl { get; set; }
}

/// <summary>یک پیامِ نمایشی برای ویجت — همه‌چیز آماده شده تا کلاینت فقط نشان دهد.</summary>
public sealed record ChatReplyViewModel(
    Guid ConversationId,
    string Answer,
    /// <summary><c>faq</c> / <c>product</c> / <c>article</c> / <c>settings</c> / <c>ai</c> / <c>fallback</c></summary>
    string Source,
    /// <summary>آیا از دانشِ داخلی پاسخ داده شد؟</summary>
    bool Matched,
    string? LinkUrl = null,
    string? LinkLabel = null,
    /// <summary>پیشنهادهایِ پیگیری — کاربر با یک کلیک می‌پرسد.</summary>
    IReadOnlyList<string>? Suggestions = null);

/* ------------------------------ تنظیماتِ مدیر ----------------------------- */

public sealed record ChatbotSettingsViewModel(
    bool Enabled,
    bool HasApiKey,
    string ApiKeyMasked,
    string BaseUrl,
    string Model,
    string Welcome,
    DateTime? UpdatedAt);

public sealed class ChatbotSettingsInput
{
    public bool Enabled { get; set; } = true;

    /// <summary>کلیدِ خالی = «دست نزن» — همان قاعدهٔ صفحهٔ پیامک.</summary>
    [MaxLength(200)]
    public string? ApiKey { get; set; }

    [MaxLength(300)]
    public string? BaseUrl { get; set; }

    [MaxLength(80)]
    public string? Model { get; set; }

    [MaxLength(600)]
    public string? Welcome { get; set; }
}

/* ------------------------------ گفت‌وگوها (مدیر) ------------------------------ */

public sealed record ChatConversationViewModel(
    Guid Id,
    string? UserName,
    string? GuestName,
    string? PageUrl,
    int UserMessageCount,
    int UnansweredCount,
    DateTime LastActivityAt,
    DateTime CreatedAt);

public sealed record ChatMessageViewModel(
    Guid Id, string Role, string Body, string? Source, string? LinkUrl, DateTime CreatedAt);

public sealed record ChatConversationDetailViewModel(
    Guid Id,
    string? UserName,
    string? GuestName,
    string? PageUrl,
    DateTime CreatedAt,
    IReadOnlyList<ChatMessageViewModel> Messages);
