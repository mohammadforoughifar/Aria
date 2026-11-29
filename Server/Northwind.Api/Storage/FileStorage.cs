using System.Text;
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

        /* کلِ فایل (حداکثر ۴ مگابایت) در حافظه خوانده می‌شود تا بتوانیم
           پسوند و نوعش را از خودِ محتوا تشخیص بدهیم؛ نه فقط از نامِ فایل. */
        byte[] bytes;
        await using (var buffer = new MemoryStream(capacity: (int)Math.Min(length, MaxBytes)))
        {
            await content.CopyToAsync(buffer, ct);
            bytes = buffer.ToArray();
        }

        if (bytes.Length == 0)
            throw new BadRequestException("فایل خالی است؛ یک تصویرِ دیگر انتخاب کنید.", "file_empty");

        if (bytes.Length > MaxBytes)
            throw new BadRequestException(
                $"حجمِ فایل بیش از حدِ مجاز است (حداکثر {MaxBytes / (1024 * 1024)} مگابایت).",
                "file_too_large");

        var ext = ResolveExtension(originalName, contentType, bytes);
        var type = Allowed[ext];
        var name = $"{Guid.NewGuid():n}{ext}";
        var path = Path.Combine(_root, name);

        if (ext == ".svg" && !IsSafeSvg(Encoding.UTF8.GetString(bytes)))
            throw new BadRequestException("فایل SVG معتبر نیست یا حاوی کدهای غیرمجاز است.", "file_unsafe_svg");

        await File.WriteAllBytesAsync(path, bytes, ct);

        // اگر نوشتن نیمه‌کاره ماند، فایلِ ناقص رویِ دیسک نمی‌مانَد.
        var written = new FileInfo(path).Length;
        if (written == 0)
        {
            File.Delete(path);
            throw new BadRequestException("فایل ذخیره نشد؛ دوباره تلاش کنید.", "file_write_failed");
        }

        return new StoredFile($"{RequestPath}/{name}", name, written, type);
    }

    /* --------------------------- تشخیصِ پسوند ---------------------------
       چرا این‌قدر سخت‌گیری؟ چون نامِ فایلِ فارسی در multipart ممکن است به
       سرور ناقص/بدونِ پسوند برسد و کاربر بی‌دلیل پیامِ «پسوند مجاز نیست»
       می‌گرفت. ترتیب: پسوندِ نام → نوعِ MIME → امضایِ بایتیِ فایل.        */

    private static string ResolveExtension(string? originalName, string? contentType, byte[] bytes)
    {
        var byName = NormalizeExtension(Path.GetExtension(originalName));
        if (byName is not null) return byName;

        var byType = ExtensionForContentType(contentType);
        if (byType is not null) return byType;

        var byMagic = SniffExtension(bytes);
        if (byMagic is not null) return byMagic;

        var shown = string.IsNullOrWhiteSpace(originalName) ? "بدونِ نام" : originalName;
        throw new BadRequestException(
            $"نوعِ فایلِ «{shown}» شناسایی نشد. فقط تصویر یا آیکون با پسوندِ png، jpg، jpeg، webp، avif، gif، svg یا ico پذیرفته می‌شود.",
            "file_type_not_allowed");
    }

    /// <summary>پسوند را یک‌دست می‌کند و اگر در فهرستِ مجاز باشد برمی‌گرداند.</summary>
    private static string? NormalizeExtension(string? ext)
    {
        if (string.IsNullOrWhiteSpace(ext)) return null;

        var value = ext.Trim().ToLowerInvariant();

        // نام‌هایِ رایجِ دیگرِ همان فرمت‌ها
        value = value switch
        {
            ".jpe" or ".jfif" or ".pjpeg" => ".jpg",
            _ => value
        };

        return Allowed.ContainsKey(value) ? value : null;
    }

    private static string? ExtensionForContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType)) return null;

        var type = contentType.Split(';')[0].Trim().ToLowerInvariant();

        return type switch
        {
            "image/png" => ".png",
            "image/jpeg" or "image/jpg" or "image/pjpeg" => ".jpg",
            "image/webp" => ".webp",
            "image/avif" => ".avif",
            "image/gif" => ".gif",
            "image/svg+xml" or "text/xml" or "application/xml" => ".svg",
            "image/x-icon" or "image/vnd.microsoft.icon" or "image/ico" => ".ico",
            _ => null
        };
    }

    /// <summary>تشخیصِ آخرین راه‌حل: از امضایِ بایتیِ سرِ فایل.</summary>
    private static string? SniffExtension(byte[] bytes)
    {
        if (bytes.Length < 4) return null;

        // PNG
        if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return ".png";

        // JPEG
        if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";

        // GIF
        if (bytes[0] == (byte)'G' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F') return ".gif";

        // RIFF….WEBP
        if (bytes.Length > 12
            && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
            && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P')
            return ".webp";

        // ….ftypavif
        if (bytes.Length > 12
            && bytes[4] == (byte)'f' && bytes[5] == (byte)'t' && bytes[6] == (byte)'y' && bytes[7] == (byte)'p'
            && bytes[8] == (byte)'a' && bytes[9] == (byte)'v' && bytes[10] == (byte)'i' && bytes[11] == (byte)'f')
            return ".avif";

        // ICO
        if (bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0x01 && bytes[3] == 0x00) return ".ico";

        // SVG (متنِ XML)
        var head = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 512)).TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        if (head.StartsWith("<svg", StringComparison.OrdinalIgnoreCase)
            || (head.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) && head.Contains("<svg", StringComparison.OrdinalIgnoreCase)))
            return ".svg";

        return null;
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
