using Northwind.Data.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Entities.Identity;

namespace Northwind.Data.Entities.Content;

/// <summary>
/// تجربهٔ یک مشتری برایِ نمایش در صفحهٔ نخست — سه‌گونه: متن، فایلِ صوتی یا
/// فایلِ ویدیویی. همهٔ این‌ها را مدیر از پنل بارگذاری و ویرایش می‌کند؛
/// هیچ‌چیز در سورس سخت‌نویسی نشده است.
/// </summary>
public class Testimonial : EntityBase
{
    public string AuthorName { get; set; } = "";
    public string AuthorRole { get; set; } = "";
    public string Company { get; set; } = "";

    /// <summary>
    /// متنِ تجربه. برایِ «متن» خودِ نقلِ‌قول است و اجباری؛ برایِ صدا و ویدیو
    /// یک توضیحِ کوتاهِ همراه (عنوانِ کلیپ) است.
    /// </summary>
    public string Quote { get; set; } = "";

    public int Rating { get; set; } = 5;

    /// <summary>متن، صدا یا ویدیو.</summary>
    public TestimonialKind Kind { get; set; } = TestimonialKind.Text;

    /// <summary>نشانیِ فایلِ صدا/ویدیو (مثلِ <c>/files/….mp3</c>)؛ برایِ متن تهی است.</summary>
    public string? MediaUrl { get; set; }

    /// <summary>تصویرِ پوسترِ ویدیو (اختیاری) — تا پیش از پخش، همین دیده می‌شود.</summary>
    public string? PosterUrl { get; set; }

    /// <summary>مدتِ فایل بر حسبِ ثانیه (اختیاری) — برایِ نشان‌دادنِ «۰:۴۵» رویِ کارت.</summary>
    public int? DurationSeconds { get; set; }

    /// <summary>ترتیبِ نمایش؛ کوچک‌تر جلوتر. مساوی‌ها با تاریخِ ثبت مرتب می‌شوند.</summary>
    public int SortOrder { get; set; }

    /// <summary>نشر در صفحهٔ اصلی؛ ناشر می‌تواند موردی را بی‌نمایش کند.</summary>
    public bool IsPublished { get; set; } = true;

    /// <summary>
    /// صاحبِ تجربه، اگر مشتری خودش آن را از پنل فرستاده باشد. تجربه‌هایی که
    /// مدیر ثبت می‌کند کاربر ندارند (تهی).
    /// </summary>
    public Guid? UserId { get; set; }

    public User? User { get; set; }

    /// <summary>
    /// ماژولِ مرتبط، اگر این تجربه دربارهٔ یک محصولِ مشخص باشد. صفحهٔ همان محصول
    /// در پایین، تجربه‌هایِ همین ماژول را نشان می‌دهد؛ تهی یعنی تجربهٔ عمومیِ
    /// صفحهٔ اصلی. با حذفِ محصول، تجربه می‌ماند و این فیلد تهی می‌شود.
    /// </summary>
    public Guid? ProductId { get; set; }

    public Product? Product { get; set; }

    /// <summary>
    /// وضعیتِ بازبینی. تجربهٔ مشتری با «در انتظار» ثبت می‌شود و تا مدیر
    /// تأییدش نکند در صفحهٔ اصلی دیده نمی‌شود.
    /// </summary>
    public TestimonialStatus Status { get; set; } = TestimonialStatus.Approved;
}
