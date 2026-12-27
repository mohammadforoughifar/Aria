using Microsoft.EntityFrameworkCore;
using Northwind.Core.Mapping;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Realtime;
using Northwind.Core.Services.Security;
using Northwind.Data.Entities.Commerce;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Commerce;

/// <summary>
/// نصب و راه‌اندازی به‌جایِ دانلود: مشتری ماژولِ خریداری‌شده را برایِ نصب درخواست
/// می‌دهد (حضوری یا آنلاین) و وضعیتش را می‌بیند؛ مدیر همان درخواست‌ها را
/// زمان‌بندی و دنبال می‌کند.
/// </summary>
public interface IInstallationService
{
    /// <summary>ماژول‌هایی که کاربر خریداری کرده و می‌تواند برایشان نصب درخواست کند.</summary>
    Task<IReadOnlyList<InstallableProductViewModel>> InstallableAsync(Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<InstallationRequestViewModel>> ListMineAsync(Guid userId, CancellationToken ct = default);

    Task<InstallationRequestViewModel> CreateAsync(Guid userId, CreateInstallationInput input, CancellationToken ct = default);

    Task<IReadOnlyList<InstallableProductViewModel>> AdminInstallableAsync(Guid customerId, CancellationToken ct = default);
    Task<InstallationRequestViewModel> AdminCreateAsync(Guid customerId, CreateInstallationInput input, CancellationToken ct = default);

    Task<InstallationRequestViewModel> CancelAsync(Guid userId, Guid id, CancellationToken ct = default);

    Task<PagedViewModel<InstallationRequestViewModel>> AdminListAsync(
        ListQuery query, InstallationStatus? status, InstallationMethod? method, CancellationToken ct = default);

    Task<InstallationRequestViewModel> UpdateAsync(Guid id, UpdateInstallationInput input, CancellationToken ct = default);

    /// <summary>شمارِ درخواست‌هایِ باز — برایِ کارتِ پیشخوان و نوارِ کنار.</summary>
    Task<InstallationSummaryViewModel> SummaryAsync(Guid? userId, CancellationToken ct = default);
}

/// <summary>ماژولی که مشتری خریده است و می‌تواند برایش درخواستِ نصب بدهد.</summary>
public sealed record InstallableProductViewModel(
    Guid ProductId,
    string ProductName,
    string ProductSlug,
    string? ProductImage,
    string AccentColor,
    string Platform,
    /// <summary>آخرین درخواستِ این مشتری برایِ همین ماژول (اگر باشد).</summary>
    InstallationStatus? LastRequestStatus,
    DateTime? LastRequestedAt,
    string? CategoryIcon = null,
    string? CategorySlug = null);

public sealed class InstallationService : IInstallationService
{
    private readonly NorthwindDbContext _db;
    private readonly ICurrentUser _current;
    private readonly INotifyService _notify;

    public InstallationService(NorthwindDbContext db, ICurrentUser current, INotifyService notify)
    {
        _db = db;
        _current = current;
        _notify = notify;
    }

    /* ----------------------- ماژول‌هایِ قابلِ نصب ----------------------- */
    public async Task<IReadOnlyList<InstallableProductViewModel>> InstallableAsync(Guid userId, CancellationToken ct = default)
    {
        // همان معیارِ حقِ استفاده که پیش‌تر حقِ دانلود می‌داد: سفارشِ پرداخت‌شده
        // یا لایسنسِ فعال — نه وضعیتِ نسخه/فایل.
        var purchased = await _db.OrderItems
            .Where(i => i.Order!.UserId == userId
                     && i.Order.Payment != null
                     && i.Order.Payment.Status == PaymentStatus.Succeeded)
            .Select(i => i.ProductId)
            .Distinct()
            .ToListAsync(ct);

        var licensed = await _db.Licenses
            .Where(l => l.UserId == userId && l.Status == LicenseStatus.Active)
            .Select(l => l.ProductId)
            .Distinct()
            .ToListAsync(ct);

        var owned = purchased.Concat(licensed).Distinct().ToList();
        if (owned.Count == 0) return Array.Empty<InstallableProductViewModel>();

        var products = await _db.Products.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => owned.Contains(p.Id))
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Id, p.Name, p.Slug, p.HeroImage, p.AccentColor, p.Platform,
                CategoryIcon = p.Category != null ? p.Category.Icon : null,
                CategorySlug = p.Category != null ? p.Category.Slug : null
            })
            .ToListAsync(ct);

        var lastRequests = await _db.InstallationRequests.AsNoTracking()
            .Where(r => r.UserId == userId && owned.Contains(r.ProductId))
            .GroupBy(r => r.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Status = g.OrderByDescending(x => x.CreatedAt).Select(x => x.Status).First(),
                CreatedAt = g.Max(x => x.CreatedAt)
            })
            .ToListAsync(ct);

        var byProduct = lastRequests.ToDictionary(x => x.ProductId, x => x);

        return products.Select(p =>
        {
            byProduct.TryGetValue(p.Id, out var last);
            return new InstallableProductViewModel(
                p.Id, p.Name, p.Slug, p.HeroImage, p.AccentColor, p.Platform,
                last?.Status, last?.CreatedAt, p.CategoryIcon, p.CategorySlug);
        }).ToList();
    }

    // Only the admin endpoint calls these methods; retain customer ownership and duplicate checks.
    private async Task RequireCustomerAsync(Guid customerId, CancellationToken ct)
    {
        if (!_current.IsAdmin) throw new ForbiddenException("این کار فقط برای مدیر مجاز است.");
        var customer = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == customerId, ct)
            ?? throw new NotFoundException("مشتری", customerId);
        if (customer.Role != Role.Customer)
            throw new BadRequestException("برای درخواست نصب، حساب مشتری را انتخاب کنید.", "customer_required");
    }

    public async Task<IReadOnlyList<InstallableProductViewModel>> AdminInstallableAsync(Guid customerId, CancellationToken ct = default)
    {
        await RequireCustomerAsync(customerId, ct);
        return await InstallableAsync(customerId, ct);
    }

    public async Task<InstallationRequestViewModel> AdminCreateAsync(Guid customerId, CreateInstallationInput input, CancellationToken ct = default)
    {
        await RequireCustomerAsync(customerId, ct);
        if (!Enum.IsDefined(input.Method))
            throw new BadRequestException("روش نصب معتبر نیست.", "invalid_installation_method");
        if (input.OrderId is { } orderId && !await _db.OrderItems.AnyAsync(i =>
                i.OrderId == orderId && i.ProductId == input.ProductId && i.Order!.UserId == customerId &&
                i.Order.Payment != null && i.Order.Payment.Status == PaymentStatus.Succeeded, ct))
            throw new BadRequestException("سفارش پرداخت‌شده برای این مشتری و محصول معتبر نیست.", "invalid_order");
        return await CreateAsync(customerId, input, ct);
    }

    /* ------------------------- درخواست‌هایِ من ------------------------- */
    public async Task<IReadOnlyList<InstallationRequestViewModel>> ListMineAsync(Guid userId, CancellationToken ct = default)
        => await _db.InstallationRequests.AsNoTracking()
            .Include(r => r.Product).ThenInclude(p => p!.Category)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => ToViewModel(r, false))
            .ToListAsync(ct);

    public async Task<InstallationRequestViewModel> CreateAsync(Guid userId, CreateInstallationInput input, CancellationToken ct = default)
    {
        if (!Northwind.Shared.IranPhone.IsValidOptional(input.Phone))
            throw new BadRequestException("شمارهٔ تماس معتبر وارد کنید.", "invalid_phone");
        var product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == input.ProductId, ct)
            ?? throw new NotFoundException("ماژول", input.ProductId);

        // حقِ استفاده: خریدِ پرداخت‌شده یا لایسنسِ فعال.
        var owns = await _db.OrderItems.AnyAsync(i => i.ProductId == product.Id
                && i.Order!.UserId == userId
                && i.Order.Payment != null
                && i.Order.Payment.Status == PaymentStatus.Succeeded, ct)
            || await _db.Licenses.AnyAsync(l => l.ProductId == product.Id
                && l.UserId == userId && l.Status == LicenseStatus.Active, ct);

        if (!owns)
            throw new BusinessRuleException(
                "برایِ این ماژول سفارشِ پرداخت‌شده‌ای ثبت نشده است؛ ابتدا ماژول را بخرید.",
                "not_purchased");

        if (input.Method == InstallationMethod.InPerson &&
            (string.IsNullOrWhiteSpace(input.Address) || string.IsNullOrWhiteSpace(input.City)))
            throw new BadRequestException(
                "برایِ نصبِ حضوری، نشانی و شهر لازم است.", "address_required");

        if (input.PreferredAt is { } at && at < DateTime.UtcNow.AddHours(-1))
            throw new BadRequestException("زمانِ دلخواه نمی‌تواند در گذشته باشد.", "preferred_in_past");

        // درخواستِ بازِ تکراری جلویِ ثبتِ دوباره را می‌گیرد.
        var open = await _db.InstallationRequests.AnyAsync(r => r.UserId == userId
            && r.ProductId == product.Id
            && (r.Status == InstallationStatus.Pending ||
                r.Status == InstallationStatus.Scheduled ||
                r.Status == InstallationStatus.InProgress), ct);

        if (open)
            throw new BusinessRuleException(
                "برایِ این ماژول یک درخواستِ باز دارید؛ تا بسته نشود درخواستِ تازه لازم نیست.",
                "installation_already_open");

        var order = input.OrderId is null
            ? null
            : await _db.Orders.AsNoTracking()
                .Where(o => o.Id == input.OrderId && o.UserId == userId)
                .Select(o => new { o.Id, o.OrderNumber })
                .FirstOrDefaultAsync(ct);

        var request = new InstallationRequest
        {
            UserId = userId,
            ProductId = product.Id,
            OrderId = order?.Id,
            OrderNumber = order?.OrderNumber,
            Method = input.Method,
            Status = InstallationStatus.Pending,
            PreferredAt = input.PreferredAt?.ToUniversalTime(),
            Address = Clean(input.Address),
            City = Clean(input.City),
            Phone = Northwind.Shared.IranPhone.Normalize(input.Phone),
            Notes = Clean(input.Notes)
        };

        _db.InstallationRequests.Add(request);
        await _db.SaveChangesAsync(ct);

        await _notify.SendToRoleAsync(
            Role.Admin,
            "درخواستِ نصبِ تازه",
            $"{product.Name} — {RealtimeText.Method(request.Method)}",
            "info",
            "/dashboard/admin/requests/installations",
            ct: ct);

        return await GetOneAsync(request.Id, ct);
    }

    public async Task<InstallationRequestViewModel> CancelAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var request = await _db.InstallationRequests
            .Include(r => r.Product).ThenInclude(p => p!.Category)
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("درخواستِ نصب", id);

        if (request.UserId != userId && !_current.IsAdmin)
            throw new ForbiddenException("این درخواست به شما تعلق ندارد.");

        if (request.Status is InstallationStatus.Completed or InstallationStatus.Canceled)
            throw new BusinessRuleException("این درخواست بسته شده است و لغو نمی‌شود.", "installation_closed");

        request.Status = InstallationStatus.Canceled;
        request.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        // اگر مدیر لغو کرده، به مشتری خبر می‌رود؛ اگر مشتری لغو کرده، به مدیران.
        if (_current.IsAdmin)
        {
            await _notify.SendAsync(
                request.UserId,
                "درخواستِ نصبِ شما لغو شد",
                request.Product?.Name,
                "warning",
                "/dashboard/installations",
                ct: ct);
        }
        else
        {
            await _notify.SendToRoleAsync(
                Role.Admin,
                "مشتری درخواستِ نصب را لغو کرد",
                request.Product?.Name,
                "warning",
                "/dashboard/admin/requests/installations",
                ct: ct);
        }

        return ToViewModel(request, _current.IsAdmin);
    }

    /* ---------------------------- پنلِ مدیر ---------------------------- */
    public async Task<PagedViewModel<InstallationRequestViewModel>> AdminListAsync(
        ListQuery query, InstallationStatus? status, InstallationMethod? method, CancellationToken ct = default)
    {
        var q = _db.InstallationRequests.AsNoTracking()
            .Include(r => r.Product).ThenInclude(p => p!.Category)
            .Include(r => r.User)
            .AsQueryable();

        if (status is not null) q = q.Where(r => r.Status == status);
        if (method is not null) q = q.Where(r => r.Method == method);

        // درخواست‌هایِ باز اول، بعد تازه‌ترین‌ها.
        q = q.OrderBy(r => r.Status == InstallationStatus.Completed || r.Status == InstallationStatus.Canceled)
             .ThenByDescending(r => r.CreatedAt);

        return await q.ToPagedAsync(query, r => ToViewModel(r, true), ct);
    }

    public async Task<InstallationRequestViewModel> UpdateAsync(Guid id, UpdateInstallationInput input, CancellationToken ct = default)
    {
        var request = await _db.InstallationRequests
            .Include(r => r.Product).ThenInclude(p => p!.Category)
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("درخواستِ نصب", id);

        request.Status = input.Cancel ? InstallationStatus.Canceled : input.Status;
        request.ScheduledAt = input.Cancel ? null : input.ScheduledAt?.ToUniversalTime();
        request.TechnicianName = Clean(input.TechnicianName);
        request.SupportNote = Clean(input.SupportNote);

        request.CompletedAt = request.Status is InstallationStatus.Completed or InstallationStatus.Canceled
            ? request.CompletedAt ?? DateTime.UtcNow
            : null;

        await _db.SaveChangesAsync(ct);

        var statusText = RealtimeText.Installation(request.Status);
        await _notify.SendAsync(
            request.UserId,
            "وضعیتِ درخواستِ نصبِ شما به‌روز شد",
            $"{request.Product?.Name} — {statusText}",
            RealtimeText.Tone(request.Status),
            "/dashboard/installations",
            ct: ct);

        return await GetOneAsync(request.Id, ct);
    }

    public async Task<InstallationSummaryViewModel> SummaryAsync(Guid? userId, CancellationToken ct = default)
    {
        var q = _db.InstallationRequests.AsNoTracking();
        if (userId is not null) q = q.Where(r => r.UserId == userId);

        var counts = await q.GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int Of(InstallationStatus s) => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0;

        return new InstallationSummaryViewModel(
            Of(InstallationStatus.Pending),
            Of(InstallationStatus.Scheduled),
            Of(InstallationStatus.InProgress),
            Of(InstallationStatus.Completed),
            Of(InstallationStatus.Canceled));
    }

    /* ------------------------------ کمکی ------------------------------ */
    private async Task<InstallationRequestViewModel> GetOneAsync(Guid id, CancellationToken ct)
    {
        var row = await _db.InstallationRequests.AsNoTracking()
            .Include(r => r.Product).ThenInclude(p => p!.Category)
            .Include(r => r.User)
            .FirstAsync(r => r.Id == id, ct);

        return ToViewModel(row, true);
    }

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>نگاشت به مدلِ نمایش + متن‌هایِ فارسیِ وضعیت و روش.</summary>
    internal static InstallationRequestViewModel ToViewModel(InstallationRequest r, bool includeSupportFields)
        => new(
            r.Id,
            r.ProductId,
            r.Product?.Name ?? "",
            r.Product?.Slug ?? "",
            r.Product?.HeroImage,
            r.OrderNumber,
            r.Method,
            r.Status,
            r.PreferredAt,
            r.ScheduledAt,
            r.Address,
            r.City,
            r.Phone,
            r.Notes,
            includeSupportFields ? r.SupportNote : null,
            r.TechnicianName,
            r.CompletedAt,
            r.CreatedAt,
            includeSupportFields ? r.User?.FullName : null,
            includeSupportFields ? r.User?.Email : null,
            StatusText(r.Status),
            MethodText(r.Method),
            r.Product?.Category?.Icon,
            r.Product?.Category?.Slug,
            includeSupportFields ? r.User?.AvatarUrl : null);

    public static string StatusText(InstallationStatus status) => status switch
    {
        InstallationStatus.Pending => "در انتظارِ هماهنگی",
        InstallationStatus.Scheduled => "زمان‌بندی‌شده",
        InstallationStatus.InProgress => "در حالِ نصب",
        InstallationStatus.Completed => "نصب شد",
        InstallationStatus.Canceled => "لغو شده",
        _ => "نامشخص"
    };

    public static string MethodText(InstallationMethod method) => method switch
    {
        InstallationMethod.InPerson => "حضوری",
        InstallationMethod.Online => "آنلاین (راه‌دوری)",
        _ => "نامشخص"
    };
}
