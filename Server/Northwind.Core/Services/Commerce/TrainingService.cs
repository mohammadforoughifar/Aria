using Microsoft.EntityFrameworkCore;
using Northwind.Core.Mapping;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Realtime;
using Northwind.Core.Services.Messaging;
using Northwind.Core.Services.Security;
using Northwind.Data.Entities.Commerce;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Commerce;

/// <summary>
/// آکادمی: مشتری از صفحهٔ «آموزش» درخواستِ دوره می‌دهد (حضوری، آنلاین یا
/// ویدیویی) و آکادمی آن را تماس، زمان‌بندی و برگزار می‌کند.
///
/// <para>
/// قواعدِ کاری که این‌جا نگه داشته می‌شوند:
/// <list type="bullet">
///   <item>هر کاربر/شماره فقط یک درخواستِ باز در ۲۴ ساعتِ گذشته می‌تواند داشته
///   باشد؛ جلوگیری از ثبتِ تکراری با یک کلیکِ دوباره.</item>
///   <item>مشتری فقط درخواست‌هایِ خودش را می‌بیند و فقط تا پیش از «زمان‌بندی»
///   می‌تواند لغو کند.</item>
///   <item>هر تغییرِ وضعیت از سمتِ آکادمی برایِ مشتری اعلان می‌سازد (در پایگاه‌داده
///   و رویِ سوکت)؛ ثبتِ درخواست هم اعلانِ مدیران را می‌سازد.</item>
///   <item>یادداشتِ داخلی هرگز به مشتری نمی‌رسد — نگاشتِ سمتِ مشتری آن را خالی
///   می‌کند.</item>
/// </list>
/// </para>
/// </summary>
public interface ITrainingService
{
    Task<TrainingRequestViewModel> CreateAsync(Guid? userId, CreateTrainingRequestInput input, CancellationToken ct = default);

    /// <summary>درخواست‌هایِ خودِ مشتری (بدونِ یادداشتِ داخلی).</summary>
    Task<IReadOnlyList<TrainingRequestViewModel>> ListMineAsync(Guid userId, CancellationToken ct = default);

    Task<TrainingRequestViewModel> CancelAsync(Guid userId, Guid id, CancellationToken ct = default);

    Task<PagedViewModel<TrainingRequestViewModel>> AdminListAsync(
        ListQuery query, TrainingStatus? status, TrainingMode? mode, string? search, CancellationToken ct = default);

    Task<TrainingRequestViewModel> AdminUpdateAsync(Guid id, UpdateTrainingRequestInput input, CancellationToken ct = default);

    Task<TrainingSummaryViewModel> SummaryAsync(Guid? userId, CancellationToken ct = default);
}

public sealed class TrainingService : ITrainingService
{
    private readonly NorthwindDbContext _db;
    private readonly INotifyService _notify;
    private readonly ISmsService _sms;

    public TrainingService(NorthwindDbContext db, INotifyService notify, ISmsService sms)
    {
        _db = db;
        _notify = notify;
        _sms = sms;
    }

    /* ------------------------------- ثبت ------------------------------- */

    public async Task<TrainingRequestViewModel> CreateAsync(
        Guid? userId, CreateTrainingRequestInput input, CancellationToken ct = default)
    {
        var name = (input.FullName ?? "").Trim();
        var phone = NormalizePhone(input.Phone);
        var topic = (input.Topic ?? "").Trim();

        if (name.Length < 3)
            throw new BadRequestException("نام و نام خانوادگی را کامل بنویسید.", "training_name_required");

        if (phone.Length < 10)
            throw new BadRequestException("شمارهٔ تماس معتبر نیست (دست‌کم ۱۰ رقم).", "training_phone_invalid");

        if (topic.Length < 2)
            throw new BadRequestException("عنوانِ دوره را انتخاب یا بنویسید.", "training_topic_required");

        /* یک درخواستِ باز در ۲۴ ساعتِ گذشته کافی است؛ دوبار کلیک نباید دو
           رکورد و دو تماس بسازد.                                        */
        var since = DateTime.UtcNow.AddHours(-24);
        var duplicate = await _db.TrainingRequests.AnyAsync(r => r.Phone == phone
                                                              && r.CreatedAt >= since
                                                              && (r.Status == TrainingStatus.New
                                                                  || r.Status == TrainingStatus.Contacted
                                                                  || r.Status == TrainingStatus.Scheduled), ct);

        if (duplicate)
            throw new BusinessRuleException(
                "برایِ این شماره یک درخواستِ آموزشِ باز ثبت شده است؛ کارشناسِ آکادمی به‌زودی تماس می‌گیرد.",
                "training_request_duplicate");

        Guid? productId = null;
        string? productName = null;
        if (input.ProductId is { } pid && pid != Guid.Empty)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == pid, ct);
            if (product is null)
                throw new BadRequestException("ماژولِ انتخاب‌شده پیدا نشد.", "training_product_missing");

            productId = product.Id;
            productName = product.Name;
        }

        var request = new TrainingRequest
        {
            RequestNumber = await NextNumberAsync(ct),
            UserId = userId,
            FullName = name,
            Phone = phone,
            Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim(),
            Company = string.IsNullOrWhiteSpace(input.Company) ? null : input.Company.Trim(),
            City = string.IsNullOrWhiteSpace(input.City) ? null : input.City.Trim(),
            Topic = topic,
            ProductId = productId,
            Mode = input.Mode,
            Level = input.Level,
            Participants = Math.Clamp(input.Participants, 1, 200),
            PreferredAt = input.PreferredAt?.ToUniversalTime(),
            TimeSlot = input.TimeSlot,
            Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
            Status = TrainingStatus.New
        };

        _db.TrainingRequests.Add(request);
        await _db.SaveChangesAsync(ct);

        request.Product = productId is null
            ? null
            : await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct);

        // رشتهٔ کارِ آکادمی: اعلانِ همهٔ مدیران با شمارهٔ پیگیری برایِ ارجاع.
        await _notify.SendToRoleAsync(
            Role.Admin,
            "درخواستِ آموزشِ تازه",
            $"{request.RequestNumber} — {request.FullName} · {request.Topic}",
            "info",
            "/dashboard/admin/requests/training",
            ct: ct);

        // اگر کاربر واردشده بود، تأییدِ ثبت با شمارهٔ پیگیری به خودش هم می‌رسد.
        if (userId is { } uid && uid != Guid.Empty)
        {
            await _notify.SendAsync(
                uid,
                "درخواستِ آموزش ثبت شد",
                $"{request.RequestNumber} — {request.Topic}. کارشناسِ آکادمی تماس می‌گیرد.",
                "success",
                "/dashboard/training",
                ct: ct);
        }

        // پیامک هرگز مسیرِ کاری را نمی‌شکند (داخلِ سرویس در try/catch است).
        await _sms.NotifyTrainingRequestAsync(request.Phone, request.FullName, request.Topic,
            request.RequestNumber, ct);

        return ToViewModel(request);
    }

    /* ------------------------------ مشتری ------------------------------ */

    public async Task<IReadOnlyList<TrainingRequestViewModel>> ListMineAsync(Guid userId, CancellationToken ct = default)
    {
        var rows = await _db.TrainingRequests.AsNoTracking()
            .Include(r => r.Product)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

        return rows.Select(r => ToViewModel(r, hideAdminNote: true)).ToList();
    }

    public async Task<TrainingRequestViewModel> CancelAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var request = await _db.TrainingRequests
                .Include(r => r.Product)
                .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("درخواستِ آموزش", id);

        if (request.UserId != userId)
            throw new ForbiddenException("این درخواستِ آموزش به حسابِ شما تعلق ندارد.");

        if (request.Status is TrainingStatus.Completed or TrainingStatus.Canceled)
            throw new BusinessRuleException(
                "این درخواست دیگر قابلِ لغو نیست.", "training_not_cancelable");

        // پس از زمان‌بندی، لغو باید با هماهنگیِ آکادمی باشد (مدرس رزرو شده است).
        if (request.Status == TrainingStatus.Scheduled)
            throw new BusinessRuleException(
                "این دوره زمان‌بندی شده است؛ برایِ لغو یا جابه‌جایی با آکادمی تماس بگیرید.",
                "training_scheduled_locked");

        request.Status = TrainingStatus.Canceled;
        request.CanceledByCustomer = true;
        await _db.SaveChangesAsync(ct);

        await _notify.SendToRoleAsync(
            Role.Admin,
            "مشتری درخواستِ آموزش را لغو کرد",
            $"{request.RequestNumber} — {request.FullName}",
            "warning",
            "/dashboard/admin/requests/training",
            ct: ct);

        return ToViewModel(request, hideAdminNote: true);
    }

    /* ------------------------------- مدیر ------------------------------- */

    public async Task<PagedViewModel<TrainingRequestViewModel>> AdminListAsync(
        ListQuery query, TrainingStatus? status, TrainingMode? mode, string? search, CancellationToken ct = default)
    {
        var q = _db.TrainingRequests.AsNoTracking().Include(r => r.Product).AsQueryable();

        if (status is { } s) q = q.Where(r => r.Status == s);
        if (mode is { } m) q = q.Where(r => r.Mode == m);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            q = q.Where(r => r.RequestNumber.Contains(term)
                          || r.FullName.Contains(term)
                          || r.Phone.Contains(term)
                          || r.Topic.Contains(term)
                          || (r.Company != null && r.Company.Contains(term)));
        }

        query.Normalize();

        var total = await q.CountAsync(ct);
        var rows = await q
            .OrderByDescending(r => r.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var pages = (int)Math.Ceiling(total / (double)query.PageSize);

        return new PagedViewModel<TrainingRequestViewModel>(
            rows.Select(r => ToViewModel(r)).ToList(),
            new PagedMetaViewModel(query.Page, query.PageSize, total, pages == 0 ? 1 : pages));
    }

    public async Task<TrainingRequestViewModel> AdminUpdateAsync(
        Guid id, UpdateTrainingRequestInput input, CancellationToken ct = default)
    {
        var request = await _db.TrainingRequests
                .Include(r => r.Product)
                .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("درخواستِ آموزش", id);

        var previous = request.Status;
        var next = input.Cancel ? TrainingStatus.Canceled : input.Status;

        if (next == TrainingStatus.Scheduled && input.ScheduledAt is null)
            throw new BadRequestException(
                "برایِ وضعیتِ «زمان‌بندی‌شده» تاریخ و ساعتِ برگزاری لازم است.", "training_schedule_required");

        request.Status = next;
        request.ScheduledAt = input.ScheduledAt?.ToUniversalTime();
        request.TrainerName = string.IsNullOrWhiteSpace(input.TrainerName) ? null : input.TrainerName.Trim();
        request.QuotedPriceToman = input.QuotedPriceToman;
        request.AdminNote = string.IsNullOrWhiteSpace(input.AdminNote) ? null : input.AdminNote.Trim();

        if (next is TrainingStatus.Contacted && request.ContactedAt is null)
            request.ContactedAt = DateTime.UtcNow;

        if (next == TrainingStatus.Completed)
        {
            request.CompletedAt = DateTime.UtcNow;
            if (request.ContactedAt is null) request.ContactedAt = DateTime.UtcNow;
        }

        if (input.Cancel) request.CanceledByCustomer = false;

        await _db.SaveChangesAsync(ct);

        /* اعلانِ مشتری فقط وقتی چیزی عوض شده باشد و فقط برایِ درخواستی که
           حساب دارد؛ درخواستِ مهمان پیگیریِ تلفنی می‌شود.                  */
        if (request.UserId is { } userId && userId != Guid.Empty
            && (previous != request.Status || input.ScheduledAt is not null || input.QuotedPriceToman is not null))
        {
            var when = request.ScheduledAt is { } at
                ? $" — {RealtimeText.Date(at)} ساعتِ {RealtimeText.Date(at, "HH:mm")}"
                : "";

            await _notify.SendAsync(
                userId,
                $"وضعیتِ درخواستِ آموزشِ شما: {RealtimeText.Training(request.Status)}",
                $"{request.RequestNumber} — {request.Topic}{when}",
                RealtimeText.Tone(request.Status),
                "/dashboard/training",
                ct: ct);
        }

        return ToViewModel(request);
    }

    public async Task<TrainingSummaryViewModel> SummaryAsync(Guid? userId, CancellationToken ct = default)
    {
        var q = _db.TrainingRequests.AsNoTracking();

        var newCount = await q.CountAsync(r => r.Status == TrainingStatus.New, ct);
        var contacted = await q.CountAsync(r => r.Status == TrainingStatus.Contacted, ct);
        var scheduled = await q.CountAsync(r => r.Status == TrainingStatus.Scheduled, ct);
        var completed = await q.CountAsync(r => r.Status == TrainingStatus.Completed, ct);
        var canceled = await q.CountAsync(r => r.Status == TrainingStatus.Canceled, ct);

        var mine = userId is { } uid && uid != Guid.Empty
            ? await q.CountAsync(r => r.UserId == uid, ct)
            : 0;

        return new TrainingSummaryViewModel(
            newCount, contacted, scheduled, completed, canceled,
            newCount + contacted + scheduled, mine);
    }

    /* ------------------------------ کمکی ------------------------------ */

    /// <summary>
    /// نگاشت به مدلِ نمایش. <paramref name="hideAdminNote"/> برایِ سمتِ مشتری
    /// همیشه روشن است: یادداشتِ داخلیِ آکادمی هرگز به مرورگرِ مشتری نمی‌رود.
    /// </summary>
    internal static TrainingRequestViewModel ToViewModel(TrainingRequest r, bool hideAdminNote = false)
        => new(
            r.Id,
            r.RequestNumber,
            r.UserId,
            r.FullName,
            r.Phone,
            r.Email,
            r.Company,
            r.City,
            r.Topic,
            r.ProductId,
            r.Product?.Name,
            r.Product?.Slug,
            r.Mode,
            r.Level,
            r.Participants,
            r.PreferredAt,
            r.TimeSlot,
            r.Notes,
            r.Status,
            r.ScheduledAt,
            r.TrainerName,
            r.QuotedPriceToman,
            hideAdminNote ? null : r.AdminNote,
            r.ContactedAt,
            r.CompletedAt,
            r.CanceledByCustomer,
            r.CreatedAt,
            RealtimeText.Training(r.Status));

    /// <summary>شمارهٔ پیگیری: <c>TR-{سال}-{چهاررقم}</c> و یکتا.</summary>
    private async Task<string> NextNumberAsync(CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        var count = await _db.TrainingRequests.CountAsync(ct) + 1;

        for (var i = 0; i < 1000; i++)
        {
            var candidate = $"TR-{year}-{count + i:D4}";
            if (!await _db.TrainingRequests.AnyAsync(r => r.RequestNumber == candidate, ct)) return candidate;
        }

        return $"TR-{year}-{Guid.NewGuid():N}"[..20];
    }

    /// <summary>ارقامِ فارسی/عربی → لاتین و حذفِ فاصله/خطِ تیره (شمارهٔ تماس).</summary>
    internal static string NormalizePhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";

        var sb = new System.Text.StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            if (ch is >= '۰' and <= '۹') sb.Append((char)('0' + (ch - '۰')));
            else if (ch is >= '٠' and <= '٩') sb.Append((char)('0' + (ch - '٠')));
            else if (char.IsAsciiDigit(ch) || ch == '+') sb.Append(ch);
        }

        return sb.ToString();
    }
}
