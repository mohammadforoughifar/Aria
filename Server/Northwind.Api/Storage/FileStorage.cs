using Microsoft.AspNetCore.Hosting;
using Northwind.Core.Services.Common;

namespace Northwind.Api.Storage;

/* ======================= ذخیرهٔ فایل‌هایِ بارگذاری‌شده =======================
   یک جا، یک قاعده: هر فایلی که مدیر بارگذاری می‌کند در پوشهٔ
   <ریشهٔ برنامه>/wwwroot/files ذخیره می‌شود و از نشانیِ /files/<نام> خوانده
   می‌شود. نامِ فایل با GUID ساخته می‌شود تا نام‌هایِ تکراری/فارسیِ کاربر
   مشکلِ مسیر نسازد، اما پسوندِ اصلی حفظ می‌شود.                              */

public interface IFileStorage
{
    /// <summary>پوشهٔ فیزیکیِ فایل‌ها (همان که به /files سرو می‌شود).</summary>
    string RootPath { get; }

    Task<StoredFile> SaveAsync(Stream content, string originalName, string? contentType, long length, CancellationToken ct = default);

    /// <summary>
    /// فایلِ قبلی را (اگر نشانی‌اش زیرِ /files باشد) از دیسک پاک می‌کند.
    /// برایِ تصویرِ پروفایل لازم است تا با هر تغییر، فایلِ بی‌مصرف نماند.
    /// </summary>
    bool TryDelete(string? url);
}

/// <summary>مشخصاتِ فایلِ ذخیره‌شده.</summary>
public sealed record StoredFile(string Url, string FileName, long SizeBytes, string ContentType);

public sealed class FileStorage : IFileStorage
{
    /// <summary>سقفِ حجمِ هر فایل — ۴ مگابایت برایِ تصویرِ شاخص کافی است.</summary>
    public const long MaxBytes = 4 * 1024 * 1024;

    /// <summary>نشانیِ عمومیِ پوشه.</summary>
    public const string RequestPath = "/files";

    // تصویر و آیکون؛ هر پسوندِ دیگری با پیامِ فارسی رد می‌شود.
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp",
        [".avif"] = "image/avif",
        [".gif"] = "image/gif",
        [".svg"] = "image/svg+xml",
        [".ico"] = "image/x-icon"
    };

    private readonly string _root;

    public FileStorage(IWebHostEnvironment env)
    {
        _root = Path.Combine(env.ContentRootPath, "wwwroot", "files");
        Directory.CreateDirectory(_root);
    }

    public string RootPath => _root;

    public bool TryDelete(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;

        // فقط فایل‌هایِ خودِ همین پوشه؛ هر نشانیِ بیرونی (http…) دست‌نخورده می‌مانَد.
        if (!url.StartsWith(RequestPath + "/", StringComparison.OrdinalIgnoreCase)) return false;

        var name = Path.GetFileName(url);
        if (string.IsNullOrWhiteSpace(name)) return false;

        var path = Path.Combine(_root, name);
        try
        {
            if (!System.IO.File.Exists(path)) return false;
            System.IO.File.Delete(path);
            return true;
        }
        catch (IOException)
        {
            // فایلِ قفل‌شده نباید ذخیرهٔ تصویرِ تازه را خراب کند.
            return false;
        }
    }

    public async Task<StoredFile> SaveAsync(Stream content, string originalName, string? contentType, long length, CancellationToken ct = default)
    {
        if (length <= 0)
            throw new BadRequestException("فایل خالی است؛ یک تصویرِ دیگر انتخاب کنید.", "file_empty");

        if (length > MaxBytes)
            throw new BadRequestException(
                $"حجمِ فایل بیش از حدِ مجاز است (حداکثر {MaxBytes / (1024 * 1024)} مگابایت).",
                "file_too_large");

        var ext = Path.GetExtension(originalName);
        if (string.IsNullOrWhiteSpace(ext) || !Allowed.ContainsKey(ext))
            throw new BadRequestException(
                "فقط تصویر یا آیکون با پسوندِ png، jpg، jpeg، webp، avif، gif، svg یا ico پذیرفته می‌شود.",
                "file_type_not_allowed");

        var type = Allowed[ext];
        var name = $"{Guid.NewGuid():n}{ext.ToLowerInvariant()}";
        var path = Path.Combine(_root, name);

        if (ext.Equals(".svg", StringComparison.OrdinalIgnoreCase))
        {
            using var ms = new MemoryStream();
            await content.CopyToAsync(ms, ct);
            if (ms.Length == 0 || ms.Length > MaxBytes)
                throw new BadRequestException("فایل SVG نامعتبر یا بیش از حد بزرگ است.", "file_invalid_svg");

            var svgText = System.Text.Encoding.UTF8.GetString(ms.ToArray());
            if (!IsSafeSvg(svgText))
                throw new BadRequestException("فایل SVG معتبر نیست یا حاوی کدهای غیرمجاز است.", "file_unsafe_svg");

            await File.WriteAllBytesAsync(path, ms.ToArray(), ct);
        }
        else
        {
            await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, useAsync: true);
            await content.CopyToAsync(target, ct);
        }

        // اگر نوشتن نیمه‌کاره ماند، فایلِ ناقص رویِ دیسک نمی‌مانَد.
        var written = new FileInfo(path).Length;
        if (written == 0)
        {
            File.Delete(path);
            throw new BadRequestException("فایل ذخیره نشد؛ دوباره تلاش کنید.", "file_write_failed");
        }

        return new StoredFile($"{RequestPath}/{name}", name, written, type);
    }

    private static bool IsSafeSvg(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (!text.Contains("<svg", StringComparison.OrdinalIgnoreCase)) return false;

        if (text.Contains("<script", StringComparison.OrdinalIgnoreCase)
         || text.Contains("<foreignObject", StringComparison.OrdinalIgnoreCase)
         || text.Contains("javascript:", StringComparison.OrdinalIgnoreCase)
         || text.Contains("vbscript:", StringComparison.OrdinalIgnoreCase))
            return false;

        return !System.Text.RegularExpressions.Regex.IsMatch(
            text,
            @"\son[a-z]+\s*=",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
}
