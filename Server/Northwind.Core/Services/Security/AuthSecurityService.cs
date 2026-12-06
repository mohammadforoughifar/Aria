using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Northwind.Core.Services.Common;

namespace Northwind.Core.Services.Security;

/// <summary>
/// نتیجهٔ صدورِ کدِ بازیابیِ رمز عبور.
/// </summary>
public sealed record ResetChallengeIssueResult(
    string Code,
    int CooldownSeconds,
    int ExpiresInSeconds,
    bool HasUser);

/// <summary>
/// محافظت در برابرِ حملاتِ حدسِ رمز (Brute-Force) و مدیریتِ کدهایِ یک‌بارمصرفِ بازیابیِ رمز.
/// </summary>
public interface IAuthSecurityService
{
    void EnsureLoginAllowed(string normalizedEmail, string? clientIp);
    void RecordLoginFailure(string normalizedEmail, string? clientIp);
    void ResetLoginFailures(string normalizedEmail, string? clientIp);

    ResetChallengeIssueResult IssuePasswordResetChallenge(string normalizedIdentifier, string? clientIp, Guid? userId);
    Guid VerifyAndConsumeResetCode(string normalizedIdentifier, string code, string? clientIp);
    void CancelResetChallenge(string normalizedIdentifier, string code);
}

public sealed class AuthSecurityService : IAuthSecurityService
{
    private readonly IMemoryCache _cache;
    private readonly object _gate = new();

    private readonly int _maxLoginFailuresPerAccount;
    private readonly int _maxLoginFailuresPerIp;
    private readonly TimeSpan _loginWindow;
    private readonly TimeSpan _resetCodeLifetime;
    private readonly TimeSpan _resetCooldown;
    private readonly int _maxResetRequestsPerWindow;
    private readonly int _maxResetVerifyAttempts;

    public AuthSecurityService(IMemoryCache cache, IConfiguration configuration)
    {
        _cache = cache;
        var section = configuration.GetSection("AuthSecurity");

        _maxLoginFailuresPerAccount = section.GetValue("MaxLoginFailuresPerAccount", 5);
        _maxLoginFailuresPerIp = section.GetValue("MaxLoginFailuresPerIp", 15);
        _loginWindow = TimeSpan.FromMinutes(section.GetValue("LoginLockoutMinutes", 15));
        _resetCodeLifetime = TimeSpan.FromMinutes(section.GetValue("ResetCodeLifetimeMinutes", 10));
        _resetCooldown = TimeSpan.FromSeconds(section.GetValue("ResetCooldownSeconds", 60));
        _maxResetRequestsPerWindow = section.GetValue("MaxResetRequestsPerWindow", 4);
        _maxResetVerifyAttempts = section.GetValue("MaxResetVerifyAttempts", 5);
    }

    /* ---------------------- قفلِ موقتِ ورود (Brute-Force) ---------------------- */

    public void EnsureLoginAllowed(string normalizedEmail, string? clientIp)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_gate)
        {
            var emailKey = LoginEmailKey(normalizedEmail);
            if (_cache.TryGetValue<AttemptBucket>(emailKey, out var accountBucket)
                && accountBucket is not null
                && accountBucket.LockedUntil > now)
            {
                var secs = RemainingSeconds(accountBucket.LockedUntil, now);
                throw new TooManyRequestsException(
                    $"تعدادِ تلاش‌هایِ ناموفق زیاد بوده است. لطفاً {FormatDuration(secs)} دیگر دوباره تلاش کنید.",
                    secs,
                    "too_many_login_attempts");
            }

            if (!string.IsNullOrWhiteSpace(clientIp))
            {
                var ipKey = LoginIpKey(clientIp);
                if (_cache.TryGetValue<AttemptBucket>(ipKey, out var ipBucket)
                    && ipBucket is not null
                    && ipBucket.LockedUntil > now)
                {
                    var secs = RemainingSeconds(ipBucket.LockedUntil, now);
                    throw new TooManyRequestsException(
                        $"درخواست‌هایِ ناموفقِ ورود از این نشانی بیش از حد بوده است. {FormatDuration(secs)} دیگر تلاش کنید.",
                        secs,
                        "too_many_login_attempts");
                }
            }
        }
    }

    public void RecordLoginFailure(string normalizedEmail, string? clientIp)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_gate)
        {
            IncrementBucket(LoginEmailKey(normalizedEmail), _maxLoginFailuresPerAccount, _loginWindow, now);
            if (!string.IsNullOrWhiteSpace(clientIp))
                IncrementBucket(LoginIpKey(clientIp), _maxLoginFailuresPerIp, _loginWindow, now);
        }
    }

    public void ResetLoginFailures(string normalizedEmail, string? clientIp)
    {
        lock (_gate)
        {
            _cache.Remove(LoginEmailKey(normalizedEmail));
            if (!string.IsNullOrWhiteSpace(clientIp))
            {
                var ipKey = LoginIpKey(clientIp);
                if (_cache.TryGetValue<AttemptBucket>(ipKey, out var ipBucket) && ipBucket is not null && ipBucket.Count > 0)
                    ipBucket.Count = Math.Max(0, ipBucket.Count - 1);
            }
        }
    }

    /* ---------------------- کدِ بازیابیِ رمز (OTP) ---------------------- */

    public ResetChallengeIssueResult IssuePasswordResetChallenge(
        string normalizedIdentifier, string? clientIp, Guid? userId)
    {
        var now = DateTimeOffset.UtcNow;
        var codeKey = ResetCodeKey(normalizedIdentifier);
        var rateKey = ResetRateKey(normalizedIdentifier);
        var ipRateKey = !string.IsNullOrWhiteSpace(clientIp) ? ResetIpRateKey(clientIp) : null;

        lock (_gate)
        {
            if (_cache.TryGetValue<ResetChallenge>(codeKey, out var existing)
                && existing is not null
                && existing.ResendAllowedAt > now)
            {
                var waitSecs = RemainingSeconds(existing.ResendAllowedAt, now);
                throw new TooManyRequestsException(
                    $"کد به‌تازگی ارسال شده است. {FormatDuration(waitSecs)} دیگر برایِ ارسالِ مجدد صبر کنید.",
                    waitSecs,
                    "reset_cooldown");
            }

            if (_cache.TryGetValue<AttemptBucket>(rateKey, out var rateBucket)
                && rateBucket is not null
                && rateBucket.LockedUntil > now)
            {
                var secs = RemainingSeconds(rateBucket.LockedUntil, now);
                throw new TooManyRequestsException(
                    $"درخواست‌هایِ بازیابیِ رمز برایِ این حساب بیش از حد بوده است. {FormatDuration(secs)} دیگر دوباره تلاش کنید.",
                    secs,
                    "too_many_reset_requests");
            }

            if (ipRateKey is not null
                && _cache.TryGetValue<AttemptBucket>(ipRateKey, out var ipBucket)
                && ipBucket is not null
                && ipBucket.LockedUntil > now)
            {
                var secs = RemainingSeconds(ipBucket.LockedUntil, now);
                throw new TooManyRequestsException(
                    $"تعدادِ درخواست‌هایِ بازیابی از این نشانی بیش از حد بوده است. {FormatDuration(secs)} دیگر دوباره تلاش کنید.",
                    secs,
                    "too_many_reset_requests");
            }

            IncrementBucket(rateKey, _maxResetRequestsPerWindow, _loginWindow, now);
            if (ipRateKey is not null)
                IncrementBucket(ipRateKey, _maxResetRequestsPerWindow * 3, _loginWindow, now);

            var rawCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
            var salt = RandomNumberGenerator.GetBytes(16);
            var hash = HashCode(rawCode, salt);

            var challenge = new ResetChallenge
            {
                UserId = userId,
                Salt = salt,
                CodeHash = hash,
                CreatedAt = now,
                ResendAllowedAt = now.Add(_resetCooldown),
                ExpiresAt = now.Add(_resetCodeLifetime),
                VerifyFailures = 0
            };

            _cache.Set(codeKey, challenge, new MemoryCacheEntryOptions
            {
                AbsoluteExpiration = challenge.ExpiresAt
            });

            return new ResetChallengeIssueResult(
                rawCode,
                (int)_resetCooldown.TotalSeconds,
                (int)_resetCodeLifetime.TotalSeconds,
                userId.HasValue);
        }
    }

    // Remove only the failed delivery's own challenge; never erase a newer concurrent one.
    // Request-rate buckets remain in place even when the SMS provider fails.
    public void CancelResetChallenge(string normalizedIdentifier, string code)
    {
        lock (_gate)
        {
            var key = ResetCodeKey(normalizedIdentifier);
            if (_cache.TryGetValue<ResetChallenge>(key, out var challenge) && challenge is not null
                && CryptographicOperations.FixedTimeEquals(HashCode(code, challenge.Salt), challenge.CodeHash))
                _cache.Remove(key);
        }
    }

    public Guid VerifyAndConsumeResetCode(string normalizedIdentifier, string code, string? clientIp)
    {
        var now = DateTimeOffset.UtcNow;
        var codeKey = ResetCodeKey(normalizedIdentifier);

        lock (_gate)
        {
            if (!_cache.TryGetValue<ResetChallenge>(codeKey, out var challenge)
                || challenge is null
                || challenge.ExpiresAt <= now)
            {
                throw new BusinessRuleException("کدِ تأیید معتبر نیست یا منقضی شده است.", "invalid_reset_code");
            }

            if (challenge.VerifyFailures >= _maxResetVerifyAttempts)
            {
                _cache.Remove(codeKey);
                throw new TooManyRequestsException(
                    "تعدادِ تلاش‌هایِ نادرست برایِ کدِ تأیید تمام شد. لطفاً کدِ تازه درخواست کنید.",
                    (int)_resetCooldown.TotalSeconds,
                    "reset_attempts_exceeded");
            }

            var candidateHash = HashCode(code, challenge.Salt);
            var matched = CryptographicOperations.FixedTimeEquals(candidateHash, challenge.CodeHash);

            if (!matched || challenge.UserId is null)
            {
                challenge.VerifyFailures++;
                if (challenge.VerifyFailures >= _maxResetVerifyAttempts)
                {
                    _cache.Remove(codeKey);
                    throw new TooManyRequestsException(
                        "تعدادِ تلاش‌هایِ نادرست برایِ کدِ تأیید تمام شد. لطفاً کدِ تازه درخواست کنید.",
                        (int)_resetCooldown.TotalSeconds,
                        "reset_attempts_exceeded");
                }

                throw new BusinessRuleException("کدِ تأیید معتبر نیست یا منقضی شده است.", "invalid_reset_code");
            }

            _cache.Remove(codeKey);
            _cache.Remove(ResetRateKey(normalizedIdentifier));
            return challenge.UserId.Value;
        }
    }

    /* ------------------------------ کمکی‌هایِ داخلی ------------------------------ */

    private void IncrementBucket(string key, int limit, TimeSpan window, DateTimeOffset now)
    {
        var bucket = _cache.Get<AttemptBucket>(key);
        if (bucket is null || bucket.WindowEndsAt <= now)
        {
            bucket = new AttemptBucket { Count = 0, WindowEndsAt = now.Add(window) };
        }

        bucket.Count++;
        if (bucket.Count >= limit)
        {
            bucket.LockedUntil = now.Add(window);
            bucket.WindowEndsAt = bucket.LockedUntil.Value;
        }

        _cache.Set(key, bucket, new MemoryCacheEntryOptions
        {
            AbsoluteExpiration = bucket.WindowEndsAt
        });
    }

    private static byte[] HashCode(string code, byte[] salt)
    {
        var codeBytes = Encoding.UTF8.GetBytes(code);
        var combined = new byte[salt.Length + codeBytes.Length];
        Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
        Buffer.BlockCopy(codeBytes, 0, combined, salt.Length, codeBytes.Length);
        return SHA256.HashData(combined);
    }

    private static int RemainingSeconds(DateTimeOffset? until, DateTimeOffset now)
        => until is null ? 1 : Math.Max(1, (int)Math.Ceiling((until.Value - now).TotalSeconds));

    private static string FormatDuration(int totalSeconds)
    {
        if (totalSeconds < 60)
            return $"{FaDigits.Of(totalSeconds)} ثانیه";

        var mins = (int)Math.Ceiling(totalSeconds / 60.0);
        return $"{FaDigits.Of(mins)} دقیقه";
    }

    private static string LoginEmailKey(string email) => "auth:login:email:" + email;
    private static string LoginIpKey(string ip) => "auth:login:ip:" + ip;
    private static string ResetCodeKey(string id) => "auth:reset:code:" + id;
    private static string ResetRateKey(string id) => "auth:reset:rate:" + id;
    private static string ResetIpRateKey(string ip) => "auth:reset:ip:" + ip;

    private sealed class AttemptBucket
    {
        public int Count { get; set; }
        public DateTimeOffset WindowEndsAt { get; set; }
        public DateTimeOffset? LockedUntil { get; set; }
    }

    private sealed class ResetChallenge
    {
        public Guid? UserId { get; init; }
        public byte[] Salt { get; init; } = [];
        public byte[] CodeHash { get; init; } = [];
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset ResendAllowedAt { get; init; }
        public DateTimeOffset ExpiresAt { get; init; }
        public int VerifyFailures { get; set; }
    }
}
