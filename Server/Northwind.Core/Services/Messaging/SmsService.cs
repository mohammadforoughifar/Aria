// منطقِ کاریِ پیامک (دورِ ۴۱).
//
// قاعده‌هایِ سخت:
//   ۱) خطایِ پیامک **هرگز** به مسیرِ کاری برنمی‌گردد. ثبتِ سفارش باید موفق بمانَد
//      حتی اگر کاوه‌نگار در دسترس نباشد؛ همهٔ ارسال‌ها در try/catch‌اند.
//   ۲) هر تلاش در SmsLogs ثبت می‌شود: به که، چه متنی، چه وضعیتی، و اگر نشد چرا.
//   ۳) خاموشیِ کلیدِ سراسری (SmsEnabled=false) هیچ ردیفی نمی‌سازد؛ حالتِ عمدی است.
//   ۴) کلیدِ API هرگز از APIِ عمومی برنمی‌گردد و در پاسخِ پنل هم ماسک است.

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Northwind.Core.Mapping;
using Northwind.Core.Services.Common;
using Northwind.Core.Models.Common;
using Northwind.Data.Entities.Content;
using Northwind.Data.Entities.Support;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Messaging;

public interface ISmsService
{
    /* ---- پنلِ مدیر ---- */
    Task<SmsSettingsViewModel> SettingsAsync(CancellationToken ct = default);
    Task<SmsSettingsViewModel> UpdateSettingsAsync(SmsSettingsInput input, CancellationToken ct = default);
    Task<IReadOnlyList<SmsTemplateViewModel>> TemplatesAsync(CancellationToken ct = default);
    Task<SmsTemplateViewModel> UpdateTemplateAsync(Guid id, SmsTemplateInput input, CancellationToken ct = default);
    Task<PagedViewModel<SmsLogViewModel>> LogsAsync(ListQuery query, CancellationToken ct = default);
    Task<SmsTestResultViewModel> SendTestAsync(SmsTestInput input, CancellationToken ct = default);

    /* ---- رویدادهایِ کاری ---- */
    Task NotifyOrderPlacedAsync(Guid userId, string? mobile, string? name,
        string orderNumber, decimal totalToman, CancellationToken ct = default);

    Task NotifyConsultRequestAsync(string? mobile, string name, string topic, CancellationToken ct = default);

    Task NotifyDemoRequestAsync(string? mobile, string name, string topic, CancellationToken ct = default);

    /// <summary>درخواستِ آموزش: تأییدِ ثبت برایِ مشتری + خبر برایِ مدیر.</summary>
    Task NotifyTrainingRequestAsync(string? mobile, string name, string topic, string reference,
        CancellationToken ct = default);
}

/// <summary>یک‌جا کردنِ شمارهٔ موبایل — همه‌جا یک شکل داشته باشیم.</summary>
public static class SmsPhone
{
    /// <summary>
    /// نرمال‌سازی به <c>09xxxxxxxxx</c>: ارقامِ فارسی و عربی به لاتین، حذفِ
    /// فاصله/خط‌تیره، و تبدیلِ پیشوندهایِ <c>+98</c>، <c>0098</c> و <c>98</c>.
    /// خروجیِ null یعنی شمارهٔ معتبری نیست و پیامکی نباید رفت.
    /// </summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        Span<char> digits = stackalloc char[raw.Length];
        var count = 0;
        foreach (var ch in raw)
        {
            if (ch is >= '0' and <= '9') digits[count++] = ch;
            else if (ch is >= '\u06F0' and <= '\u06F9') digits[count++] = (char)('0' + (ch - '\u06F0')); // ۰-۹
            else if (ch is >= '\u0660' and <= '\u0669') digits[count++] = (char)('0' + (ch - '\u0660')); // ٠-٩
        }

        if (count == 0) return null;
        var value = new string(digits[..count]);

        // ۰۹۱۲… / 0912… — شکلِ درستِ ایران‌سلولی
        if (value.Length == 11 && value.StartsWith("09", StringComparison.Ordinal)) return value;

        // 9121234567 — بدونِ صفرِ ابتدایی
        if (value.Length == 10 && value[0] == '9') return "0" + value;

        // 989121234567 / 00989121234567 — با کدِ کشور
        if (value.StartsWith("0098", StringComparison.Ordinal)) value = value[4..];
        else if (value.StartsWith("98", StringComparison.Ordinal) && value.Length == 12) value = value[2..];

        // هر چیزِ دیگری (تلفنِ ثابت، کوتاه، ناقص) شمارهٔ موبایل نیست.
        return value.Length == 10 && value[0] == '9' ? "0" + value : null;
    }

    /// <summary>نمایشِ ماسک‌شده برایِ لاگ/پنل: <c>0912••••789</c>.</summary>
    public static string Mask(string? phone)
    {
        var value = Normalize(phone);
        if (value is null) return string.IsNullOrWhiteSpace(phone) ? "—" : phone!;
        return value.Length <= 7 ? value : value[..4] + "••••" + value[^3..];
    }
}

public sealed class SmsService : ISmsService
{
    private readonly NorthwindDbContext _db;
    private readonly ISmsSender _sender;
    private readonly ILogger<SmsService> _logger;
    private readonly IConfiguration _configuration;

    public SmsService(NorthwindDbContext db, ISmsSender sender, ILogger<SmsService> logger, IConfiguration configuration)
    {
        _db = db;
        _sender = sender;
        _logger = logger;
        _configuration = configuration;
    }

    /* ============================== پنلِ مدیر ============================== */

    public async Task<SmsSettingsViewModel> SettingsAsync(CancellationToken ct = default)
    {
        var s = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (s is null) return new SmsSettingsViewModel(false, "kavenegar", false, "", "", "", null, false);

        return new SmsSettingsViewModel(
            s.SmsEnabled,
            string.IsNullOrWhiteSpace(s.SmsProvider) ? "kavenegar" : s.SmsProvider,
            !string.IsNullOrWhiteSpace(s.SmsApiKey),
            MaskKey(s.SmsApiKey),
            s.SmsSenderNumber ?? "",
            s.SmsAdminNumber ?? "",
            s.UpdatedAt,
            s.SmsSdkSendEnabled ?? false);
    }

    public async Task<SmsSettingsViewModel> UpdateSettingsAsync(SmsSettingsInput input, CancellationToken ct = default)
    {
        var settings = await _db.SiteSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new SiteSettings { Id = SiteSettings.SingletonId };
            _db.SiteSettings.Add(settings);
        }

        settings.SmsEnabled = input.Enabled;
        if (input.SdkSendEnabled.HasValue)
            settings.SmsSdkSendEnabled = input.SdkSendEnabled.Value;

        // کلیدِ خالی = «دست نزن»؛ این‌طور پنل می‌تواند بقیهٔ فیلدها را ذخیره کند
        // بدونِ این‌که کلیدِ ماسک‌شده را بشناسد.
        if (!string.IsNullOrWhiteSpace(input.ApiKey) && !input.ApiKey.Contains('•'))
            settings.SmsApiKey = input.ApiKey.Trim();

        settings.SmsSenderNumber = Clean(input.SenderNumber);
        settings.SmsAdminNumber = SmsPhone.Normalize(input.AdminNumber) ?? Clean(input.AdminNumber);
        settings.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        await EnsureTemplatesAsync(ct);   // اگر پایگاه‌دادهٔ قدیمی است، الگوها ساخته شوند

        return await SettingsAsync(ct);
    }

    public async Task<IReadOnlyList<SmsTemplateViewModel>> TemplatesAsync(CancellationToken ct = default)
    {
        await EnsureTemplatesAsync(ct);

        var items = await _db.SmsTemplates.AsNoTracking()
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Title)
            .ToListAsync(ct);

        return items.Select(ToViewModel).ToList();
    }

    public async Task<SmsTemplateViewModel> UpdateTemplateAsync(Guid id, SmsTemplateInput input, CancellationToken ct = default)
    {
        var template = await _db.SmsTemplates.FirstOrDefaultAsync(t => t.Id == id, ct)
                       ?? throw new NotFoundException("الگویِ پیامک", id);

        /* نامِ الگو و متنش **از سورس** می‌آید (SmsTemplateCatalog) و پنل آن‌ها را
           عوض نمی‌کند؛ وگرنه مقدارِ دستی با هم‌گام‌سازیِ راه‌اندازی یک‌بار
           بازنویسی می‌شد و رفتار غیرقابلِ پیش‌بینی می‌شد. تنها کلیدی که پنل
           نگه می‌دارد «فعال/غیرفعال» است. */
        template.IsActive = input.IsActive;
        template.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return ToViewModel(template);
    }

    public async Task<PagedViewModel<SmsLogViewModel>> LogsAsync(ListQuery query, CancellationToken ct = default)
    {
        var q = _db.SmsLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(l => EF.Functions.Like(l.To, $"%{s}%")
                          || EF.Functions.Like(l.TemplateKey, $"%{s}%")
                          || EF.Functions.Like(l.Reference ?? "", $"%{s}%"));
        }

        return await q.OrderByDescending(l => l.CreatedAt)
                      .ToPagedAsync(query, l => new SmsLogViewModel(
                          l.Id, SmsPhone.Mask(l.To), l.TemplateKey,
                          SmsTemplateCatalog.TitleOf(l.TemplateKey),
                          l.PatternCode, l.Body, l.Status, l.Error,
                          l.ProviderMessageId, l.Reference, l.CreatedAt), ct);
    }

    public async Task<SmsTestResultViewModel> SendTestAsync(SmsTestInput input, CancellationToken ct = default)
    {
        var settings = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is null || !settings.SmsEnabled)
            return new(false, true, "پیامک خاموش است؛ اول کلیدِ سراسری را روشن کنید.", null);

        if (string.IsNullOrWhiteSpace(settings.SmsApiKey))
            return new(false, true, "کلیدِ API ثبت نشده است.", null);

        var receptor = SmsPhone.Normalize(input.Phone);
        if (receptor is null)
            return new(false, true, "شمارهٔ موبایل معتبر نیست (نمونه: ۰۹۱۲۱۲۳۴۵۶۷).", null);

        var templateKey = string.IsNullOrWhiteSpace(input.TemplateKey)
            ? SmsTemplateCatalog.OrderCustomer : input.TemplateKey.Trim();
        var template = await _db.SmsTemplates.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Key == templateKey, ct);
        if (template is null || !template.IsActive || string.IsNullOrWhiteSpace(template.PatternCode))
            return new(false, true, "الگوی فعال و معتبر برای آزمایش انتخاب کنید.", null);

        var context = new SmsContext(
            Name: "کاربرِ آزمایشی",
            Reference: "TEST-1001",
            Amount: 1_250_000,
            Phone: receptor,
            Topic: "آزمایشِ سامانه",
            StoreName: settings.SiteName);

        var body = Render(template.Body, context, template.Key);

        var result = await SafeSendAsync(new SmsSendRequest(
            receptor,
            template.PatternCode.Trim(),
            body,
            BuildTokens(template.Key, context),
            settings.SmsSenderNumber), ct);

        await LogAsync(receptor, template.Key, template.PatternCode, body,
            settings, result, null, "test", ct);

        return new SmsTestResultViewModel(
            result.Success,
            result.Skipped,
            result.Success ? "درخواست پیامک آزمایشی توسط کاوه‌نگار پذیرفته شد؛ تحویل را در گوشی یا پنل بررسی کنید." : (result.Error ?? "ارسال ناموفق بود."),
            result.MessageId);
    }

    /* ============================== رویدادها ============================== */

    public async Task NotifyOrderPlacedAsync(Guid userId, string? mobile, string? name,
        string orderNumber, decimal totalToman, CancellationToken ct = default)
    {
        try
        {
            var settings = await ActiveSettingsAsync(ct);
            if (settings is null) return;

            var store = settings.SiteName;
            var context = new SmsContext(name, orderNumber, totalToman, mobile, "سفارش", store);

            await SendByKeyAsync(SmsTemplateCatalog.OrderCustomer, settings, mobile, context, userId, orderNumber, ct);
            await SendByKeyAsync(SmsTemplateCatalog.OrderAdmin, settings, settings.SmsAdminNumber, context, null, orderNumber, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "پیامکِ ثبتِ سفارش {OrderNumber} ناموفق بود.", orderNumber);
        }
    }

    public async Task NotifyConsultRequestAsync(string? mobile, string name, string topic, CancellationToken ct = default)
    {
        try
        {
            var settings = await ActiveSettingsAsync(ct);
            if (settings is null) return;

            var context = new SmsContext(name, "-", null, mobile, topic, settings.SiteName);

            // پیامکِ تأیید فقط اگر مشتری شماره داده باشد؛ خبرِ مدیر همیشه.
            await SendByKeyAsync(SmsTemplateCatalog.ConsultCustomer, settings, mobile, context, null, null, ct);
            await SendByKeyAsync(SmsTemplateCatalog.ConsultAdmin, settings, settings.SmsAdminNumber, context, null, null, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "پیامکِ درخواستِ مشاوره ناموفق بود.");
        }
    }

    public async Task NotifyDemoRequestAsync(string? mobile, string name, string topic, CancellationToken ct = default)
    {
        try
        {
            var settings = await ActiveSettingsAsync(ct);
            if (settings is null) return;

            var context = new SmsContext(name, "-", null, mobile, topic, settings.SiteName);

            await SendByKeyAsync(SmsTemplateCatalog.DemoCustomer, settings, mobile, context, null, null, ct);
            await SendByKeyAsync(SmsTemplateCatalog.DemoAdmin, settings, settings.SmsAdminNumber, context, null, null, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "پیامکِ درخواستِ دمو ناموفق بود.");
        }
    }

    public async Task NotifyTrainingRequestAsync(string? mobile, string name, string topic, string reference,
        CancellationToken ct = default)
    {
        try
        {
            var settings = await ActiveSettingsAsync(ct);
            if (settings is null) return;

            var context = new SmsContext(name, reference, null, mobile, topic, settings.SiteName);

            // تأییدِ ثبت برایِ خودِ متقاضی (کاربر یا مهمان) و خبر برایِ آکادمی.
            await SendByKeyAsync(SmsTemplateCatalog.TrainingCustomer, settings, mobile, context, null, reference, ct);
            await SendByKeyAsync(SmsTemplateCatalog.TrainingAdmin, settings, settings.SmsAdminNumber, context, null, reference, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "پیامکِ درخواستِ آموزش {Reference} ناموفق بود.", reference);
        }
    }

    /* ============================== درون‌سازمانی ============================== */

    /// <summary>تنظیماتِ آماده‌به‌کار: روشن + کلید + (برایِ مشتری) اعتبار. null = دست نزن.</summary>
    private async Task<SiteSettings?> ActiveSettingsAsync(CancellationToken ct)
    {
        var settings = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is null) return null;
        if (!settings.SmsEnabled) return null;
        if (string.IsNullOrWhiteSpace(settings.SmsApiKey)) return null;
        return settings;
    }

    private async Task SendByKeyAsync(string key, SiteSettings settings, string? rawReceptor,
        SmsContext context, Guid? userId, string? reference, CancellationToken ct)
    {
        var template = await _db.SmsTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Key == key, ct);
        if (template is null || !template.IsActive) return;

        var receptor = SmsPhone.Normalize(rawReceptor);
        if (receptor is null)
        {
            // شماره نبود/نامعتبر بود: یک ردیفِ skipped تا مدیر بداند چرا پیامکی نرفت.
            await LogAsync(rawReceptor ?? "—", key, template.PatternCode,
                Render(template.Body, context, key), settings,
                SmsSendResult.Skip("شمارهٔ موبایل معتبر موجود نیست."), userId, reference, ct);
            return;
        }

        var body = Render(template.Body, context, key);

        var result = await SafeSendAsync(new SmsSendRequest(
            receptor,
            string.IsNullOrWhiteSpace(template.PatternCode) ? null : template.PatternCode.Trim(),
            body,
            BuildTokens(key, context),
            settings.SmsSenderNumber), ct);

        await LogAsync(receptor, key, template.PatternCode, body, settings, result, userId, reference, ct);
    }

    /// <summary>ارسال با محافظ: خطایِ شبکه/سرویس به نتیجهٔ ناموفق تبدیل می‌شود، نه استثنا.</summary>
    private async Task<SmsSendResult> SafeSendAsync(SmsSendRequest request, CancellationToken ct)
    {
        try
        {
            return await _sender.SendAsync(request, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ارسالِ پیامک به {Receptor} ناموفق بود.", SmsPhone.Mask(request.Receptor));
            return SmsSendResult.Fail(ex.Message);
        }
    }

    private async Task LogAsync(string receptor, string key, string? patternCode, string body,
        SiteSettings settings, SmsSendResult result, Guid? userId, string? reference, CancellationToken ct)
    {
        try
        {
            _db.SmsLogs.Add(new SmsLog
            {
                To = SmsPhone.Normalize(receptor) ?? receptor,
                TemplateKey = key,
                PatternCode = Clean(patternCode),
                Body = Trim(body, 600),
                Provider = string.IsNullOrWhiteSpace(settings.SmsProvider) ? _sender.Provider : settings.SmsProvider,
                Status = result.Success ? "sent" : result.Skipped ? "skipped" : "failed",
                ProviderMessageId = result.MessageId,
                Error = Trim(result.Error, 600),
                UserId = userId,
                Reference = Trim(reference, 64)
            });

            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            // ثبتِ لاگ هم نباید چیزی را بشکند.
            _logger.LogWarning(ex, "ثبتِ گزارشِ پیامک ناموفق بود.");
        }
    }

    /* ------------------------------ الگوها ------------------------------ */

    /// <summary>الگوهایِ شش‌گانه را اگر نبودند می‌سازد (بی‌خطر و تکرارپذیر).</summary>
    public Task EnsureTemplatesAsync(CancellationToken ct = default) => SmsTemplatesSeeder.EnsureAsync(_db, _configuration, ct);

    private static SmsTemplateViewModel ToViewModel(SmsTemplate t) =>
        new(t.Id, t.Key, t.Title, t.Audience, t.PatternCode, t.Body, t.TokenHint, t.IsActive, t.UpdatedAt);

    /* --------------------------- متن و توکن‌ها --------------------------- */

    /// <summary>
    /// جای‌گذاریِ جای‌نگهدارها — همان متن برایِ ارسالِ متنی و برایِ لاگ.
    /// هم <c>{نام}</c>هایِ داخلی جای‌گذاری می‌شوند، هم <c>%token%</c>هایِ کاوه‌نگار
    /// (اگر متن عیناً از پنلِ کاوه‌نگار کپی شده باشد). برایِ شکلِ درصدی باید کلیدِ
    /// الگو را بدهید تا ترتیبِ پارامترها معلوم باشد.
    /// </summary>
    public static string Render(string? body, SmsContext context, string? templateKey = null)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";

        var rendered = body
            .Replace(SmsTemplateCatalog.Tokens.Name, context.Name ?? "مشتری", StringComparison.Ordinal)
            .Replace(SmsTemplateCatalog.Tokens.Reference, context.Reference ?? "-", StringComparison.Ordinal)
            .Replace(SmsTemplateCatalog.Tokens.Amount,
                context.Amount is null ? "-" : context.Amount.Value.ToString("N0"), StringComparison.Ordinal)
            .Replace(SmsTemplateCatalog.Tokens.Phone, context.Phone ?? "-", StringComparison.Ordinal)
            .Replace(SmsTemplateCatalog.Tokens.Topic, context.Topic ?? "-", StringComparison.Ordinal)
            .Replace(SmsTemplateCatalog.Tokens.Store,
                string.IsNullOrWhiteSpace(context.StoreName) ? "فروشگاه" : context.StoreName, StringComparison.Ordinal);

        // %token% … %token20% — فقط اگر ترتیبِ پارامترها را بدانیم.
        if (!string.IsNullOrWhiteSpace(templateKey))
        {
            var tokens = BuildTokens(templateKey, context);
            for (var i = 0; i < KavenegarTokens.Max; i++)
            {
                var value = i < tokens.Length && !string.IsNullOrWhiteSpace(tokens[i]) ? tokens[i]! : "-";
                rendered = rendered.Replace(KavenegarTokens.Placeholder(i), value, StringComparison.Ordinal);
            }
        }

        return rendered;
    }

    /// <summary>
    /// توکن‌هایِ کاوه‌نگار برایِ یک الگو — ترتیبش از <c>TokenOrder</c> همان الگو
    /// می‌آید (خانهٔ ۰ = token، ۱ = token2، ۲ = token3، ۳ = token10، ۴ = token20).
    /// پس تغییرِ متغیرهایِ یک الگو فقط ویرایشِ همان آرایه است، نه این تابع.
    /// </summary>
    private static string?[] BuildTokens(string key, SmsContext c)
    {
        var definition = SmsTemplateCatalog.Find(key);
        if (definition is null || definition.TokenOrder.Length == 0)
            return new[] { Clip(c.Name), Clip(c.Topic), null };

        var values = definition.TokenOrder.Select(placeholder => ValueOf(placeholder, c)).ToArray();

        // سقفِ کاوه‌نگار پنج پارامتر است؛ بیشتر از آن جایی برایِ فرستادن ندارد.
        return values.Length <= KavenegarTokens.Max ? values : values[..KavenegarTokens.Max];
    }

    /// <summary>مقدارِ هر جای‌نگهدار برایِ ارسالِ الگویی. همه به ۲۵ نویسه بریده می‌شوند.</summary>
    private static string? ValueOf(string placeholder, SmsContext c) => placeholder switch
    {
        // token/token2/token3 do not allow spaces: use the first name part.
        SmsTemplateCatalog.Tokens.Name => Clip(c.Name?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "مشتری"),
        SmsTemplateCatalog.Tokens.Reference => Clip(c.Reference),
        SmsTemplateCatalog.Tokens.Amount => Clip(c.Amount?.ToString("0", System.Globalization.CultureInfo.InvariantCulture)),
        SmsTemplateCatalog.Tokens.Phone => Clip(c.Phone),
        SmsTemplateCatalog.Tokens.Topic => Clip(c.Topic),
        SmsTemplateCatalog.Tokens.Store => Clip(c.StoreName),
        _ => null
    };

    private static string? Clip(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : (value.Length <= 25 ? value : value[..25]);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Trim(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : (value.Length <= max ? value : value[..max]);

    private static string MaskKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        return key.Length <= 4 ? "••••" : "••••" + key[^4..];
    }
}

/// <summary>داده‌هایِ یک پیام برایِ جای‌گذاری/توکن.</summary>
public sealed record SmsContext(
    string? Name, string? Reference, decimal? Amount, string? Phone, string? Topic, string? StoreName);
