namespace Northwind.Core.Services.Commerce;

/// <summary>
/// قاعدهٔ «سبد مالِ خودِ خریدار است» — تنها جایی که کلیدِ سبد ساخته یا پذیرفته می‌شود.
///
/// <para>
/// پیش از این، کلیدِ سبد هر چه کلاینت می‌فرستاد پذیرفته می‌شد و سبدِ کاربرِ واردشده
/// با هر ردیفی که <c>SessionKey</c> برابرِ آن کلید داشت هم پر می‌شد. چون کلیدِ
/// کاربرِ واردشده <c>user:{شناسه}</c> است و شناسه‌ها هم قابلِ حدس، هر کسی
/// (از جمله مدیر) می‌توانست با فرستادنِ <c>sessionKey=user:…</c> سبدِ دیگری را
/// ببیند. حالا:
/// </para>
/// <list type="bullet">
///   <item>کاربرِ واردشده: کلید **همیشه** از توکن ساخته می‌شود؛ کلیدِ کلاینت فقط
///   می‌تواند سبدِ مهمانِ *خودش* را (ردیف‌هایِ بدونِ صاحب) به آن اضافه کند.</item>
///   <item>مهمان: کلید باید شکلِ معتبر داشته باشد (۸ تا ۶۴ نویسهٔ لاتین/رقم/خط‌تیره)
///   و هرگز با <c>user:</c> شروع نشود. بی‌کلید = سبدِ خالی، نه سبدِ مشترکِ همه.</item>
///   <item>نقش هیچ امتیازی نمی‌دهد: مدیر هم فقط سبدِ خودش را دارد.</item>
/// </list>
/// </summary>
public static class CartSession
{
    /// <summary>پیشوندِ کلیدِ کاربرِ واردشده — برایِ کلاینت رزرو شده است.</summary>
    public const string UserPrefix = "user:";

    /// <summary>کلیدِ ثابتی که نسخه‌هایِ قدیمیِ کلاینت برایِ همه می‌فرستادند.</summary>
    public const string LegacyKey = "demo";

    /// <summary>کلیدِ سبدِ یک کاربرِ واردشده — تنها منبعِ هویتِ سبدِ او.</summary>
    public static string ForUser(Guid userId) => UserPrefix + userId.ToString("N");

    /// <summary>
    /// کلیدِ معتبرِ سبدِ مهمان، یا <c>null</c> اگر کلاینت کلیدِ ناالمعتبر/رزروشده بفرستد.
    /// </summary>
    public static string? GuestKey(string? clientKey)
    {
        var key = clientKey?.Trim();

        if (string.IsNullOrEmpty(key)) return null;
        if (key.Length is < 8 or > 64) return null;
        if (key.Equals(LegacyKey, StringComparison.OrdinalIgnoreCase)) return null;
        if (key.StartsWith(UserPrefix, StringComparison.OrdinalIgnoreCase)) return null;

        foreach (var ch in key)
            if (!char.IsAsciiLetterOrDigit(ch) && ch is not ('-' or '_'))
                return null;

        return key;
    }

    /// <summary>کلیدی که ردیف‌هایِ تازه با آن نوشته می‌شوند (کاربر ← از توکن، مهمان ← کلیدِ خودش).</summary>
    public static string? WriteKey(string? clientKey, Guid? userId)
        => userId is { } id && id != Guid.Empty ? ForUser(id) : GuestKey(clientKey);

    /// <summary>کلیدِ مهمان برایِ خواندنِ ردیف‌هایِ بدونِ صاحب (ادغامِ سبدِ پیش از ورود).</summary>
    public static string? GuestReadKey(string? clientKey) => GuestKey(clientKey);

    /// <summary>سبدی که با این درخواست قابلِ نوشتن است؛ وگرنه خطایِ روشن.</summary>
    public static string RequireWriteKey(string? clientKey, Guid? userId)
        => WriteKey(clientKey, userId)
           ?? throw new Common.BadRequestException(
               "سبدِ خرید به شناسهٔ نشست نیاز دارد؛ صفحه را دوباره باز کنید.",
               "session_key_required");
}
