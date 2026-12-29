using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Northwind.Core.Mapping;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Security;
using Northwind.Core.Services.Messaging;
using Northwind.Core.Models.Account;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Common;
using Northwind.Core.Models.Content;
using Northwind.Data.Entities.Identity;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Identity;

public interface IAccountService
{
    Task<AuthResultViewModel> RegisterAsync(RegisterInput input, CancellationToken ct = default);
    Task<AuthResultViewModel> LoginAsync(LoginInput input, CancellationToken ct = default);

    /// <summary>آیا پایگاه‌داده هنوز ادمینی ندارد و ساخت اولین مدیر لازم است؟</summary>
    Task<SetupStatusViewModel> SetupStatusAsync(string? configuredSetupToken, CancellationToken ct = default);

    /// <summary>ساخت اولین حساب مدیر (فقط وقتی هیچ ادمینی نیست) و صدور نشست.</summary>
    Task<AuthResultViewModel> SetupFirstAdminAsync(FirstAdminSetupInput input, string? configuredSetupToken, CancellationToken ct = default);
    Task<ForgotPasswordRequestResultViewModel> RequestPasswordResetAsync(ForgotPasswordRequestInput input, CancellationToken ct = default);
    Task<ResetPasswordResultViewModel> ResetPasswordAsync(ResetPasswordInput input, CancellationToken ct = default);

    Task<UserViewModel> MeAsync(Guid userId, CancellationToken ct = default);
    Task<UserViewModel> UpdateProfileAsync(Guid userId, UpdateProfileInput input, CancellationToken ct = default);
    Task ChangePasswordAsync(Guid userId, ChangePasswordInput input, CancellationToken ct = default);

    /// <summary>تصویرِ پروفایل را می‌گذارد یا (با null) پاک می‌کند.</summary>
    Task<UserViewModel> SetAvatarAsync(Guid userId, string? avatarUrl, CancellationToken ct = default);

    Task<CustomerOverviewViewModel> OverviewAsync(Guid userId, CancellationToken ct = default);

    /// <summary>فهرستِ کاربران؛ <paramref name="role"/> = فقط مشتری یا فقط مدیر (تهی = همه).</summary>
    Task<PagedViewModel<CustomerViewModel>> ListCustomersAsync(
        ListQuery query, Role? role = null, CancellationToken ct = default);

    /// <summary>ساختِ حسابِ مشتری از پنلِ مدیر (همراه با تجربه‌اش).</summary>
    Task<CustomerViewModel> CreateCustomerAsync(CreateCustomerInput input, CancellationToken ct = default);

    /// <summary>مدیر تصویرِ پروفایلِ مشتری را می‌گذارد یا (با null) برمی‌دارد.</summary>
    Task<CustomerViewModel> SetCustomerAvatarAsync(Guid id, string? avatarUrl, CancellationToken ct = default);

    Task<CustomerViewModel> UpdateCustomerAsync(Guid id, UpdateCustomerInput input, CancellationToken ct = default);
}

public sealed class AccountService : IAccountService
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly NorthwindDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;
    private readonly IAuthSecurityService _security;
    private readonly IHttpContextAccessor _http;
    private readonly ILogger<AccountService> _logger;
    private readonly AuthOtpDeliveryService _otp;

    public AccountService(
        NorthwindDbContext db,
        IPasswordHasher hasher,
        ITokenService tokens,
        IAuthSecurityService security,
        IHttpContextAccessor http,
        ILogger<AccountService> logger,
        AuthOtpDeliveryService otp)
    {
        _db = db;
        _hasher = hasher;
        _tokens = tokens;
        _security = security;
        _http = http;
        _logger = logger;
        _otp = otp;
    }

    /* ------------------------------ احراز هویت ------------------------------ */

    public async Task<AuthResultViewModel> RegisterAsync(RegisterInput input, CancellationToken ct = default)
    {
        var email = input.Email.Trim().ToLowerInvariant();

        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == email, ct);

        if (existing is not null)
        {
            // حسابی که با خریدِ مهمان ساخته شده ولی هنوز کسی واردش نشده است،
            // «بی‌صاحب» است. اگر همان ایمیل ثبت‌نام کند، همین حساب به او داده
            // می‌شود تا سفارش‌ها، فاکتورها و لایسنس‌هایِ خریدِ مهمان از دست نرود.
            var claimable = existing.Role == Role.Customer && existing.LastLoginAt is null;

            if (claimable)
            {
                existing.FullName = input.FullName.Trim();
                existing.PasswordHash = _hasher.Hash(input.Password);
                existing.Phone = existing.Phone ?? NormalizeOptionalPhone(input.Phone);
                existing.Company = existing.Company ?? input.Company;
                existing.Country = existing.Country ?? input.Country;
                existing.AccountType = input.AccountType;
                existing.EconomicCode = existing.EconomicCode ?? input.EconomicCode;
                existing.NationalId = existing.NationalId ?? input.NationalId;

                await _db.SaveChangesAsync(ct);

                var (claimToken, claimExpires) = _tokens.Create(existing);
                return new AuthResultViewModel(existing.ToViewModel(), claimToken, claimExpires);
            }

            throw new ConflictException("این ایمیل قبلاً ثبت شده است. وارد شوید یا رمزتان را بازیابی کنید.", "email_taken");
        }

        var user = new User
        {
            Email = email,
            FullName = input.FullName.Trim(),
            PasswordHash = _hasher.Hash(input.Password),
            Phone = NormalizeOptionalPhone(input.Phone),
            Company = input.Company,
            Country = input.Country,
            AccountType = input.AccountType,
            EconomicCode = input.EconomicCode,
            NationalId = input.NationalId,
            Role = Role.Customer
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        var (token, expiresAt) = _tokens.Create(user);
        return new AuthResultViewModel(user.ToViewModel(), token, expiresAt);
    }

    /// <summary>
    /// ورود با **ایمیل یا شمارهٔ موبایل** (دورِ ۷۱). شماره با همان قاعدهٔ کدِ بازیابی
    /// نرمال می‌شود (۰۹۱۲…، ‎+۹۸، ۹۸، ارقامِ فارسی) و در دیتابیس هم به همان شکل
    /// ذخیره شده است؛ برایِ دادهٔ قدیمی، مقایسه پس از نرمال‌سازی انجام می‌شود.
    /// </summary>
    public async Task<SetupStatusViewModel> SetupStatusAsync(string? configuredSetupToken, CancellationToken ct = default)
    {
        var hasAdmin = await _db.Users.AnyAsync(u => u.Role == Role.Admin, ct);
        return new SetupStatusViewModel(!hasAdmin, !string.IsNullOrWhiteSpace(configuredSetupToken));
    }

    public async Task<AuthResultViewModel> SetupFirstAdminAsync(FirstAdminSetupInput input, string? configuredSetupToken, CancellationToken ct = default)
    {
        // توکن راه‌اندازی (اگر در محیط ست شده باشد) جلوی تصاحب حساب مدیر توسط بازدیدکننده اول را می‌گیرد.
        if (!string.IsNullOrWhiteSpace(configuredSetupToken)
            && !string.Equals(input.SetupToken?.Trim(), configuredSetupToken.Trim(), StringComparison.Ordinal))
            throw new BadRequestException("توکنِ راه‌اندازی درست نیست.", "setup_token_invalid");

        if (await _db.Users.AnyAsync(u => u.Role == Role.Admin, ct))
            throw new BusinessRuleException("اولین حساب مدیر قبلاً ساخته شده است؛ با صفحهٔ ورود وارد شوید.", "setup_already_completed");

        var email = input.Email?.Trim().ToLowerInvariant() ?? "";
        if (string.IsNullOrWhiteSpace(input.FullName))
            throw new BadRequestException("نام و نام خانوادگی لازم است.", "full_name_required");
        if (!EmailValidator.IsValid(email))
            throw new BadRequestException("نشانیِ ایمیل معتبر نیست.", "invalid_email");
        if ((input.Password?.Length ?? 0) < 12)
            throw new BadRequestException("رمز عبور باید حداقل ۱۲ نویسه باشد.", "password_too_short");

        if (await _db.Users.AnyAsync(u => u.Email != null && u.Email.ToLower() == email, ct))
            throw new ConflictException("این ایمیل قبلاً ثبت شده است.", "email_taken");

        var user = new User
        {
            Email = email,
            FullName = input.FullName.Trim(),
            PasswordHash = _hasher.Hash(input.Password!),
            Role = Role.Admin,
            AccountType = AccountType.Organization,
            Country = "Iran",
            LastLoginAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("اولین حساب مدیر ({Email}) از صفحهٔ راه‌اندازی ساخته شد.", email);
        var (token, expiresAt) = _tokens.Create(user);
        return new AuthResultViewModel(user.ToViewModel(), token, expiresAt);
    }

    public async Task<AuthResultViewModel> LoginAsync(LoginInput input, CancellationToken ct = default)
    {
        var (identifier, isEmail) = ParseLoginIdentifier(input.RawIdentifier);
        var clientIp = ResolveClientIp();

        _security.EnsureLoginAllowed(identifier, clientIp);

        // در هر دو حالت، رمز همین‌جا بررسی می‌شود و حسابِ ناموفق «پیدا نشده» می‌مانَد
        // تا پیامِ خطا و شمارندهٔ تلاش برایِ ایمیل و شماره یکسان رفتار کند.
        User? user = null;

        if (isEmail)
        {
            var byEmail = await _db.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == identifier, ct);
            if (byEmail is not null && _hasher.Verify(input.Password, byEmail.PasswordHash))
                user = byEmail;
        }
        else
        {
            // چند حساب می‌توانند همان شماره را داشته باشند (مثلاً حسابِ ساخته‌شده با
            // خریدِ مهمان). رمز تعیین می‌کند کدام حساب؛ اگر چند رمز بخورد، فعال‌ترین.
            var candidates = await _db.Users
                .Where(u => u.Phone != null && u.Phone != "")
                .OrderByDescending(u => u.LastLoginAt ?? DateTime.MinValue)
                .ToListAsync(ct);

            user = candidates
                .Where(u => NormalizeMobileOrRaw(u.Phone) == identifier)
                .FirstOrDefault(u => _hasher.Verify(input.Password, u.PasswordHash));
        }

        // پیامِ یکسان برایِ «کاربر نیست» و «رمز غلط» — جلوگیری از شناساییِ حساب‌هایِ ثبت‌شده.
        if (user is null)
        {
            _security.RecordLoginFailure(identifier, clientIp);
            throw new BusinessRuleException("ایمیل یا شمارهٔ موبایل، یا رمزِ عبور درست نیست.", "invalid_credentials");
        }

        if (user.Locked)
            throw new ForbiddenException("حسابِ شما قفل شده است. با پشتیبانی تماس بگیرید.");

        _security.ResetLoginFailures(identifier, clientIp);
        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var (token, expiresAt) = _tokens.Create(user);
        return new AuthResultViewModel(user.ToViewModel(), token, expiresAt);
    }

    public async Task<ForgotPasswordRequestResultViewModel> RequestPasswordResetAsync(
        ForgotPasswordRequestInput input, CancellationToken ct = default)
    {
        var (normalizedIdentifier, isEmail) = ParseResetIdentifier(input.Identifier);
        var clientIp = ResolveClientIp();

        // Only a number previously verified by OTP may authorize a password reset.
        // Never trust an arbitrary editable profile phone or an unverified guest email.
        await _otp.EnsureAvailableAsync(ct);
        User? user;
        if (isEmail)
            user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(
                u => u.Email != null && u.Email.ToLower() == normalizedIdentifier && u.VerifiedPhone != null && !u.Locked, ct);
        else
            user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(
                u => u.VerifiedPhone == normalizedIdentifier && !u.Locked, ct);

        var phone = SmsPhone.Normalize(user?.VerifiedPhone);
        var challenge = _security.IssuePasswordResetChallenge(normalizedIdentifier, clientIp, phone is null ? null : user!.Id);
        if (phone is not null)
        {
            try
            {
                if (!await _otp.SendAsync(phone, challenge.Code, ct))
                    _security.CancelResetChallenge(normalizedIdentifier, challenge.Code);
            }
            catch
            {
                _security.CancelResetChallenge(normalizedIdentifier, challenge.Code);
                throw;
            }
        }

        // Identical response for existing and unknown accounts; never disclose codes in production.
        return new ForgotPasswordRequestResultViewModel(
            "اگر حساب دارای موبایل تأییدشده باشد، کد برای آن شماره ارسال می‌شود. در صورت عدم دریافت، با پشتیبانی تماس بگیرید.",
            challenge.CooldownSeconds,
            challenge.ExpiresInSeconds,
            _otp.DevelopmentStub && phone is not null ? challenge.Code : null);
    }

    public async Task<ResetPasswordResultViewModel> ResetPasswordAsync(
        ResetPasswordInput input, CancellationToken ct = default)
    {
        var (normalizedIdentifier, _) = ParseResetIdentifier(input.Identifier);
        var code = ToAsciiDigits(input.Code).Trim();
        if (code.Length != 6 || !code.All(char.IsDigit))
            throw new BadRequestException("کدِ تأیید باید ۶ رقم باشد.", "invalid_reset_code_format");

        var clientIp = ResolveClientIp();
        var userId = _security.VerifyAndConsumeResetCode(normalizedIdentifier, code, clientIp);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new BusinessRuleException("کدِ تأیید معتبر نیست یا منقضی شده است.", "invalid_reset_code");

        if (user.Locked) throw new BusinessRuleException("کدِ تأیید معتبر نیست یا منقضی شده است.", "invalid_reset_code");
        user.PasswordHash = _hasher.Hash(input.NewPassword);
        await _db.SaveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(user.Email)) _security.ResetLoginFailures(user.Email.ToLowerInvariant(), clientIp);
        _logger.LogInformation("رمز عبور کاربر {UserId} با کد تأیید تغییر یافت.", user.Id);

        return new ResetPasswordResultViewModel("رمز عبور با موفقیت تغییر یافت. اکنون می‌توانید وارد شوید.");
    }

    private string? ResolveClientIp()
        => _http.HttpContext?.Connection.RemoteIpAddress?.ToString();

    private static (string Normalized, bool IsEmail) ParseResetIdentifier(string raw)
    {
        var trimmed = ToAsciiDigits(raw).Trim();
        if (trimmed.Contains('@'))
        {
            var email = trimmed.ToLowerInvariant();
            if (!EmailValidator.IsValid(email))
                throw new BadRequestException("نشانیِ ایمیل معتبر نیست.", "invalid_identifier");
            return (email, true);
        }

        var mobile = Northwind.Shared.IranPhone.Normalize(trimmed, mobileOnly: true);
        if (mobile is null)
            throw new BadRequestException("ایمیل معتبر یا شماره موبایل با قالب ۰۹xxxxxxxxx وارد کنید.", "invalid_identifier");

        return (mobile, false);
    }

    /// <summary>
    /// شناسهٔ ورود را تفسیر می‌کند: اگر «@» داشته باشد ایمیل است، وگرنه شمارهٔ موبایل
    /// (با همان نرمال‌سازیِ ۰۹۱۲…/+۹۸/۹۸ و ارقامِ فارسی). خطایِ قالب ⇒ ۴۰۰.
    /// </summary>
    private static (string Identifier, bool IsEmail) ParseLoginIdentifier(string? raw)
    {
        var trimmed = ToAsciiDigits(raw).Trim();

        if (trimmed.Length == 0)
            throw new BadRequestException("ایمیل یا شمارهٔ موبایل را وارد کنید.", "invalid_identifier");

        if (trimmed.Contains('@'))
        {
            var email = trimmed.ToLowerInvariant();
            if (email.Length > 256 || !EmailValidator.IsValid(email))
                throw new BadRequestException("ایمیل معتبر نیست.", "invalid_identifier");

            return (email, true);
        }

        var mobile = Northwind.Shared.IranPhone.Normalize(trimmed, mobileOnly: true);
        if (mobile is null)
            throw new BadRequestException(
                "ایمیل معتبر یا شمارهٔ موبایل با قالبِ ۰۹xxxxxxxxx وارد کنید.", "invalid_identifier");

        return (mobile, false);
    }

    private static string? NormalizeOptionalPhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return Northwind.Shared.IranPhone.Normalize(raw, mobileOnly: true)
            ?? throw new BadRequestException("شمارهٔ موبایل معتبر وارد کنید.", "invalid_mobile");
    }

    private static string NormalizeMobileOrRaw(string? raw)
        => Northwind.Shared.IranPhone.Normalize(raw, mobileOnly: true) ?? ToAsciiDigits(raw).Trim();

    private static string ToAsciiDigits(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (c is >= '۰' and <= '۹') chars[i] = (char)('0' + (c - '۰'));
            else if (c is >= '٠' and <= '٩') chars[i] = (char)('0' + (c - '٠'));
        }
        return new string(chars);
    }

    /* ------------------------------ پروفایل ------------------------------ */

    public async Task<UserViewModel> MeAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("کاربر", userId);

        return user.ToViewModel();
    }

    public async Task<UserViewModel> UpdateProfileAsync(Guid userId, UpdateProfileInput input, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("کاربر", userId);

        user.FullName = input.FullName.Trim();
        if (input.Email is not null)
        {
            var email = input.Email.Trim().ToLowerInvariant();
            if (email.Length > 0 && !EmailValidator.IsValid(email))
                throw new BadRequestException("ایمیل معتبر نیست.", "invalid_email");
            if (email.Length > 0 && await _db.Users.AnyAsync(u => u.Id != userId && u.Email != null && u.Email.ToLower() == email, ct))
                throw new ConflictException("این ایمیل قبلاً ثبت شده است.", "email_taken");
            user.Email = email.Length == 0 ? null : email;
        }
        if (user.VerifiedPhone is not null && NormalizeOptionalPhone(input.Phone) != user.VerifiedPhone)
            throw new BadRequestException("تغییر شمارهٔ تأییدشده نیاز به تأیید پیامکی دارد.", "verified_phone_change_requires_verification");

        // شماره‌ها یک‌شکل ذخیره می‌شوند؛ وگرنه «+۹۸…» و «۰۹…» دو حسابِ جدا دیده می‌شوند.
        user.Phone = NormalizeOptionalPhone(input.Phone);
        user.Company = input.Company;
        user.Country = input.Country;
        if (input.EconomicCode is not null) user.EconomicCode = input.EconomicCode;
        if (input.NationalId is not null) user.NationalId = input.NationalId;

        await _db.SaveChangesAsync(ct);
        return user.ToViewModel();
    }

    public async Task<UserViewModel> SetAvatarAsync(Guid userId, string? avatarUrl, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("کاربر", userId);

        if (!string.IsNullOrWhiteSpace(avatarUrl) && avatarUrl.Length > 400)
            throw new BadRequestException("نشانیِ تصویر بیش از حد بلند است.", "avatar_url_too_long");

        user.AvatarUrl = string.IsNullOrWhiteSpace(avatarUrl) ? null : avatarUrl.Trim();
        await _db.SaveChangesAsync(ct);

        return user.ToViewModel();
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordInput input, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("کاربر", userId);

        if (!_hasher.Verify(input.CurrentPassword, user.PasswordHash))
            throw new BusinessRuleException("رمزِ فعلی درست نیست.", "wrong_password");

        if (_hasher.Verify(input.NewPassword, user.PasswordHash))
            throw new BadRequestException("رمزِ جدید با رمزِ فعلی یکسان است.", "same_password");

        user.PasswordHash = _hasher.Hash(input.NewPassword);
        await _db.SaveChangesAsync(ct);
    }

    /* ------------------------------ داشبورد ------------------------------ */

    public async Task<CustomerOverviewViewModel> OverviewAsync(Guid userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var inThirtyDays = now.AddDays(30);

        var orders = await _db.Orders.AsNoTracking()
            .Include(o => o.Items).Include(o => o.Payment).Include(o => o.Invoice)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.PlacedAt)
            .ToListAsync(ct);

        var licenses = await _db.Licenses.AsNoTracking()
            .Include(l => l.Product).Include(l => l.User)
            .Where(l => l.UserId == userId)
            .ToListAsync(ct);

        var openTickets = await _db.Tickets.CountAsync(t => t.UserId == userId
            && (t.Status == TicketStatus.Open || t.Status == TicketStatus.InProgress
                || t.Status == TicketStatus.WaitingCustomer), ct);

        var downloads = await _db.Downloads.CountAsync(d => d.UserId == userId, ct);

        var outstanding = await _db.Invoices.AsNoTracking()
            .Include(i => i.Order)
            .Where(i => i.Order!.UserId == userId && i.Status == InvoiceStatus.Issued)
            .SumAsync(i => (decimal?)i.TotalToman, ct) ?? 0m;

        var activeLicenses = licenses.Where(l => l.Status == LicenseStatus.Active).ToList();
        var expiring = activeLicenses
            .Where(l => l.ExpiresAt is not null && l.ExpiresAt <= inThirtyDays)
            .OrderBy(l => l.ExpiresAt)
            .ToList();

        // سریِ شش‌ماههٔ خرید — رویِ حجمِ این داده، محاسبه در حافظه ساده‌تر و قابلِ اتکاست.
        var spendSeries = Enumerable.Range(0, 6)
            .Select(i => now.AddMonths(-5 + i))
            .Select(month => new RevenuePointViewModel(
                FormatMonth(month),
                orders.Where(o => o.PlacedAt.Year == month.Year && o.PlacedAt.Month == month.Month
                                  && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Refunded)
                      .Sum(o => o.TotalToman)))
            .ToList();

        return new CustomerOverviewViewModel(
            orders.Count,
            activeLicenses.Count,
            expiring.Count,
            openTickets,
            orders.Where(o => o.Status is OrderStatus.Paid or OrderStatus.Completed).Sum(o => o.TotalToman),
            downloads,
            outstanding,
            orders.Take(5).Select(o => o.ToViewModel()).ToList(),
            expiring.Take(5).Select(l => l.ToViewModel()).ToList(),
            spendSeries);
    }

    /* --------------------------- مدیریتِ مشتریان --------------------------- */

    public async Task<PagedViewModel<CustomerViewModel>> ListCustomersAsync(
        ListQuery query, Role? role = null, CancellationToken ct = default)
    {
        query.Normalize();

        var q = _db.Users.AsNoTracking();

        // صافیِ نقش باید در پایگاه‌داده اعمال شود، نه رویِ صفحهٔ جاری؛
        // وگرنه با صفحه‌بندی، نتیجه گمراه‌کننده می‌شود.
        if (role is not null) q = q.Where(u => u.Role == role);

        if (query.Search is not null)
        {
            var s = query.Search;
            q = q.Where(u => EF.Functions.Like(u.Email, $"%{s}%")
                          || EF.Functions.Like(u.FullName, $"%{s}%")
                          || EF.Functions.Like(u.Company!, $"%{s}%"));
        }

        q = q.OrderByDescending(u => u.CreatedAt);

        var total = await q.CountAsync(ct);
        var users = await q.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        var ids = users.Select(u => u.Id).ToList();

        var orderStats = await _db.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.UserId))
            .GroupBy(o => o.UserId)
            .Select(g => new
            {
                Id = g.Key,
                Count = g.Count(),
                Spent = g.Where(o => o.Status == OrderStatus.Paid || o.Status == OrderStatus.Completed)
                         .Sum(o => o.TotalToman)
            })
            .ToDictionaryAsync(x => x.Id, x => x, ct);

        var licenseCounts = await _db.Licenses.AsNoTracking()
            .Where(l => ids.Contains(l.UserId))
            .GroupBy(l => l.UserId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, ct);

        var items = users.Select(u =>
        {
            var stats = orderStats.GetValueOrDefault(u.Id);
            return u.ToCustomer(stats?.Count ?? 0, stats?.Spent ?? 0, licenseCounts.GetValueOrDefault(u.Id));
        }).ToList();

        var pages = (int)Math.Ceiling(total / (double)query.PageSize);
        return new PagedViewModel<CustomerViewModel>(items,
            new PagedMetaViewModel(query.Page, query.PageSize, total, pages == 0 ? 1 : pages));
    }

    public async Task<CustomerViewModel> CreateCustomerAsync(CreateCustomerInput input, CancellationToken ct = default)
    {
        var email = input.Email.Trim().ToLowerInvariant();

        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ConflictException("کاربری با این ایمیل از قبل هست.", "email_taken");

        var user = new User
        {
            Email = email,
            FullName = input.FullName.Trim(),
            PasswordHash = _hasher.Hash(input.Password),
            Phone = string.IsNullOrWhiteSpace(input.Phone) ? null
                : Northwind.Shared.IranPhone.Normalize(input.Phone)
                  ?? throw new BadRequestException("شمارهٔ تماس معتبر وارد کنید.", "invalid_phone"),
            Company = string.IsNullOrWhiteSpace(input.Company) ? null : input.Company.Trim(),
            Role = Role.Customer
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        return user.ToCustomer(0, 0, 0);
    }

    public async Task<CustomerViewModel> SetCustomerAvatarAsync(Guid id, string? avatarUrl, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw new NotFoundException("کاربر", id);

        var url = string.IsNullOrWhiteSpace(avatarUrl) ? null : avatarUrl.Trim();

        // فقط فایلِ خودِ سایت یا نشانیِ امن.
        if (url is not null
            && !url.StartsWith("/files/", StringComparison.OrdinalIgnoreCase)
            && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            throw new BadRequestException("نشانیِ تصویر معتبر نیست.", "avatar_url_invalid");

        if (url is not null && url.Length > 400)
            throw new BadRequestException("نشانیِ تصویر بیش از حد بلند است.", "avatar_url_too_long");

        user.AvatarUrl = url;
        await _db.SaveChangesAsync(ct);

        var orders = await _db.Orders.Where(o => o.UserId == id).ToListAsync(ct);
        var licenseCount = await _db.Licenses.CountAsync(l => l.UserId == id, ct);

        return user.ToCustomer(
            orders.Count,
            orders.Where(o => o.Status is OrderStatus.Paid or OrderStatus.Completed).Sum(o => o.TotalToman),
            licenseCount);
    }

    public async Task<CustomerViewModel> UpdateCustomerAsync(Guid id, UpdateCustomerInput input, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException("کاربر", id);

        if (input.Phone is not null)
        {
            var phone = string.IsNullOrWhiteSpace(input.Phone) ? null
                : Northwind.Shared.IranPhone.Normalize(input.Phone)
                  ?? throw new BadRequestException("شمارهٔ تماس معتبر وارد کنید.", "invalid_phone");
            if (user.VerifiedPhone is not null && phone != user.VerifiedPhone)
                throw new BadRequestException("تغییر شمارهٔ تأییدشده نیاز به تأیید پیامکی دارد.", "verified_phone_change_requires_verification");
            user.Phone = phone;
        }

        // مدیرِ آخر نباید نقشش را از دست بدهد، وگرنه کسی برایِ مدیریت نمی‌ماند.
        if (user.Role == Role.Admin && input.Role != Role.Admin)
        {
            var admins = await _db.Users.CountAsync(u => u.Role == Role.Admin && !u.Locked, ct);
            if (admins <= 1)
                throw new ConflictException("این تنها مدیرِ فعالِ سامانه است و نقشش تغییر نمی‌کند.", "last_admin");
        }

        if (!string.IsNullOrWhiteSpace(input.FullName)) user.FullName = input.FullName.Trim();
        if (input.Company is not null) user.Company = string.IsNullOrWhiteSpace(input.Company) ? null : input.Company.Trim();

        user.Role = input.Role;
        user.Locked = input.Locked;

        await _db.SaveChangesAsync(ct);

        var orders = await _db.Orders.Where(o => o.UserId == id).ToListAsync(ct);
        var licenseCount = await _db.Licenses.CountAsync(l => l.UserId == id, ct);

        return user.ToCustomer(
            orders.Count,
            orders.Where(o => o.Status is OrderStatus.Paid or OrderStatus.Completed).Sum(o => o.TotalToman),
            licenseCount);
    }

    private static string FormatMonth(DateTime date) => $"{date:yyyy-MM}";
}
