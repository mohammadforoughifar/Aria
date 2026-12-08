// مدل‌هایِ ورودی/خروجی و قراردادهایِ لایهٔ پیامک.

using System.ComponentModel.DataAnnotations;
using Northwind.Core.Models.Common;

namespace Northwind.Core.Services.Messaging;

/* ------------------------------ سرویس‌دهنده ------------------------------ */

/// <summary>درخواستِ یک ارسال به سرویس‌دهنده.</summary>
public sealed record SmsSendRequest(
    string Receptor,
    string? PatternCode,
    string? Message,
    IReadOnlyList<string?> Tokens,
    string? SenderNumber);

/// <summary>نتیجهٔ یک ارسال. <paramref name="Skipped"/> یعنی اصلاً فرستاده نشد.</summary>
public sealed record SmsSendResult(bool Success, string? MessageId = null, string? Error = null, bool Skipped = false, int? ProviderCode = null)
{
    public static SmsSendResult Ok(string? messageId) => new(true, messageId);
    public static SmsSendResult Fail(string error, int? providerCode = null) => new(false, null, error, false, providerCode);
    public static SmsSendResult Skip(string reason) => new(false, null, reason, true);
}

/// <summary>
/// قراردادِ سرویس‌دهندهٔ پیامک. هسته فقط این را می‌شناسد؛ پیاده‌سازیِ کاوه‌نگار
/// در لایهٔ API است (چون HttpClient می‌خواهد). افزودنِ سرویس‌دهندهٔ دیگر یعنی یک
/// پیاده‌سازیِ تازه، بدونِ دست‌زدن به منطقِ کاری.
/// </summary>
public interface ISmsSender
{
    string Provider { get; }

    Task<SmsSendResult> SendAsync(SmsSendRequest request, CancellationToken ct = default);
}

/* -------------------------------- نمایش -------------------------------- */

/// <summary>تنظیماتِ پیامک برایِ پنلِ مدیر — کلیدِ API فقط ماسک می‌شود.</summary>
public sealed record SmsSettingsViewModel(
    bool Enabled,
    string Provider,
    bool HasApiKey,
    string ApiKeyMasked,
    string SenderNumber,
    string AdminNumber,
    DateTime? UpdatedAt,
    bool SdkSendEnabled);

public sealed class SmsSettingsInput
{
    public bool Enabled { get; set; }

    [MaxLength(120)] public string? ApiKey { get; set; }

    [MaxLength(20)] public string? SenderNumber { get; set; }

    [MaxLength(20)] public string? AdminNumber { get; set; }

    // null preserves the existing setting for older clients.
    public bool? SdkSendEnabled { get; set; }
}

public sealed record SmsTemplateViewModel(
    Guid Id, string Key, string Title, string Audience, string PatternCode,
    string Body, string TokenHint, bool IsActive, DateTime? UpdatedAt);

public sealed class SmsTemplateInput
{
    [MaxLength(80)] public string? PatternCode { get; set; }
    [MaxLength(600)] public string Body { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed record SmsLogViewModel(
    Guid Id, string To, string TemplateKey, string TemplateTitle,
    string? PatternCode, string? Body, string Status, string? Error,
    string? ProviderMessageId, string? Reference, DateTime CreatedAt);

public sealed class SmsTestInput
{
    [Required(ErrorMessage = "شمارهٔ موبایل لازم است.")]
    [MaxLength(20)]
    public string Phone { get; set; } = "";

    /// <summary>کلید الگوی فعال؛ تهی یعنی الگوی پیش‌فرض ثبت سفارش مشتری.</summary>
    [MaxLength(48)] public string? TemplateKey { get; set; }
}

public sealed record SmsTestResultViewModel(bool Success, bool Skipped, string Message, string? ProviderMessageId);
