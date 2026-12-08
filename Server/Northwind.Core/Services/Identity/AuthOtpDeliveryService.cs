using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Messaging;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Identity;

/// <summary>ارسال کد تأیید، مستقل از الگوهای سفارش و بدون ثبت کد یا اطلاعات محرمانه در لاگ.</summary>
public sealed class AuthOtpDeliveryService(
    NorthwindDbContext db, ISmsSender sender, IConfiguration config,
    IHostEnvironment environment, ILogger<AuthOtpDeliveryService> logger)
{
    public bool DevelopmentStub => environment.IsDevelopment()
        && config.GetValue<bool>("AuthSecurity:EnableDevelopmentSmsCode");

    public async Task EnsureAvailableAsync(CancellationToken ct)
    {
        if (DevelopmentStub) return;
        var settings = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is null || !settings.SmsEnabled || string.IsNullOrWhiteSpace(settings.SmsApiKey)
            || settings.SmsSdkSendEnabled == true || string.IsNullOrWhiteSpace(config["Sms:OtpPattern"]))
        {
            logger.LogWarning("OTP SMS unavailable: check SMS enablement, API key, REST mode and approved Sms:OtpPattern.");
            throw new BadRequestException("سرویس کد تأیید موقتاً در دسترس نیست؛ لطفاً بعداً تلاش کنید.", "sms_unavailable");
        }
    }

    public async Task<bool> SendAsync(string phone, string code, CancellationToken ct)
    {
        if (DevelopmentStub) return true;
        try
        {
            var result = await sender.SendAsync(new SmsSendRequest(phone, config["Sms:OtpPattern"]!.Trim(),
                "", new[] { code }, null), ct);
            if (!result.Success)
                logger.LogWarning("OTP SMS request failed (provider status {ProviderCode}). Check OTP template and provider configuration.", result.ProviderCode);
            return result.Success;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogWarning("OTP SMS request failed ({ErrorType}).", ex.GetType().Name);
            return false;
        }
    }
}
