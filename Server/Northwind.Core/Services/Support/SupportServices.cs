using Microsoft.EntityFrameworkCore;
using Northwind.Core.Mapping;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Realtime;
using Northwind.Core.Models.Common;
using Northwind.Core.Models.Support;
using Northwind.Data.Entities.Support;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Support;

public interface ITicketService
{
    Task<TicketDetailViewModel> CreateAsync(NewTicketInput input, Guid userId, string authorName, CancellationToken ct = default);
    Task<PagedViewModel<TicketViewModel>> ListMineAsync(Guid userId, ListQuery query, TicketStatus? status = null, CancellationToken ct = default);
    Task<TicketDetailViewModel> GetAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct = default);
    Task<TicketDetailViewModel> AddMessageAsync(Guid id, AddTicketMessageInput input, Guid userId, string authorName, bool isAdmin, CancellationToken ct = default);
    Task<TicketDetailViewModel> CloseAsync(Guid id, Guid userId, bool isAdmin, string authorName, CancellationToken ct = default);
    Task<PagedViewModel<TicketViewModel>> AdminListAsync(ListQuery query, TicketStatus? status, CancellationToken ct = default);
    Task<TicketDetailViewModel> UpdateStatusAsync(Guid id, UpdateTicketStatusInput input, string staffName, CancellationToken ct = default);
}

public sealed class TicketService : ITicketService
{
    private readonly NorthwindDbContext _db;
    private readonly INotifyService _notify;

    public TicketService(NorthwindDbContext db, INotifyService notify)
    {
        _db = db;
        _notify = notify;
    }

    public async Task<TicketDetailViewModel> CreateAsync(NewTicketInput input, Guid userId, string authorName, CancellationToken ct = default)
    {
        if (input.ProductId is not null && !await _db.Products.AnyAsync(p => p.Id == input.ProductId, ct))
            throw new BadRequestException("محصولِ انتخاب‌شده وجود ندارد.", "product_not_found");

        var now = DateTime.UtcNow;

        var ticket = new Ticket
        {
            Reference = await NextReferenceAsync(ct),
            UserId = userId,
            ProductId = input.ProductId,
            Subject = input.Subject.Trim(),
            Category = NormalizeCategory(input.Category),
            Priority = input.Priority,
            Status = TicketStatus.Open,
            Environment = input.Environment,
            CreatedAt = now,
            LastActivityAt = now
        };

        ticket.Messages.Add(new TicketMessage
        {
            AuthorName = authorName,
            IsStaff = false,
            Body = input.Message.Trim(),
            CreatedAt = now
        });

        _db.Tickets.Add(ticket);
        await _db.SaveChangesAsync(ct);

        await _notify.SendToRoleAsync(
            Role.Admin,
            "تیکتِ پشتیبانیِ تازه",
            $"{ticket.Reference} — {ticket.Subject}",
            "info",
            "/dashboard/admin/tickets",
            ct: ct);

        return await GetAsync(ticket.Id, userId, true, ct);
    }

    public async Task<PagedViewModel<TicketViewModel>> ListMineAsync(Guid userId, ListQuery query,
        TicketStatus? status = null, CancellationToken ct = default)
    {
        var q = _db.Tickets.AsNoTracking()
            .Include(t => t.User).Include(t => t.Product).Include(t => t.Messages)
            .Where(t => t.UserId == userId);

        if (status is not null) q = q.Where(t => t.Status == status);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(t => EF.Functions.Like(t.Subject, $"%{s}%")
                          || EF.Functions.Like(t.Reference, $"%{s}%"));
        }

        return await q.OrderByDescending(t => t.LastActivityAt)
                      .ToPagedAsync(query, t => t.ToViewModel(), ct);
    }

    public async Task<TicketDetailViewModel> GetAsync(Guid id, Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.AsNoTracking()
            .Include(t => t.User).Include(t => t.Product).Include(t => t.Messages)
            .FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("تیکت", id);

        if (!isAdmin && ticket.UserId != userId)
            throw new ForbiddenException("این تیکت به شما تعلق ندارد.");

        return ticket.ToDetail();
    }

    public async Task<TicketDetailViewModel> AddMessageAsync(Guid id, AddTicketMessageInput input, Guid userId, string authorName, bool isAdmin, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.Include(t => t.Messages).FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("تیکت", id);

        if (!isAdmin && ticket.UserId != userId)
            throw new ForbiddenException("این تیکت به شما تعلق ندارد.");

        if (ticket.Status is TicketStatus.Closed)
            throw new ConflictException("این تیکت بسته شده است؛ برایِ پیامِ تازه تیکتِ جدید بزنید.", "ticket_closed");

        var now = DateTime.UtcNow;

        ticket.Messages.Add(new TicketMessage
        {
            AuthorName = isAdmin ? (string.IsNullOrWhiteSpace(authorName) ? "پشتیبانی" : authorName) : authorName,
            IsStaff = isAdmin,
            Body = input.Body.Trim(),
            CreatedAt = now
        });

        ticket.LastActivityAt = now;

        /* وضعیتِ پس از پیام:
             · «بسته» فقط اگر فرستنده خودش خواسته باشد (کادرِ «تیکت را ببند»)؛
             · «حل‌شده» را فقط پشتیبانی می‌تواند اعلام کند؛
             · وگرنه قاعدهٔ همیشگی: پیامِ پشتیبانی ← در انتظارِ مشتری،
               پیامِ مشتری ← در حالِ بررسی.                                      */
        ticket.Status = input.Status switch
        {
            TicketStatus.Closed => TicketStatus.Closed,
            TicketStatus.Resolved when isAdmin => TicketStatus.Resolved,
            _ => isAdmin ? TicketStatus.WaitingCustomer : TicketStatus.InProgress
        };

        await _db.SaveChangesAsync(ct);

        if (isAdmin)
        {
            // پاسخِ پشتیبانی ← به خودِ صاحبِ تیکت (گروهِ شخصی، نه گروهِ نقش).
            await _notify.SendAsync(
                ticket.UserId,
                "پاسخِ تازه در تیکتِ شما",
                ticket.Subject,
                "info",
                $"/dashboard/tickets/{ticket.Id}",
                fromName: authorName,
                ct: ct);
        }
        else
        {
            await _notify.SendToRoleAsync(
                Role.Admin,
                "پیامِ تازه از مشتری در تیکت",
                $"{ticket.Reference} — {ticket.Subject}",
                "info",
                "/dashboard/admin/tickets",
                fromName: authorName,
                ct: ct);
        }

        return await GetAsync(id, userId, true, ct);
    }

    /// <summary>
    /// بستنِ تیکت بدونِ نوشتنِ پاسخ — دکمهٔ «بستن تیکت» در پنلِ مشتری و مدیر.
    /// صاحبِ تیکت و مدیر هر دو اجازه دارند؛ یک‌بار نوشتنِ یادداشت در رشته هم
    /// ثبت می‌شود تا معلوم بماند چه‌کسی و کِی بست.
    /// </summary>
    public async Task<TicketDetailViewModel> CloseAsync(
        Guid id, Guid userId, bool isAdmin, string authorName, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.Include(t => t.Messages).FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("تیکت", id);

        if (!isAdmin && ticket.UserId != userId)
            throw new ForbiddenException("این تیکت به شما تعلق ندارد.");

        // بسته‌بودن دوباره‌خطا ندارد — دکمه ممکن است دو بار زده شود.
        if (ticket.Status is TicketStatus.Closed) return await GetAsync(id, userId, true, ct);

        var now = DateTime.UtcNow;

        ticket.Messages.Add(new TicketMessage
        {
            AuthorName = isAdmin
                ? (string.IsNullOrWhiteSpace(authorName) ? "پشتیبانی" : authorName)
                : authorName,
            IsStaff = isAdmin,
            Body = isAdmin ? "تیکت توسطِ پشتیبانی بسته شد." : "تیکت توسطِ مشتری بسته شد.",
            CreatedAt = now
        });

        ticket.Status = TicketStatus.Closed;
        ticket.LastActivityAt = now;

        await _db.SaveChangesAsync(ct);

        if (isAdmin)
        {
            await _notify.SendAsync(
                ticket.UserId,
                "تیکتِ شما بسته شد",
                $"{ticket.Reference} — بسته",
                "info",
                $"/dashboard/tickets/{ticket.Id}",
                fromName: authorName,
                ct: ct);
        }
        else
        {
            await _notify.SendToRoleAsync(
                Role.Admin,
                "مشتری تیکت را بست",
                $"{ticket.Reference} — {ticket.Subject}",
                "info",
                "/dashboard/admin/tickets",
                fromName: authorName,
                ct: ct);
        }

        return await GetAsync(id, userId, true, ct);
    }

    public async Task<PagedViewModel<TicketViewModel>> AdminListAsync(ListQuery query, TicketStatus? status, CancellationToken ct = default)
    {
        var q = _db.Tickets.AsNoTracking()
            .Include(t => t.User).Include(t => t.Product).Include(t => t.Messages)
            .AsQueryable();

        if (status is not null) q = q.Where(t => t.Status == status);

        if (query.Search is not null)
        {
            var s = query.Search;
            q = q.Where(t => EF.Functions.Like(t.Subject, $"%{s}%")
                          || EF.Functions.Like(t.Reference, $"%{s}%")
                          || EF.Functions.Like(t.User!.Email, $"%{s}%"));
        }

        q = q.OrderByDescending(t => t.LastActivityAt);
        return await q.ToPagedAsync(query, t => t.ToViewModel(), ct);
    }

    public async Task<TicketDetailViewModel> UpdateStatusAsync(Guid id, UpdateTicketStatusInput input, string staffName, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.Include(t => t.Messages).FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("تیکت", id);

        var now = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(input.Reply))
        {
            ticket.Messages.Add(new TicketMessage
            {
                AuthorName = string.IsNullOrWhiteSpace(staffName) ? "پشتیبانی" : staffName,
                IsStaff = true,
                Body = input.Reply.Trim(),
                CreatedAt = now
            });
        }

        ticket.Status = input.Status;
        ticket.LastActivityAt = now;

        await _db.SaveChangesAsync(ct);

        await _notify.SendAsync(
            ticket.UserId,
            "وضعیتِ تیکتِ شما تغییر کرد",
            $"{ticket.Reference} — {RealtimeText.Ticket(input.Status)}",
            RealtimeText.Tone(input.Status),
            $"/dashboard/tickets/{ticket.Id}",
            fromName: staffName,
            ct: ct);

        return await GetAsync(id, ticket.UserId, true, ct);
    }

    /// <summary>
    /// دستهٔ تیکت همیشه فارسی ذخیره می‌شود. نسخه‌هایِ قدیمیِ کلاینت مقدارِ
    /// انگلیسی («Technical»، «Billing»…) می‌فرستادند؛ این‌جا به معادلِ فارسی
    /// برگردانده می‌شوند تا داده‌هایِ قدیمی و تازه یک‌دست باشند.
    /// </summary>
    private static string NormalizeCategory(string? value)
    {
        var v = value?.Trim();

        return v switch
        {
            null or "" => "عمومی",
            "Technical" => "فنی",
            "Billing" => "مالی و پرداخت",
            "Licensing" => "لایسنس",
            "Feature Request" => "درخواستِ قابلیت",
            "General" => "عمومی",
            _ => v
        };
    }

    private async Task<string> NextReferenceAsync(CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        var count = await _db.Tickets.CountAsync(ct) + 1;

        for (var i = 0; i < 1000; i++)
        {
            var candidate = $"TK-{year}-{count + i:D4}";
            if (!await _db.Tickets.AnyAsync(t => t.Reference == candidate, ct)) return candidate;
        }

        return $"TK-{year}-{Guid.NewGuid():N}"[..16];
    }
}

/* ============================== اعلان‌ها ============================== */

public interface INotificationService
{
    Task<PagedViewModel<NotificationViewModel>> ListMineAsync(Guid userId, ListQuery query, bool unreadOnly, CancellationToken ct = default);
    Task<int> UnreadCountAsync(Guid userId, CancellationToken ct = default);
    Task<NotificationViewModel> MarkReadAsync(Guid id, Guid userId, CancellationToken ct = default);
    Task<int> MarkAllReadAsync(Guid userId, CancellationToken ct = default);
}

public sealed class NotificationService : INotificationService
{
    private readonly NorthwindDbContext _db;

    public NotificationService(NorthwindDbContext db) => _db = db;

    public async Task<PagedViewModel<NotificationViewModel>> ListMineAsync(Guid userId, ListQuery query, bool unreadOnly, CancellationToken ct = default)
    {
        var q = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);

        if (unreadOnly) q = q.Where(n => !n.IsRead);

        q = q.OrderByDescending(n => n.CreatedAt);
        return await q.ToPagedAsync(query, n => n.ToViewModel(), ct);
    }

    public Task<int> UnreadCountAsync(Guid userId, CancellationToken ct = default)
        => _db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);

    public async Task<NotificationViewModel> MarkReadAsync(Guid id, Guid userId, CancellationToken ct = default)
    {
        var notification = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct)
            ?? throw new NotFoundException("اعلان", id);

        if (notification.UserId != userId)
            throw new ForbiddenException("این اعلان برایِ شما نیست.");

        notification.IsRead = true;
        await _db.SaveChangesAsync(ct);
        return notification.ToViewModel();
    }

    public async Task<int> MarkAllReadAsync(Guid userId, CancellationToken ct = default)
    {
        var unread = await _db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync(ct);
        if (unread.Count == 0) return 0;

        foreach (var n in unread) n.IsRead = true;
        await _db.SaveChangesAsync(ct);
        return unread.Count;
    }
}
