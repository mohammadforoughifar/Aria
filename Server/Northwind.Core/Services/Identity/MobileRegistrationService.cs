using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Northwind.Core.Mapping;
using Northwind.Core.Models.Account;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Messaging;
using Northwind.Core.Services.Security;
using Northwind.Data.Entities.Identity;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Identity;

public sealed class MobileRegistrationService(
    NorthwindDbContext db, IAuthSecurityService security, ISmsSender sender,
    IPasswordHasher hasher, ITokenService tokens, IHttpContextAccessor http,
    IHostEnvironment environment, IConfiguration config)
{
    public async Task<MobileCodeRequestResult> RequestAsync(string rawPhone, CancellationToken ct)
    {
        var phone = SmsPhone.Normalize(rawPhone) ?? throw new BadRequestException("شمارهٔ موبایل معتبر وارد کنید.", "invalid_mobile");
        // A development stub is explicit and never enabled outside Development.
        var useDevCode = environment.IsDevelopment() && config.GetValue<bool>("AuthSecurity:EnableDevelopmentSmsCode");
        var settings = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (!useDevCode && (settings is null || !settings.SmsEnabled || string.IsNullOrWhiteSpace(settings.SmsApiKey)))
            throw new BadRequestException("ارسال پیامک در حال حاضر فعال نیست؛ لطفاً بعداً تلاش کنید.", "sms_unavailable");

        var challenge = security.IssuePasswordResetChallenge(Key(phone), ClientIp(), Guid.Empty);
        if (!useDevCode)
        {
            var pattern = config["Sms:OtpPattern"]?.Trim();
            var result = await sender.SendAsync(new SmsSendRequest(phone, pattern,
                $"کد تأیید فروغ آریا پارسیان: {challenge.Code}", new[] { challenge.Code }, settings?.SmsSenderNumber), ct);
            if (!result.Success)
            {
                security.CancelResetChallenge(Key(phone), challenge.Code);
                throw new BadRequestException("ارسال پیامک انجام نشد؛ تنظیمات سرویس پیامک را بررسی کنید یا بعداً تلاش کنید.", "sms_send_failed");
            }
        }
        return new MobileCodeRequestResult(useDevCode ? "حالت آزمایشی: کد پیامک در همین صفحه نمایش داده می‌شود." : "کد تأیید به شمارهٔ شما ارسال شد.",
            challenge.CooldownSeconds, challenge.ExpiresInSeconds, useDevCode ? challenge.Code : null);
    }

    public async Task<AuthResultViewModel> VerifyAsync(string rawPhone, string rawCode, CancellationToken ct)
    {
        var phone = SmsPhone.Normalize(rawPhone) ?? throw new BadRequestException("شمارهٔ موبایل معتبر وارد کنید.", "invalid_mobile");
        var code = new string(rawCode.Trim().Select(c => c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c).ToArray());
        if (code.Length != 6 || code.Any(c => c < '0' || c > '9'))
            throw new BadRequestException("کد تأیید باید شش رقم باشد.", "invalid_code_format");
        // Consume atomically under the existing security service lock, separate from reset codes.
        security.VerifyAndConsumeResetCode(Key(phone), code, ClientIp());
        var user = await db.Users.FirstOrDefaultAsync(u => u.VerifiedPhone == phone, ct);
        if (user is null)
        {
            // Never claim existing legacy accounts just because an unverified phone matches.
            var legacyPhones = await db.Users.AsNoTracking().Where(u => u.Phone != null && u.Phone != "")
                .Select(u => u.Phone).ToListAsync(ct);
            if (legacyPhones.Any(p => SmsPhone.Normalize(p) == phone))
                throw new ConflictException("این شماره در حساب دیگری ثبت شده است؛ برای ورود از روش قبلی یا پشتیبانی استفاده کنید.", "phone_already_used");
            user = new User
            {
                Phone = phone, VerifiedPhone = phone, Email = null, FullName = "کاربر",
                PasswordHash = hasher.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))),
                Role = Role.Customer, LastLoginAt = DateTime.UtcNow
            };
            db.Users.Add(user);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { throw new ConflictException("ثبت حساب انجام نشد؛ دوباره کد درخواست کنید.", "mobile_registration_conflict"); }
        }
        else
        {
            if (user.Locked) throw new ForbiddenException("حساب شما قفل شده است. با پشتیبانی تماس بگیرید.");
            user.LastLoginAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        var (token, expires) = tokens.Create(user);
        return new AuthResultViewModel(user.ToViewModel(), token, expires);
    }

    private static string Key(string phone) => "mobile-registration:" + phone;
    private string? ClientIp() => http.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
