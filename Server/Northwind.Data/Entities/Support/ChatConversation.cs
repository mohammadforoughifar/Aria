using Northwind.Data.Common;

namespace Northwind.Data.Entities.Support;

/// <summary>
/// یک گفت‌وگویِ چت‌باتِ پاسخ‌گوی خودکار.
///
/// <para>
/// هر نشستِ کاربر با ویجتِ چت (پس از اولین پیام) یک ردیف می‌سازد. پیام‌ها در
/// <see cref="ChatMessage"/> جدا نگه داشته می‌شوند تا پنلِ مدیر بتواند هم
/// رشتهٔ کاملِ گفت‌وگو را ببیند و هم تک‌تکِ پیام‌ها را جدا کند.
/// </para>
///
/// <para>
/// <see cref="UnansweredCount"/> با هر پاسخِ ناموفقِ بات یک واحد بالا می‌رود و
/// با هر «ارجاع به دانش» (وقتی مدیر از یک پرسشِ بی‌پاسخ، دانشِ تازه می‌سازد)
/// صفر نمی‌شود عمداً — شمارنده تاریخی است تا آمارِ کیفیتِ دانش از دست نرود.
/// </para>
/// </summary>
public class ChatConversation : EntityBase
{
    /// <summary>شناسهٔ مهمان که در مرورگر (localStorage) نگه داشته می‌شود.</summary>
    public string SessionKey { get; set; } = "";

    /// <summary>کاربرِ واردشده، اگر در زمانِ گفت‌وگو وارد حساب شده باشد.</summary>
    public Guid? UserId { get; set; }
    public Identity.User? User { get; set; }

    /// <summary>نامِ نمایشی برای پنلِ مدیر — نامِ کاربر یا «مهمان».</summary>
    public string? GuestName { get; set; }

    /// <summary>صفحه‌ای که گفت‌وگو از آن شروع شده (مثلِ <c>/products/…</c>).</summary>
    public string? PageUrl { get; set; }

    /// <summary>تعدادِ پیام‌هایِ کاربر در این گفت‌وگو.</summary>
    public int UserMessageCount { get; set; }

    /// <summary>تعدادِ پرسش‌هایی که بات نتوانست پاسخ دهد.</summary>
    public int UnansweredCount { get; set; }

    /// <summary>آخرین فعالیت — برایِ مرتب‌سازیِ فهرستِ مدیر.</summary>
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;

    public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
}
