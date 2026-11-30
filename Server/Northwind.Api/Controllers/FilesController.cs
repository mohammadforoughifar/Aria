using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Northwind.Api.Storage;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Common;

namespace Northwind.Api.Controllers;

/* ============================ بارگذاریِ فایل ============================
   مدیر از فرمِ محصول (و هر فرمی که فایل بخواهد) فایل را از سیستمِ خودش
   انتخاب می‌کند و همین‌جا بارگذاری می‌شود. فایل رویِ دیسک در پوشهٔ
   wwwroot/files می‌نشیند و از همان مسیر با نشانیِ /files/<name> خوانده
   می‌شود؛ در پایگاه‌داده فقط همان نشانی ذخیره می‌شود.                        */

[ApiController]
[Route("api/v1/admin/files")]
[Tags("فایل‌ها")]
[Authorize(Roles = "Admin")]
public sealed class FilesController : ControllerBase
{
    private readonly IFileStorage _storage;

    public FilesController(IFileStorage storage) => _storage = storage;

    /// <summary>
    /// بارگذاریِ یک فایل و برگرداندنِ نشانیِ آماده برایِ ذخیره در رکورد.
    /// با <paramref name="kind"/> می‌توان گفت چه گونه‌ای است: <c>image</c>
    /// (پیش‌فرض، همان رفتارِ قبلی)، <c>audio</c> یا <c>video</c> — هر گونه
    /// پسوندها و سقفِ حجمِ خودش را دارد.
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(FileStorage.MaxAnyBytes + 1024 * 1024)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<FileUploadResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorViewModel>(StatusCodes.Status400BadRequest)]
    public async Task<FileUploadResult> Upload(IFormFile? file, CancellationToken ct, [FromQuery] string? kind = null)
    {
        var media = ParseKind(kind);

        if (file is null || file.Length == 0)
            throw new BadRequestException(
                media switch
                {
                    FileMediaKind.Audio => "فایلی انتخاب نشده است؛ یک فایلِ صوتی انتخاب و دوباره تلاش کنید.",
                    FileMediaKind.Video => "فایلی انتخاب نشده است؛ یک فایلِ ویدیویی انتخاب و دوباره تلاش کنید.",
                    _ => "فایلی انتخاب نشده است. یک تصویر انتخاب و دوباره تلاش کنید."
                }, "file_missing");

        await using var stream = file.OpenReadStream();
        var saved = await _storage.SaveAsync(stream, file.FileName, file.ContentType, file.Length, ct, media);

        return new FileUploadResult
        {
            Url = saved.Url,
            FileName = saved.FileName,
            SizeBytes = saved.SizeBytes,
            ContentType = saved.ContentType
        };
    }

    /// <summary>رشتهٔ ?kind= را به گونه تبدیل می‌کند؛ ناشناخته = تصویر.</summary>
    private static FileMediaKind ParseKind(string? kind) => (kind ?? "").Trim().ToLowerInvariant() switch
    {
        "audio" or "voice" => FileMediaKind.Audio,
        "video" => FileMediaKind.Video,
        _ => FileMediaKind.Image
    };
}

/// <summary>پاسخِ بارگذاری — نشانیِ عمومیِ فایل برایِ ذخیره در رکورد.</summary>
public sealed record FileUploadResult
{
    /// <summary>نشانیِ نسبی، مثلِ <c>/files/2f1c….png</c>.</summary>
    public string Url { get; init; } = "";

    /// <summary>نامِ فایلی که ذخیره شده (بدونِ مسیر).</summary>
    public string FileName { get; init; } = "";

    public long SizeBytes { get; init; }

    public string ContentType { get; init; } = "";
}
