using Microsoft.EntityFrameworkCore;
using Northwind.Core.Mapping;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Messaging;
using Northwind.Core.Services.Realtime;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Catalog;
using Northwind.Core.Models.Content;
using Northwind.Core.Models.Support;
using Northwind.Data.Entities.Content;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Content;

public interface IContentService
{
    Task<PagedViewModel<ArticleViewModel>> ArticlesAsync(bool publishedOnly, ListQuery query, CancellationToken ct = default);
    Task<ArticleViewModel> ArticleBySlugAsync(string slug, CancellationToken ct = default);

    /// <summary>دسته‌هایِ یکتایِ مقاله‌هایِ منتشرشده — برایِ صافیِ صفحهٔ وبلاگ.</summary>
    Task<IReadOnlyList<string>> ArticleCategoriesAsync(CancellationToken ct = default);
    Task<ArticleViewModel> CreateArticleAsync(ArticleInput input, CancellationToken ct = default);
    Task<ArticleViewModel> UpdateArticleAsync(Guid id, ArticleInput input, CancellationToken ct = default);
    Task DeleteArticleAsync(Guid id, CancellationToken ct = default);

    /// <summary>تجربه‌هایِ مشتری که مدیر منتشر کرده است — با ترتیبِ نمایش.</summary>
    /// <summary>
    /// تجربه‌هایِ منتشرشده. با <paramref name="productId"/> فقط تجربه‌هایِ همان
    /// محصول برمی‌گردد (صفحهٔ جزییاتِ محصول)، وگرنه تجربه‌هایِ عمومیِ صفحهٔ اصلی.
    /// </summary>
    Task<IReadOnlyList<TestimonialViewModel>> TestimonialsAsync(Guid? productId = null, CancellationToken ct = default);

    /// <summary>همهٔ تجربه‌ها (منتشرشده و نشده) برایِ پنلِ مدیر.</summary>
    Task<IReadOnlyList<TestimonialViewModel>> TestimonialsAdminAsync(CancellationToken ct = default);

    Task<TestimonialViewModel> CreateTestimonialAsync(TestimonialInput input, CancellationToken ct = default);
    Task<TestimonialViewModel> UpdateTestimonialAsync(Guid id, TestimonialInput input, CancellationToken ct = default);
    Task DeleteTestimonialAsync(Guid id, CancellationToken ct = default);

    /// <summary>تأیید یا ردِ تجربه‌ای که مشتری فرستاده است.</summary>
    Task<TestimonialViewModel> SetTestimonialStatusAsync(Guid id, TestimonialStatus status, CancellationToken ct = default);

    /// <summary>تجربه را در سکشنِ صفحهٔ اصلی می‌گذارد یا از آن برمی‌دارد.</summary>
    Task<TestimonialViewModel> SetTestimonialPublishedAsync(Guid id, bool isPublished, CancellationToken ct = default);

    /// <summary>تجربه‌هایِ یک مشتریِ مشخص — برایِ بخشِ «مشتریان» در پنلِ مدیر.</summary>
    Task<IReadOnlyList<TestimonialViewModel>> TestimonialsOfUserAsync(Guid userId, CancellationToken ct = default);

    /* ---------------------- تجربهٔ خودِ مشتری ---------------------- */

    /// <summary>تجربه‌هایِ خودم (هر وضعیتی) برایِ پنلِ کاربر.</summary>
    Task<IReadOnlyList<TestimonialViewModel>> MyTestimonialsAsync(Guid userId, CancellationToken ct = default);

    /// <summary>ثبتِ تجربهٔ تازه توسطِ مشتری؛ همیشه «در انتظارِ تأیید» می‌مانَد.</summary>
    Task<TestimonialViewModel> SubmitMyTestimonialAsync(Guid userId, CustomerTestimonialInput input, CancellationToken ct = default);

    /// <summary>ویرایشِ تجربهٔ خودم؛ فقط تا وقتی تأیید نشده است.</summary>
    Task<TestimonialViewModel> UpdateMyTestimonialAsync(Guid userId, Guid id, CustomerTestimonialInput input, CancellationToken ct = default);

    Task DeleteMyTestimonialAsync(Guid userId, Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<FaqViewModel>> FaqsAsync(CancellationToken ct = default);

    Task<SiteSettingsViewModel> SettingsAsync(CancellationToken ct = default);
    Task<SiteSettingsViewModel> UpdateSettingsAsync(SiteSettingsInput input, CancellationToken ct = default);
}

public sealed class ContentService : IContentService
{
    /// <summary>ساعت‌هایِ پاسخ‌گوییِ پیش‌فرض، وقتی مدیر چیزی ثبت نکرده باشد.</summary>
    public const string DefaultSupportHours =
        "شنبه تا چهارشنبه: ۹:۰۰ – ۱۸:۰۰\nپنج‌شنبه: ۹:۰۰ – ۱۴:۰۰\nمواردِ بحرانی: همیشه";

    private readonly NorthwindDbContext _db;
    private readonly INotifyService _notify;

    public ContentService(NorthwindDbContext db, INotifyService notify)
    {
        _db = db;
        _notify = notify;
    }

    /* ------------------------------ مقالات ------------------------------ */

    public async Task<PagedViewModel<ArticleViewModel>> ArticlesAsync(bool publishedOnly, ListQuery query, CancellationToken ct = default)
    {
        var q = _db.Articles.AsNoTracking().AsQueryable();

        if (publishedOnly) q = q.Where(a => a.IsPublished);

        if (query.Search is not null)
        {
            var s = query.Search;
            q = q.Where(a => EF.Functions.Like(a.Title, $"%{s}%") || EF.Functions.Like(a.Excerpt, $"%{s}%"));
        }

        q = q.OrderByDescending(a => a.PublishedAt);
        return await q.ToPagedAsync(query, a => a.ToViewModel(), ct);
    }

    public async Task<IReadOnlyList<string>> ArticleCategoriesAsync(CancellationToken ct = default)
        => await _db.Articles.AsNoTracking()
            .Where(a => a.IsPublished && a.Category != null && a.Category != "")
            .Select(a => a.Category!)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync(ct);

    public async Task<ArticleViewModel> ArticleBySlugAsync(string slug, CancellationToken ct = default)
    {
        var article = await _db.Articles.AsNoTracking().FirstOrDefaultAsync(a => a.Slug == slug, ct)
            ?? throw new NotFoundException("مقاله", slug);

        return article.ToViewModel();
    }

    public async Task<ArticleViewModel> CreateArticleAsync(ArticleInput input, CancellationToken ct = default)
    {
        var slug = await UniqueSlugAsync(input.Slug, input.Title, null, ct);

        var article = new Article
        {
            Slug = slug,
            Title = input.Title.Trim(),
            Excerpt = input.Excerpt.Trim(),
            Body = input.Body,
            Category = input.Category,
            IsPublished = input.IsPublished,
            PublishedAt = DateTime.UtcNow,
            ReadMinutes = input.ReadMinutes
        };

        _db.Articles.Add(article);
        await _db.SaveChangesAsync(ct);
        return article.ToViewModel();
    }

    public async Task<ArticleViewModel> UpdateArticleAsync(Guid id, ArticleInput input, CancellationToken ct = default)
    {
        var article = await _db.Articles.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("مقاله", id);

        article.Slug = await UniqueSlugAsync(input.Slug, input.Title, id, ct);
        article.Title = input.Title.Trim();
        article.Excerpt = input.Excerpt.Trim();
        article.Body = input.Body;
        article.Category = input.Category;
        article.IsPublished = input.IsPublished;
        article.ReadMinutes = input.ReadMinutes;

        await _db.SaveChangesAsync(ct);
        return article.ToViewModel();
    }

    public async Task DeleteArticleAsync(Guid id, CancellationToken ct = default)
    {
        var article = await _db.Articles.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("مقاله", id);

        _db.Articles.Remove(article);
        await _db.SaveChangesAsync(ct);
    }

    /* ------------------------------ نقلِ‌قول و پرسش ------------------------------ */

    public async Task<IReadOnlyList<TestimonialViewModel>> TestimonialsAsync(
        Guid? productId = null, CancellationToken ct = default)
    {
        var query = _db.Testimonials.AsNoTracking()
            .Include(t => t.User).Include(t => t.Product)
            .Where(t => t.IsPublished && t.Status == TestimonialStatus.Approved);

        query = productId is { } id
            ? query.Where(t => t.ProductId == id)
            : query.Where(t => t.ProductId == null);

        return (await query
                .OrderBy(t => t.SortOrder).ThenByDescending(t => t.CreatedAt)
                .ToListAsync(ct))
            .Select(t => t.ToViewModel()).ToList();
    }

    public async Task<IReadOnlyList<TestimonialViewModel>> TestimonialsAdminAsync(CancellationToken ct = default)
        => (await _db.Testimonials.AsNoTracking()
                .Include(t => t.User).Include(t => t.Product)
                .OrderBy(t => t.SortOrder).ThenByDescending(t => t.CreatedAt)
                .ToListAsync(ct))
            .Select(t => t.ToViewModel()).ToList();

    public async Task<IReadOnlyList<TestimonialViewModel>> TestimonialsOfUserAsync(Guid userId, CancellationToken ct = default)
        => (await _db.Testimonials.AsNoTracking()
                .Include(t => t.User).Include(t => t.Product)
                .Where(t => t.UserId == userId)
                .OrderBy(t => t.SortOrder).ThenByDescending(t => t.CreatedAt)
                .ToListAsync(ct))
            .Select(t => t.ToViewModel()).ToList();

    public async Task<TestimonialViewModel> SetTestimonialStatusAsync(Guid id, TestimonialStatus status, CancellationToken ct = default)
    {
        var item = await _db.Testimonials.Include(t => t.User).FirstOrDefaultAsync(t => t.Id == id, ct)
                   ?? throw new NotFoundException("تجربهٔ مشتری", id);

        item.Status = status;

        // تأیید یعنی «برو رویِ سایت»؛ رد یعنی «فعلاً نرو».
        item.IsPublished = status == TestimonialStatus.Approved;

        await _db.SaveChangesAsync(ct);

        // تجربه‌ای که مدیر دستی ساخته کاربر ندارد؛ برایِ او اعلان ساخته نمی‌شود.
        if (item.UserId is { } ownerId)
        {
            await _notify.SendAsync(
                ownerId,
                "تجربهٔ شما بررسی شد",
                RealtimeText.Testimonial(status),
                RealtimeText.Tone(status),
                "/dashboard/my-testimonials",
                ct: ct);
        }

        return item.ToViewModel();
    }

    /// <summary>«در سکشن بماند یا نه» — جدا از «تأیید شدن».</summary>
    public async Task<TestimonialViewModel> SetTestimonialPublishedAsync(
        Guid id, bool isPublished, CancellationToken ct = default)
    {
        var item = await _db.Testimonials.Include(t => t.User).FirstOrDefaultAsync(t => t.Id == id, ct)
                   ?? throw new NotFoundException("تجربهٔ مشتری", id);

        /* جایگاه در سکشن از تأیید جداست: مدیر می‌تواند تجربه‌ای را تأییدشده نگه
           دارد ولی فعلاً از صفحهٔ اصلی بردارد. اگر تجربه‌ای که «در سکشن» گذاشته
           می‌شود هنوز تأیید نشده باشد، تأیید هم می‌شود. */
        item.IsPublished = isPublished;
        if (isPublished && item.Status != TestimonialStatus.Approved)
            item.Status = TestimonialStatus.Approved;

        await _db.SaveChangesAsync(ct);
        return item.ToViewModel();
    }

    /* ------------------------- تجربهٔ خودِ مشتری ------------------------- */

    public async Task<IReadOnlyList<TestimonialViewModel>> MyTestimonialsAsync(Guid userId, CancellationToken ct = default)
        => (await _db.Testimonials.AsNoTracking()
                .Include(t => t.User)
                .Where(t => t.UserId == userId)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync(ct))
            .Select(t => t.ToViewModel()).ToList();

    public async Task<TestimonialViewModel> SubmitMyTestimonialAsync(Guid userId, CustomerTestimonialInput input, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("کاربر", userId);

        var item = new Testimonial
        {
            UserId = user.Id,
            AuthorName = string.IsNullOrWhiteSpace(user.FullName) ? user.Email ?? "کاربر" : user.FullName,
            AuthorRole = "",
            Company = user.Company ?? "",
            Rating = 5,
            Status = TestimonialStatus.Pending,
            IsPublished = false,

            // ته ِ صف می‌رود تا تجربه‌هایِ تأییدشدهٔ تازه بالا بمانند.
            SortOrder = 100
        };

        ApplyCustomer(item, input);

        _db.Testimonials.Add(item);
        await _db.SaveChangesAsync(ct);

        await _notify.SendToRoleAsync(
            Role.Admin,
            "تجربهٔ مشتریِ تازه — منتظرِ بررسی",
            item.AuthorName,
            "info",
            "/dashboard/admin/customers?tab=stories",
            fromName: item.AuthorName,
            ct: ct);

        item.User = user;
        return item.ToViewModel();
    }

    public async Task<TestimonialViewModel> UpdateMyTestimonialAsync(Guid userId, Guid id, CustomerTestimonialInput input, CancellationToken ct = default)
    {
        var item = await _db.Testimonials.Include(t => t.User)
                       .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct)
                   ?? throw new NotFoundException("تجربهٔ شما", id);

        if (item.Status == TestimonialStatus.Approved)
            throw new BadRequestException(
                "این تجربه تأیید و منتشر شده است؛ برایِ تغییرِ متن یا فایل، یک تجربهٔ تازه ثبت کنید.",
                "testimonial_locked");

        ApplyCustomer(item, input);

        // با هر ویرایش دوباره به صفِ بازبینی برمی‌گردد.
        item.Status = TestimonialStatus.Pending;
        item.IsPublished = false;

        await _db.SaveChangesAsync(ct);
        return item.ToViewModel();
    }

    public async Task DeleteMyTestimonialAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var item = await _db.Testimonials.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct)
                   ?? throw new NotFoundException("تجربهٔ شما", id);

        if (item.Status == TestimonialStatus.Approved)
            throw new BadRequestException(
                "این تجربه منتشر شده است و خودتان نمی‌توانید حذفش کنید؛ با پشتیبانی تماس بگیرید.",
                "testimonial_locked");

        _db.Testimonials.Remove(item);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>قاعده‌هایِ مشترکِ ثبت/ویرایشِ تجربهٔ مشتری.</summary>
    private static void ApplyCustomer(Testimonial item, CustomerTestimonialInput input)
    {
        var quote = (input.Quote ?? "").Trim();
        var media = string.IsNullOrWhiteSpace(input.MediaUrl) ? null : input.MediaUrl.Trim();

        switch (input.Kind)
        {
            case TestimonialKind.Text when quote.Length < 10:
                throw new BadRequestException(
                    "متنِ تجربه را بنویسید (حداقل ۱۰ نویسه).", "testimonial_quote_required");

            case TestimonialKind.Audio or TestimonialKind.Video when media is null:
                throw new BadRequestException(
                    input.Kind == TestimonialKind.Audio
                        ? "فایلِ صوتی بارگذاری نشده است؛ یک فایلِ mp3 یا m4a انتخاب کنید."
                        : "فایلِ ویدیویی بارگذاری نشده است؛ یک فایلِ mp4 یا webm انتخاب کنید.",
                    "testimonial_media_required");
        }

        if (media is not null && !IsSafeMediaUrl(media))
            throw new BadRequestException(
                "نشانیِ رسانه معتبر نیست.", "testimonial_media_url_invalid");

        var poster = string.IsNullOrWhiteSpace(input.PosterUrl) ? null : input.PosterUrl.Trim();
        if (poster is not null && !IsSafeMediaUrl(poster))
            throw new BadRequestException(
                "نشانیِ تصویرِ پوستر معتبر نیست.", "testimonial_poster_url_invalid");

        item.Kind = input.Kind;
        item.Quote = quote;
        item.MediaUrl = media;
        item.PosterUrl = poster;
        item.DurationSeconds = input.DurationSeconds is > 0 and <= 3600 ? input.DurationSeconds : null;
    }

    public async Task<TestimonialViewModel> CreateTestimonialAsync(TestimonialInput input, CancellationToken ct = default)
    {
        var item = new Testimonial();
        await ApplyAsync(item, input, ct);

        _db.Testimonials.Add(item);
        await _db.SaveChangesAsync(ct);

        return item.ToViewModel();
    }

    public async Task<TestimonialViewModel> UpdateTestimonialAsync(Guid id, TestimonialInput input, CancellationToken ct = default)
    {
        var item = await _db.Testimonials.FirstOrDefaultAsync(t => t.Id == id, ct)
                   ?? throw new NotFoundException("تجربهٔ مشتری", id);

        await ApplyAsync(item, input, ct);
        await _db.SaveChangesAsync(ct);

        return item.ToViewModel();
    }

    public async Task DeleteTestimonialAsync(Guid id, CancellationToken ct = default)
    {
        var item = await _db.Testimonials.FirstOrDefaultAsync(t => t.Id == id, ct)
                   ?? throw new NotFoundException("تجربهٔ مشتری", id);

        _db.Testimonials.Remove(item);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// قاعده‌هایِ مشترکِ ساخت و ویرایش: هر نوع، رسانهٔ خودش را لازم دارد و
    /// نشانیِ رسانه فقط می‌تواند فایلِ خودِ سایت یا نشانیِ امنِ بیرونی باشد.
    /// </summary>
    private async Task ApplyAsync(Testimonial item, TestimonialInput input, CancellationToken ct)
    {
        var name = (input.AuthorName ?? "").Trim();
        if (name.Length < 2)
            throw new BadRequestException("نامِ مشتری لازم است.", "testimonial_name_required");

        var quote = (input.Quote ?? "").Trim();
        var media = string.IsNullOrWhiteSpace(input.MediaUrl) ? null : input.MediaUrl.Trim();

        switch (input.Kind)
        {
            case TestimonialKind.Text when quote.Length < 10:
                throw new BadRequestException(
                    "برایِ تجربهٔ متنی، متنِ نقلِ‌قول را بنویسید (حداقل ۱۰ نویسه).",
                    "testimonial_quote_required");

            case TestimonialKind.Audio or TestimonialKind.Video when media is null:
                throw new BadRequestException(
                    input.Kind == TestimonialKind.Audio
                        ? "فایلِ صوتیِ تجربه بارگذاری نشده است؛ یک فایلِ mp3 یا m4a انتخاب کنید."
                        : "فایلِ ویدیوییِ تجربه بارگذاری نشده است؛ یک فایلِ mp4 یا webm انتخاب کنید.",
                    "testimonial_media_required");
        }

        if (media is not null && !IsSafeMediaUrl(media))
            throw new BadRequestException(
                "نشانیِ رسانه باید با /files/ شروع شود یا یک نشانیِ امنِ https باشد.",
                "testimonial_media_url_invalid");

        var poster = string.IsNullOrWhiteSpace(input.PosterUrl) ? null : input.PosterUrl.Trim();
        if (poster is not null && !IsSafeMediaUrl(poster))
            throw new BadRequestException(
                "نشانیِ تصویرِ پوستر معتبر نیست.", "testimonial_poster_url_invalid");

        item.AuthorName = name;
        item.AuthorRole = (input.AuthorRole ?? "").Trim();
        item.Company = (input.Company ?? "").Trim();
        item.Quote = quote;
        item.Rating = Math.Clamp(input.Rating, 1, 5);
        item.Kind = input.Kind;
        item.MediaUrl = media;
        item.PosterUrl = poster;
        item.DurationSeconds = input.DurationSeconds is > 0 and <= 3600 ? input.DurationSeconds : null;
        item.SortOrder = input.SortOrder;
        item.IsPublished = input.IsPublished;

        // محصولِ مرتبط (اختیاری): اگر شناسه داده شده باشد باید وجود داشته باشد.
        if (input.ProductId is { } productId)
        {
            var exists = await _db.Products.AnyAsync(pr => pr.Id == productId, ct);
            if (!exists)
                throw new NotFoundException("محصول", productId);

            item.ProductId = productId;
        }
        else
        {
            item.ProductId = null;
        }

        // تجربه‌ای که خودِ مدیر ثبت می‌کند نیازی به بازبینی ندارد.
        item.Status = TestimonialStatus.Approved;

        // اتصال به مشتری (اختیاری) — برایِ نمایش در پنلِ خودش.
        item.UserId = input.UserId;
    }

    private static bool IsSafeMediaUrl(string url)
        => url.StartsWith("/files/", StringComparison.OrdinalIgnoreCase)
           || url.StartsWith("/media/", StringComparison.OrdinalIgnoreCase)
           || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<FaqViewModel>> FaqsAsync(CancellationToken ct = default)
        => (await _db.Faqs.AsNoTracking().OrderBy(f => f.SortOrder).ToListAsync(ct))
            .Select(f => f.ToViewModel()).ToList();

    /* ------------------------------ تنظیمات ------------------------------ */

    public async Task<SiteSettingsViewModel> SettingsAsync(CancellationToken ct = default)
    {
        var settings = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        return settings?.ToViewModel() ?? new SiteSettingsViewModel(
            "", "", "", "", "", "", 1000, 14, false, "",
            About: AboutContentCodec.Defaults(),
            Agencies: AgenciesContentCodec.Defaults());
    }

    public async Task<SiteSettingsViewModel> UpdateSettingsAsync(SiteSettingsInput input, CancellationToken ct = default)
    {
        if (!Northwind.Shared.IranPhone.IsValidOptional(input.SupportPhone))
            throw new BadRequestException("شمارهٔ تلفن پشتیبانی معتبر نیست.", "invalid_phone");
        if (input.Agencies is not null && input.Agencies.Any(a => a is not null && !Northwind.Shared.IranPhone.IsValidOptional(a.Phone)))
            throw new BadRequestException("شمارهٔ تلفن یکی از نمایندگی‌ها معتبر نیست.", "invalid_phone");
        var settings = await _db.SiteSettings.FirstOrDefaultAsync(ct);

        if (settings is null)
        {
            settings = new SiteSettings { Id = SiteSettings.SingletonId };
            _db.SiteSettings.Add(settings);
        }

        settings.SiteName = input.SiteName;
        settings.SupportEmail = input.SupportEmail;
        settings.SalesEmail = input.SalesEmail;
        settings.SupportPhone = Northwind.Shared.IranPhone.Normalize(input.SupportPhone) ?? "";
        settings.HeroHeadline = input.HeroHeadline;
        settings.HeroSubheading = input.HeroSubheading;
        settings.TaxRateBps = input.TaxRateBps;
        settings.TrialDays = input.TrialDays;

        /* هزینهٔ نصبِ نسخهٔ لوکال (دورِ ۵۶): مبلغ و کلیدِ فعال/غیرفعال با هم
           ذخیره می‌شوند؛ مبلغِ منفی هرگز ذخیره نمی‌شود. */
        settings.InstallationFeeEnabled = input.InstallationFeeEnabled;
        settings.InstallationFeeToman = input.InstallationFeeToman < 0 ? 0 : input.InstallationFeeToman;
        settings.OfficeAddress = string.IsNullOrWhiteSpace(input.OfficeAddress) ? "" : input.OfficeAddress.Trim();
        settings.OfficeMapUrl = string.IsNullOrWhiteSpace(input.OfficeMapUrl) ? null : input.OfficeMapUrl.Trim();
        settings.MaintenanceMode = input.MaintenanceMode;
        settings.Announcement = input.Announcement;

        // لوگو فقط وقتی عوض می‌شود که چیزی فرستاده شده باشد؛ اگر تهی بیاید،
        // یعنی مدیر «حذف» را زده و لوگویِ پیش‌فرضِ سایت برمی‌گردد.
        settings.LogoUrl = string.IsNullOrWhiteSpace(input.LogoUrl) ? null : input.LogoUrl.Trim();

        // ساعت‌هایِ پاسخ‌گویی: متنِ آزاد با یک ردیف در هر خط. اگر مدیر خالی
        // بگذارد، متنِ پیش‌فرض می‌مانَد تا صفحهٔ تماس بی‌محتوا نشود.
        settings.SupportHours = string.IsNullOrWhiteSpace(input.SupportHours)
            ? DefaultSupportHours
            : input.SupportHours.Trim();

        // صفحهٔ «دربارهٔ ما» بخشی از همان تنظیماتِ تکی است. اگر کلاینتِ قدیمی
        // این شیء را نفرستد، مقدارِ قبلی دست نمی‌خورد؛ در غیر این صورت کلِ
        // محتوا با هم اعتبارسنجی و به‌صورتِ JSON ذخیره می‌شود.
        if (input.About is not null)
            settings.AboutJson = AboutContentCodec.Write(AboutContentCodec.Normalize(input.About));

        // نمایندگی‌ها هم از همان تنظیماتِ تکی خوانده می‌شوند. اگر کلاینتِ قدیمی
        // این فهرست را نفرستد، مقدارِ قبلی دست نمی‌خورد؛ در غیر این صورت کلِ
        // فهرست با هم اعتبارسنجی و به‌صورتِ JSON ذخیره می‌شود.
        if (input.Agencies is not null)
            settings.AgenciesJson = AgenciesContentCodec.Write(AgenciesContentCodec.Normalize(input.Agencies));

        if (input.SocialLinks is not null)
            settings.SocialLinksJson = SocialLinksCodec.Write(input.SocialLinks);

        if (input.SiteRules is not null)
            settings.SiteRules = input.SiteRules.Trim();

        await _db.SaveChangesAsync(ct);
        return settings.ToViewModel();
    }

    private async Task<string> UniqueSlugAsync(string? slug, string title, Guid? exceptId, CancellationToken ct)
    {
        const int maxSlugLength = 160; // Article.Slug database column
        var baseSlug = Slug.From(string.IsNullOrWhiteSpace(slug) ? title : slug);
        if (baseSlug.Length > maxSlugLength)
            baseSlug = baseSlug[..maxSlugLength].TrimEnd('-');

        var candidate = baseSlug;
        var i = 2;
        while (await _db.Articles.AnyAsync(a => a.Slug == candidate && a.Id != exceptId, ct))
        {
            var suffix = $"-{i++}";
            var prefix = baseSlug[..Math.Min(baseSlug.Length, maxSlugLength - suffix.Length)].TrimEnd('-');
            candidate = prefix + suffix;
        }

        return candidate;
    }
}

/* ======================== تماس و درخواستِ دمو ======================== */

public interface IContactService
{
    Task<ContactMessageViewModel> SendAsync(ContactInput input, CancellationToken ct = default);
    Task<PagedViewModel<ContactMessageViewModel>> ListAsync(ListQuery query, bool? unreadOnly, CancellationToken ct = default);
    Task<ContactMessageViewModel> MarkReadAsync(Guid id, CancellationToken ct = default);

    Task<DemoRequestViewModel> RequestDemoAsync(DemoRequestInput input, Guid? userId, CancellationToken ct = default);
    Task<PagedViewModel<DemoRequestViewModel>> MyDemoRequestsAsync(Guid userId, ListQuery query, CancellationToken ct = default);
    Task<PagedViewModel<DemoRequestViewModel>> DemoRequestsAsync(ListQuery query, DemoRequestStatus? status, CancellationToken ct = default);
    Task<DemoRequestViewModel> SetDemoStatusAsync(Guid id, DemoRequestStatus status, CancellationToken ct = default);
}

public sealed class ContactService : IContactService
{
    private readonly NorthwindDbContext _db;
    private readonly INotifyService _notify;
    private readonly ISmsService _sms;

    public ContactService(NorthwindDbContext db, INotifyService notify, ISmsService sms)
    {
        _db = db;
        _notify = notify;
        _sms = sms;
    }

    public async Task<ContactMessageViewModel> SendAsync(ContactInput input, CancellationToken ct = default)
    {
        if (!Northwind.Shared.IranPhone.IsValidOptional(input.Phone))
            throw new BadRequestException("شمارهٔ تماس معتبر نیست.", "invalid_phone");
        var message = new ContactMessage
        {
            Name = input.Name.Trim(),
            Email = input.Email.Trim(),
            Company = input.Company,
            Phone = Northwind.Shared.IranPhone.Normalize(input.Phone),
            Topic = string.IsNullOrWhiteSpace(input.Topic) ? "عمومی" : input.Topic,
            Message = input.Message.Trim()
        };

        _db.ContactMessages.Add(message);
        await _db.SaveChangesAsync(ct);

        /* پیامکِ «درخواستِ مشاوره» (دورِ ۴۱): خبر به مدیر، و اگر شماره داده باشد
           تأیید برایِ خودِ مشتری. خطایِ پیامک هرگز ثبتِ پیام را برنمی‌گرداند. */
        await _sms.NotifyConsultRequestAsync(message.Phone, message.Name, message.Topic, ct);

        return message.ToViewModel();
    }

    public async Task<PagedViewModel<ContactMessageViewModel>> ListAsync(ListQuery query, bool? unreadOnly, CancellationToken ct = default)
    {
        var q = _db.ContactMessages.AsNoTracking().AsQueryable();

        if (unreadOnly == true) q = q.Where(c => !c.IsRead);

        q = q.OrderByDescending(c => c.CreatedAt);
        return await q.ToPagedAsync(query, c => c.ToViewModel(), ct);
    }

    public async Task<ContactMessageViewModel> MarkReadAsync(Guid id, CancellationToken ct = default)
    {
        var message = await _db.ContactMessages.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("پیام", id);

        message.IsRead = true;
        await _db.SaveChangesAsync(ct);
        return message.ToViewModel();
    }

    public async Task<DemoRequestViewModel> RequestDemoAsync(DemoRequestInput input, Guid? userId, CancellationToken ct = default)
    {
        var phone = SmsPhone.Normalize(input.Phone)
            ?? throw new BadRequestException("شماره موبایل معتبر برای ثبت درخواست دمو لازم است.", "invalid_mobile");
        if (input.ProductId is not null && !await _db.Products.AnyAsync(p => p.Id == input.ProductId, ct))
            throw new BadRequestException("محصولِ انتخاب‌شده وجود ندارد.", "product_not_found");

        var request = new DemoRequest
        {
            UserId = userId,
            ProductId = input.ProductId,
            Name = input.Name.Trim(),
            Email = input.Email.Trim(),
            Company = input.Company,
            CompanySize = input.CompanySize,
            Topic = string.IsNullOrWhiteSpace(input.Topic) ? "عمومی" : input.Topic.Trim(),
            Phone = phone,
            Message = input.Message,
            Status = DemoRequestStatus.New
        };

        _db.DemoRequests.Add(request);
        await _db.SaveChangesAsync(ct);

        await _notify.SendToRoleAsync(
            Role.Admin,
            "درخواستِ دمویِ تازه",
            $"{request.Name} — {request.Topic}",
            "info",
            "/dashboard/admin/requests/demo",
            fromName: request.Name,
            ct: ct);

        await _sms.NotifyDemoRequestAsync(request.Phone, request.Name, request.Topic, ct);

        return await _db.DemoRequests.AsNoTracking()
            .Include(d => d.Product)
            .Where(d => d.Id == request.Id)
            .Select(d => d.ToViewModel())
            .FirstAsync(ct);
    }

    public async Task<PagedViewModel<DemoRequestViewModel>> MyDemoRequestsAsync(Guid userId, ListQuery query, CancellationToken ct = default)
    {
        var q = _db.DemoRequests.AsNoTracking().Include(d => d.Product)
            .Where(d => d.UserId == userId).OrderByDescending(d => d.CreatedAt);
        return await q.ToPagedAsync(query, d => d.ToViewModel(), ct);
    }

    public async Task<PagedViewModel<DemoRequestViewModel>> DemoRequestsAsync(ListQuery query, DemoRequestStatus? status, CancellationToken ct = default)
    {
        var q = _db.DemoRequests.AsNoTracking().Include(d => d.Product).AsQueryable();

        if (status is not null) q = q.Where(d => d.Status == status);

        if (query.Search is not null)
        {
            var s = query.Search;
            q = q.Where(d => EF.Functions.Like(d.Name, $"%{s}%")
                          || EF.Functions.Like(d.Email, $"%{s}%")
                          || EF.Functions.Like(d.Company!, $"%{s}%"));
        }

        q = q.OrderByDescending(d => d.CreatedAt);
        return await q.ToPagedAsync(query, d => d.ToViewModel(), ct);
    }

    public async Task<DemoRequestViewModel> SetDemoStatusAsync(Guid id, DemoRequestStatus status, CancellationToken ct = default)
    {
        var request = await _db.DemoRequests.Include(d => d.Product).FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException("درخواستِ دمو", id);

        request.Status = status;
        await _db.SaveChangesAsync(ct);
        return request.ToViewModel();
    }
}
