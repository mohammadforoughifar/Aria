// ارسالِ پیامک با کاوه‌نگار (دورِ ۴۱).
//
// دو مسیر:
//   · الگویی (verify/lookup): وقتی «کدِ الگو» در پنل پر شده باشد. پیامکِ خدماتی
//     با متنِ تأییدشده در سامانهٔ کاوه‌نگار می‌رود — همان چیزی که خطوطِ خدماتی
//     اجازه می‌دهند.
//   · متنی (sms/send): وقتی کدِ الگو خالی است. برایِ راه‌اندازیِ اولیه و آزمایش
//     خوب است، ولی برایِ ارسالِ انبوه خطِ خدماتی ممکن است متنِ آزاد را نپذیرد.
//
// هر خطا به SmsSendResult.Fail تبدیل می‌شود؛ این کلاس هرگز استثنا پرتاب نمی‌کند
// (به‌جز لغوِ درخواست) تا جریانِ سفارش/تیکت نشکند.

using Northwind.Core.Services.Messaging;
using Northwind.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Northwind.Api.Messaging;

public sealed class KavenegarSmsSender : ISmsSender
{
    /// <summary>نشانیِ پایه؛ در appsettings قابلِ تغییر است (Sms:BaseUrl).</summary>
    private const string DefaultBaseUrl = "https://api.kavenegar.com/v1/";

    private readonly HttpClient _http;
    private readonly NorthwindDbContext _db;
    private readonly ILogger<KavenegarSmsSender> _logger;
    private readonly IConfiguration _configuration;

    public KavenegarSmsSender(HttpClient http, NorthwindDbContext db,
        ILogger<KavenegarSmsSender> logger, IConfiguration configuration)
    {
        _http = http;
        _db = db;
        _logger = logger;
        _configuration = configuration;
    }

    public string Provider => "kavenegar";

    public async Task<SmsSendResult> SendAsync(SmsSendRequest request, CancellationToken ct = default)
    {
        if (_configuration.GetValue<bool>("KavenegarSms:SdkSendEnabled"))
            return SmsSendResult.Fail("ارسال با SDK در این پروژه پیاده‌سازی نشده است؛ SdkSendEnabled را false بگذارید.");

        var settings = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var apiKey = settings?.SmsApiKey?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey))
            return SmsSendResult.Skip("کلیدِ API کاوه‌نگار ثبت نشده است.");

        var receptor = SmsPhone.Normalize(request.Receptor);
        if (receptor is null)
            return SmsSendResult.Skip("شمارهٔ گیرنده معتبر نیست.");

        var baseUrl = _configuration["Sms:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = DefaultBaseUrl;
        if (!baseUrl.EndsWith('/')) baseUrl += "/";

        var url = string.IsNullOrWhiteSpace(request.PatternCode)
            ? KavenegarProtocol.PlainUrl(baseUrl, apiKey, receptor,
                settings?.SmsSenderNumber?.Trim() ?? _configuration["Sms:SenderNumber"],
                request.Message)
            : KavenegarProtocol.PatternUrl(baseUrl, apiKey, receptor, request.PatternCode!, request.Tokens);

        if (url is null)
            return SmsSendResult.Skip("خطِ فرستنده تنظیم نشده است.");

        try
        {
            using var response = await _http.GetAsync(url, ct);

            // کاوه‌نگار خطاها را هم با ۲۰۰/۴۰۳ و بدنهٔ JSON برمی‌گرداند؛ بدنه را می‌خوانیم.
            var json = await response.Content.ReadAsStringAsync(ct);
            return KavenegarProtocol.Parse(json, response.StatusCode);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // HttpClient exceptions may contain the URL, including the API key.
            _logger.LogWarning("ارتباط با کاوه‌نگار برقرار نشد ({ErrorType}).", ex.GetType().Name);
            return SmsSendResult.Fail("ارتباط با سرویس‌دهندهٔ پیامک برقرار نشد.");
        }
    }

}
