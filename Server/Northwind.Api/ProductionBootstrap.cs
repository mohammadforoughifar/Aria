using Microsoft.EntityFrameworkCore;
using Northwind.Core.Services.Security;
using Northwind.Data.Entities.Identity;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Api;

/// <summary>
/// بوت‌استرپِ اولین ادمین روی پایگاه‌دادهٔ خالی (فاز ۶).
///
/// در تولید دادهٔ نمایشی ساخته نمی‌شود (فاز ۵)، پس برای اولین ورود باید یک
/// حساب مدیر واقعی وجود داشته باشد — بدون این‌که DemoSeeder یا حساب نمونه‌ای
/// با رمز معلوم وارد صحنه شود. اپراتور ایمیل و رمز را از متغیر محیطی می‌دهد:
///
///   Auth__InitialAdminEmail , Auth__InitialAdminPassword (حداقل ۱۲ نویسه)
///   Auth__InitialAdminName , Auth__InitialAdminCompany (اختیاری)
///
/// همان مقادیر با پیشوند NORTHWIND_INITIAL_ADMIN_* هم خوانده می‌شوند.
/// رفتار: اگر کاربری با آن ایمیل از قبل باشد هیچ‌چیز تغییر نمی‌کند (رمز یا
/// نقش هرگز با env بازنویسی نمی‌شود)؛ اگر فقط یکی از دو متغیر اصلی ست شده
/// باشد، پیکربندی ناقص است و برنامه fail-fast متوقف می‌شود.
/// </summary>
public static class InitialAdminBootstrap
{
    public static async Task EnsureAsync(NorthwindDbContext db, IPasswordHasher hasher,
        IConfiguration config, ILogger logger, CancellationToken ct = default)
    {
        var email = First(config["Auth:InitialAdminEmail"],
                Environment.GetEnvironmentVariable("NORTHWIND_INITIAL_ADMIN_EMAIL"))
            ?.Trim().ToLowerInvariant();
        var password = First(config["Auth:InitialAdminPassword"],
            Environment.GetEnvironmentVariable("NORTHWIND_INITIAL_ADMIN_PASSWORD"));
        var name = First(config["Auth:InitialAdminName"],
            Environment.GetEnvironmentVariable("NORTHWIND_INITIAL_ADMIN_NAME"));
        var company = First(config["Auth:InitialAdminCompany"],
            Environment.GetEnvironmentVariable("NORTHWIND_INITIAL_ADMIN_COMPANY"));

        // هیچ‌یک ست نشده: بوت‌استرپ خاموش است (حالت عادی بعد از اولین اجرا).
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
            return;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)
            || !email.Contains('@') || password.Length < 12)
        {
            Console.Error.WriteLine(
                "✖ بوت‌استرپ اولین ادمین ناقص است: Auth__InitialAdminEmail و Auth__InitialAdminPassword (حداقل ۱۲ نویسه) هر دو لازم‌اند؛ " +
                "یا هر دو را حذف کنید تا بوت‌استرپ خاموش شود.");
            Environment.Exit(1);
        }

        var exists = await db.Users.AnyAsync(
            u => u.Email != null && u.Email.ToLower() == email, ct);
        if (exists)
        {
            logger.LogInformation(
                "بوت‌استرپ ادمین: کاربری با ایمیل {Email} از قبل هست؛ رد شد (رمز یا نقش تغییری نمی‌کند).", email);
            return;
        }

        db.Users.Add(new User
        {
            Email = email,
            FullName = string.IsNullOrWhiteSpace(name) ? "مدیر سامانه" : name.Trim(),
            PasswordHash = hasher.Hash(password),
            Role = Role.Admin,
            AccountType = AccountType.Organization,
            Company = string.IsNullOrWhiteSpace(company) ? null : company.Trim(),
            Country = "Iran"
        });
        await db.SaveChangesAsync(ct);
        logger.LogInformation(
            "بوت‌استرپ ادمین: حساب مدیر {Email} ساخته شد. رمز را بعد از اولین ورود تغییر دهید و متغیرهای بوت‌استرپ را از محیط حذف کنید.", email);
    }

    private static string? First(string? a, string? b) => !string.IsNullOrWhiteSpace(a) ? a : b;
}
