using System.Text;
using Microsoft.AspNetCore.Hosting;
using Northwind.Core.Services.Common;

namespace Northwind.Api.Storage;

/* ======================= ذخیرهٔ فایل‌هایِ بارگذاری‌شده =======================
   یک جا، یک قاعده: هر فایلی که مدیر بارگذاری می‌کند در پوشهٔ
   <ریشهٔ برنامه>/wwwroot/files ذخیره می‌شود و از نشانیِ /files/<نام> خوانده
   می‌شود. نامِ فایل با GUID ساخته می‌شود تا نام‌هایِ تکراری/فارسیِ کاربر
   مشکلِ مسیر نسازد، اما پسوندِ اصلی حفظ می‌شود.                              */

/// <summary>گونهٔ فایلِ بارگذاری‌شده — هر گونه پسوندها و سقفِ حجمِ خودش را دارد.</summary>
public enum FileMediaKind { Image, Audio, Video }

public interface IFileStorage
{
    /// <summary>پوشهٔ فیزیکیِ فایل‌ها (همان که به /files سرو می‌شود).</summary>
    string RootPath { get; }

    /// <summary>
    /// فایل را ذخیره می‌کند. گونه پیش‌فرض «تصویر» است تا رفتارِ همهٔ
    /// فرم‌هایِ موجود (لوگو، تصویرِ محصول، آواتار) عوض نشود؛ فرم‌هایِ
    /// صدا/ویدیو گونهٔ خودشان را می‌فرستند.
    /// </summary>
    Task<StoredFile> SaveAsync(Stream content, string originalName, string? contentType, long length,
        CancellationToken ct = default, FileMediaKind kind = FileMediaKind.Image);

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
    /// <summary>سقفِ حجمِ تصویر — ۴ مگابایت برایِ تصویرِ شاخص کافی است.</summary>
    public const long MaxBytes = 4 * 1024 * 1024;

    /// <summary>سقفِ فایلِ صوتیِ تجربهٔ مشتری.</summary>
    public const long MaxAudioBytes = 16 * 1024 * 1024;

    /// <summary>سقفِ فایلِ ویدیوییِ تجربهٔ مشتری.</summary>
    public const long MaxVideoBytes = 64 * 1024 * 1024;

    /// <summary>بزرگ‌ترین سقف؛ برایِ RequestSizeLimit.</summary>
    public const long MaxAnyBytes = MaxVideoBytes;

    /// <summary>سقفِ حجم به‌ازایِ هر گونه.</summary>
    public static long LimitFor(FileMediaKind kind) => kind switch
    {
        FileMediaKind.Audio => MaxAudioBytes,
        FileMediaKind.Video => MaxVideoBytes,
        _ => MaxBytes
    };

    /// <summary>فهرستِ پسوندهایِ مجازِ هر گونه با نوعِ محتوایِ متناظر.</summary>
    private static readonly IReadOnlyDictionary<FileMediaKind, Dictionary<string, string>> Tables =
        new Dictionary<FileMediaKind, Dictionary<string, string>>
        {
            [FileMediaKind.Image] = new(StringComparer.OrdinalIgnoreCase)
            {
                [".png"] = "image/png",
                [".jpg"] = "image/jpeg",
                [".jpeg"] = "image/jpeg",
                [".webp"] = "image/webp",
                [".avif"] = "image/avif",
                [".gif"] = "image/gif",
                [".svg"] = "image/svg+xml",
                [".ico"] = "image/x-icon"
            },

            // صدایِ تجربهٔ مشتری
            [FileMediaKind.Audio] = new(StringComparer.OrdinalIgnoreCase)
            {
                [".mp3"] = "audio/mpeg",
                [".m4a"] = "audio/mp4",
                [".aac"] = "audio/aac",
                [".ogg"] = "audio/ogg",
                [".oga"] = "audio/ogg",
                [".opus"] = "audio/opus",
                [".wav"] = "audio/wav",
                [".flac"] = "audio/flac"
            },

            // ویدیویِ تجربهٔ مشتری
            [FileMediaKind.Video] = new(StringComparer.OrdinalIgnoreCase)
            {
                [".mp4"] = "video/mp4",
                [".m4v"] = "video/x-m4v",
                [".webm"] = "video/webm",
                [".ogv"] = "video/ogg",
                [".mov"] = "video/quicktime"
            }
        };

    /// <summary>جدولِ گونه را برمی‌گرداند (گونهٔ نامعلوم = تصویر).</summary>
    private static Dictionary<string, string> TableFor(FileMediaKind kind)
        => Tables.TryGetValue(kind, out var table) ? table : Tables[FileMediaKind.Image];

    /// <summary>متنِ «چه پسوندهایی مجاز است» برایِ پیامِ خطا.</summary>
    private static string AllowedText(FileMediaKind kind) => kind switch
    {
        FileMediaKind.Audio => "فقط فایلِ صوتی با پسوندِ mp3، m4a، aac، ogg، opus، wav یا flac پذیرفته می‌شود.",
        FileMediaKind.Video => "فقط فایلِ ویدیویی با پسوندِ mp4، m4v، webm، ogv یا mov پذیرفته می‌شود.",
        _ => "فقط تصویر یا آیکون با پسوندِ png، jpg، jpeg، webp، avif، gif، svg یا ico پذیرفته می‌شود."
    };

    private static string EmptyMessage(FileMediaKind kind) => kind switch
    {
        FileMediaKind.Audio => "فایلِ صوتی خالی است؛ یک فایلِ دیگر انتخاب کنید.",
        FileMediaKind.Video => "فایلِ ویدیویی خالی است؛ یک فایلِ دیگر انتخاب کنید.",
        _ => "فایل خالی است؛ یک تصویرِ دیگر انتخاب کنید."
    };

    /// <summary>نشانیِ عمومیِ پوشه.</summary>
    public const string RequestPath = "/files";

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

    public async Task<StoredFile> SaveAsync(Stream content, string originalName, string? contentType, long length,
        CancellationToken ct = default, FileMediaKind kind = FileMediaKind.Image)
    {
        var limit = LimitFor(kind);

        if (length <= 0)
            throw new BadRequestException(EmptyMessage(kind), "file_empty");

        if (length > limit)
            throw new BadRequestException(
                $"حجمِ فایل بیش از حدِ مجاز است (حداکثر {limit / (1024 * 1024)} مگابایت).",
                "file_too_large");

        /* کلِ فایل (حداکثر ۴ مگابایت) در حافظه خوانده می‌شود تا بتوانیم
           پسوند و نوعش را از خودِ محتوا تشخیص بدهیم؛ نه فقط از نامِ فایل. */
        byte[] bytes;
        await using (var buffer = new MemoryStream(capacity: (int)Math.Min(length, limit)))
        {
            await content.CopyToAsync(buffer, ct);
            bytes = buffer.ToArray();
        }

        if (bytes.Length == 0)
            throw new BadRequestException(EmptyMessage(kind), "file_empty");

        if (bytes.Length > limit)
            throw new BadRequestException(
                $"حجمِ فایل بیش از حدِ مجاز است (حداکثر {limit / (1024 * 1024)} مگابایت).",
                "file_too_large");

        var ext = ResolveExtension(originalName, contentType, bytes, kind);
        var type = TableFor(kind)[ext];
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

    private static string ResolveExtension(string? originalName, string? contentType, byte[] bytes, FileMediaKind kind)
    {
        var byName = NormalizeExtension(Path.GetExtension(originalName), kind);
        if (byName is not null) return byName;

        var byType = ExtensionForContentType(contentType, kind);
        if (byType is not null) return byType;

        var byMagic = SniffExtension(bytes, kind);
        if (byMagic is not null) return byMagic;

        var shown = string.IsNullOrWhiteSpace(originalName) ? "بدونِ نام" : originalName;
        throw new BadRequestException(
            $"نوعِ فایلِ «{shown}» شناسایی نشد. {AllowedText(kind)}",
            "file_type_not_allowed");
    }

    /// <summary>پسوند را یک‌دست می‌کند و اگر در فهرستِ همان گونه باشد برمی‌گرداند.</summary>
    private static string? NormalizeExtension(string? ext, FileMediaKind kind)
    {
        if (string.IsNullOrWhiteSpace(ext)) return null;

        var value = ext.Trim().ToLowerInvariant();

        // نام‌هایِ رایجِ دیگرِ همان فرمت‌ها
        value = value switch
        {
            ".jpe" or ".jfif" or ".pjpeg" => ".jpg",
            ".mpga" or ".mp2" or ".mpa" => ".mp3",
            ".m4b" => ".m4a",
            ".wave" => ".wav",
            ".mpeg" or ".mpg" or ".mpe" => ".mp4",
            ".weba" => ".webm",
            ".qt" => ".mov",
            _ => value
        };

        return TableFor(kind).ContainsKey(value) ? value : null;
    }

    private static string? ExtensionForContentType(string? contentType, FileMediaKind kind)
    {
        if (string.IsNullOrWhiteSpace(contentType)) return null;

        var type = contentType.Split(';')[0].Trim().ToLowerInvariant();
        var table = TableFor(kind);

        var ext = type switch
        {
            "image/png" => ".png",
            "image/jpeg" or "image/jpg" or "image/pjpeg" => ".jpg",
            "image/webp" => ".webp",
            "image/avif" => ".avif",
            "image/gif" => ".gif",
            "image/svg+xml" or "text/xml" or "application/xml" => ".svg",
            "image/x-icon" or "image/vnd.microsoft.icon" or "image/ico" => ".ico",

            "audio/mpeg" or "audio/mp3" or "audio/mpeg3" => ".mp3",
            "audio/mp4" or "audio/m4a" or "audio/x-m4a" => ".m4a",
            "audio/aac" or "audio/x-aac" => ".aac",
            "audio/ogg" or "application/ogg" => ".ogg",
            "audio/opus" => ".opus",
            "audio/wav" or "audio/wave" or "audio/x-wav" => ".wav",
            "audio/flac" or "audio/x-flac" => ".flac",

            "video/mp4" => ".mp4",
            "video/x-m4v" or "video/m4v" => ".m4v",
            "video/webm" => ".webm",
            "video/ogg" => ".ogv",
            "video/quicktime" => ".mov",
            _ => null
        };

        return ext is not null && table.ContainsKey(ext) ? ext : null;
    }

    /// <summary>تشخیصِ آخرین راه‌حل: از امضایِ بایتیِ سرِ فایل.</summary>
    private static string? SniffExtension(byte[] bytes, FileMediaKind kind)
    {
        if (bytes.Length < 4) return null;

        if (kind is FileMediaKind.Audio or FileMediaKind.Video)
            return SniffMedia(bytes, kind);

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

    /* -------- امضایِ بایتیِ فایل‌هایِ صوتی و ویدیویی (برایِ نامِ بی‌پسوند) -------- */

    private static string? SniffMedia(byte[] bytes, FileMediaKind kind)
    {
        // MP3 با تگِ ID3
        if (bytes.Length > 3 && bytes[0] == (byte)'I' && bytes[1] == (byte)'D' && bytes[2] == (byte)'3')
            return ".mp3";

        // فریمِ خامِ MPEG (0xFF 0xEx/0xFx)
        if (bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0)
            return ".mp3";

        // Ogg (صدا یا ویدیو)
        if (bytes[0] == (byte)'O' && bytes[1] == (byte)'g' && bytes[2] == (byte)'g' && bytes[3] == (byte)'S')
        {
            var head = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 1024));
            return head.Contains("theora", StringComparison.OrdinalIgnoreCase) ? ".ogv" : ".ogg";
        }

        // RIFF….WAVE
        if (bytes.Length > 12
            && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
            && bytes[8] == (byte)'W' && bytes[9] == (byte)'A' && bytes[10] == (byte)'V' && bytes[11] == (byte)'E')
            return ".wav";

        // fLaC
        if (bytes[0] == (byte)'f' && bytes[1] == (byte)'L' && bytes[2] == (byte)'a' && bytes[3] == (byte)'C')
            return ".flac";

        // EBML (Matroska/WebM)
        if (bytes[0] == 0x1A && bytes[1] == 0x45 && bytes[2] == 0xDF && bytes[3] == 0xA3)
            return ".webm";

        // ISO-BMFF (mp4 / m4a / mov): ….ftyp<brand>
        if (bytes.Length > 12
            && bytes[4] == (byte)'f' && bytes[5] == (byte)'t' && bytes[6] == (byte)'y' && bytes[7] == (byte)'p')
        {
            var brand = Encoding.ASCII.GetString(bytes, 8, 4);

            if (brand.StartsWith("M4A", StringComparison.OrdinalIgnoreCase)
                || brand.StartsWith("M4B", StringComparison.OrdinalIgnoreCase))
                return kind == FileMediaKind.Audio ? ".m4a" : null;

            if (brand.StartsWith("qt", StringComparison.OrdinalIgnoreCase))
                return kind == FileMediaKind.Video ? ".mov" : null;

            return kind == FileMediaKind.Audio ? ".m4a" : ".mp4";
        }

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
