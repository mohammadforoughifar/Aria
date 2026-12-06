using Northwind.Data.Common;

namespace Northwind.Data.Entities.Support;

/// <summary>یک پیام در رشتهٔ گفت‌وگویِ چت‌بات.</summary>
public class ChatMessage : EntityBase
{
    public Guid ConversationId { get; set; }
    public ChatConversation? Conversation { get; set; }

    /// <summary>نقشِ فرستنده: <c>user</c> یا <c>bot</c> (به‌صورتِ رشته ذخیره می‌شود).</summary>
    public string Role { get; set; } = "user";

    public string Body { get; set; } = "";

    /// <summary>
    /// منبعِ پاسخ: <c>faq</c>، <c>product</c>، <c>article</c>، <c>settings</c>،
    /// <c>ai</c>، <c>fallback</c> یا تهی برایِ پیامِ کاربر. پنلِ مدیر با همین
    /// می‌فهمد بات از کجا پاسخ داده و چقدر به دانشِ داخلی تکیه کرده است.
    /// </summary>
    public string? Source { get; set; }

    /// <summary>لینکِ پیشنهادیِ همراهِ پاسخ (مثلِ صفحهٔ محصول یا مقاله) — اختیاری.</summary>
    public string? LinkUrl { get; set; }
}
