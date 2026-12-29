using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Services.Common;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Commerce;

/// <summary>
/// Stores unpriced package selections. Checkout must reject these rows until
/// authoritative pricing, entitlements, snapshots and order handling exist.
/// </summary>
public static class PackageCart
{
    private const int AllPlatforms = 7; // Web/Desktop=1, Android=2, iOS=4

    internal static int TypeKey(int deliveryType) => deliveryType == 2 ? 2 : 1;

    internal static int DefaultPlatform(Category category, int deliveryType)
    {
        var value = deliveryType == 2 ? category.CloudDefaultPlatform : category.LocalDefaultPlatform;
        return value is 1 or 2 or 4 ? value : 1;
    }

    public static IQueryable<PackageCartSelection> Owned(NorthwindDbContext db, string? sessionKey, Guid? userId)
    {
        var guest = CartSession.GuestReadKey(sessionKey);
        // Rows linked to a pending checkout order are no longer cart rows.
        if (userId is { } id && id != Guid.Empty)
            return db.PackageCartSelections.Where(x => x.OrderId == null && (x.UserId == id || (x.UserId == null && guest != null && x.SessionKey == guest)));
        if (guest is not null) return db.PackageCartSelections.Where(x => x.OrderId == null && x.UserId == null && x.SessionKey == guest);
        return db.PackageCartSelections.Where(_ => false);
    }

    // On login, adopt unambiguous guest rows so they follow the account across
    // devices. Conflicting categories remain visible as two rows for explicit resolution.
    public static async Task AdoptGuestAsync(NorthwindDbContext db, string? sessionKey, Guid? userId, CancellationToken ct)
    {
        var guest = CartSession.GuestReadKey(sessionKey);
        if (userId is not { } user || user == Guid.Empty || guest is null) return;
        var guestRows = await db.PackageCartSelections.Where(x => x.UserId == null && x.SessionKey == guest).ToListAsync(ct);
        if (guestRows.Count == 0) return;
        var ownKeys = (await db.PackageCartSelections.Where(x => x.UserId == user).Select(x => new { x.CategoryId, x.DeliveryType }).ToListAsync(ct))
            .Select(x => (x.CategoryId, TypeKey(x.DeliveryType))).ToHashSet();
        foreach (var row in guestRows.Where(x => !ownKeys.Contains((x.CategoryId, TypeKey(x.DeliveryType)))))
        {
            row.UserId = user;
            row.SessionKey = CartSession.ForUser(user);
        }
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("سبد هم‌زمان تغییر کرد؛ دوباره تلاش کنید.", "package_cart_conflict"); }
    }

    private static List<Guid>? ParseIds(string? json)
    {
        try { return JsonSerializer.Deserialize<List<Guid>>(json ?? ""); }
        catch (JsonException) { return null; }
    }

    private static bool ProductSupports(Product p, int flags)
        => ((flags & 1) == 0 || (p.Platforms & (PlatformKind.Web | PlatformKind.Windows)) != 0)
        && ((flags & 2) == 0 || p.Platforms.HasFlag(PlatformKind.Android))
        && ((flags & 4) == 0 || p.Platforms.HasFlag(PlatformKind.Ios));

    internal static bool Valid(Category? category, IReadOnlyList<Product> products, IReadOnlyList<Guid>? ids,
        int platforms, int users, int companies, int deliveryType)
    {
        if (category is null) return false;
        var prices = deliveryType == 2
            ? (Web: category.CloudWebPriceToman, Android: category.CloudAndroidPriceToman, Ios: category.CloudIosPriceToman)
            : (Web: category.PackageWebPriceToman, Android: category.PackageAndroidPriceToman, Ios: category.PackageIosPriceToman);
        if (prices.Web is null || prices.Android is null || prices.Ios is null) return false;
        // The admin-chosen default platform always belongs to the package.
        var effective = platforms | DefaultPlatform(category, deliveryType);
        if (platforms < 0 || (platforms & ~AllPlatforms) != 0 || ((effective & 6) != 0 && !category.AllowMobileAddons)) return false;
        var minUsers = Math.Max(1, category.UsersIncluded);
        var minCompanies = Math.Max(1, category.CompaniesIncluded);
        var maxCompanies = category.AllowMultiCompany ? Math.Min((long)int.MaxValue, (long)minCompanies + Math.Max(0, category.MaxExtraCompanies)) : minCompanies;
        if (users < minUsers || companies < minCompanies || companies > maxCompanies) return false;
        if (ids is null || ids.Count is < 1 or > 1000 || ids.Any(id => id == Guid.Empty) || ids.Distinct().Count() != ids.Count || products.Count != ids.Count) return false;
        return products.All(p => p.IsActive && p.CategoryId == category.Id && ProductSupports(p, effective)
            && (deliveryType != 2 || p.CloudEnabled));
    }

    public static async Task<IReadOnlyList<PackageCartSelectionView>> DescribeAsync(
        NorthwindDbContext db, string? sessionKey, Guid? userId, CancellationToken ct)
    {
        var rows = await Owned(db, sessionKey, userId).AsNoTracking().Include(x => x.Category).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        if (rows.Count == 0) return Array.Empty<PackageCartSelectionView>();
        var parsed = rows.ToDictionary(x => x.Id, x => ParseIds(x.ProductIdsJson));
        var allIds = parsed.Values.Where(x => x is not null).SelectMany(x => x!).Distinct().ToArray();
        var allProducts = await db.Products.AsNoTracking().Where(p => allIds.Contains(p.Id)).ToListAsync(ct);
        var byId = allProducts.ToDictionary(p => p.Id);
        var conflicts = rows.GroupBy(x => (x.CategoryId, TypeKey(x.DeliveryType))).Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet();
        return rows.Select(row => {
            var ids = parsed[row.Id];
            var products = (ids ?? new List<Guid>()).Where(byId.ContainsKey).Select(id => byId[id]).ToList();
            var views = (ids ?? new List<Guid>()).Select(id => new PackageCartProductView(id, byId.GetValueOrDefault(id)?.Name ?? "محصول ناموجود")).ToList();
            return new PackageCartSelectionView(row.Id, row.CategoryId, row.Category?.Name ?? "دسته ناموجود", row.Platforms,
                row.Users, row.Companies, views, !Valid(row.Category, products, ids, row.Platforms, row.Users, row.Companies, row.DeliveryType), conflicts.Contains((row.CategoryId, TypeKey(row.DeliveryType))))
                { DeliveryType = TypeKey(row.DeliveryType) };
        }).ToList();
    }

    public static async Task SaveAsync(NorthwindDbContext db, Guid categoryId, PackageCartSelectionInput input, Guid? userId, CancellationToken ct)
    {
        var writeKey = CartSession.RequireWriteKey(input.SessionKey, userId);
        var category = await db.Categories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == categoryId, ct)
            ?? throw new NotFoundException("دسته", categoryId);
        var ids = input.ProductIds;
        if (ids is null || ids.Count is < 1 or > 1000 || ids.Any(x => x == Guid.Empty) || ids.Distinct().Count() != ids.Count)
            throw new BadRequestException("حداقل یک محصول معتبر و بدون تکرار انتخاب کنید.", "package_products_invalid");
        var products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        if (input.DeliveryType is not (1 or 2))
            throw new BadRequestException("نوع تحویل بسته معتبر نیست.", "package_delivery_type_invalid");
        if (!Valid(category, products, ids, input.Platforms, input.Users, input.Companies, input.DeliveryType))
            throw new BadRequestException("انتخاب بسته، نسخه‌ها، محصولات یا امکانات معتبر نیست؛ اطلاعات را تازه کنید.", "package_selection_invalid");

        var existing = (await Owned(db, input.SessionKey, userId).Where(x => x.CategoryId == categoryId).ToListAsync(ct))
            .Where(x => TypeKey(x.DeliveryType) == input.DeliveryType).ToList();
        if (existing.Count > 1)
            throw new ConflictException("این دسته هم در سبد حساب و هم مهمان وجود دارد؛ ابتدا یکی را از سبد حذف کنید.", "package_cart_merge_conflict");
        var row = existing.SingleOrDefault();
        if (row is null)
        {
            row = new PackageCartSelection { UserId = userId is { } u && u != Guid.Empty ? u : null, SessionKey = writeKey, CategoryId = categoryId, DeliveryType = input.DeliveryType };
            db.PackageCartSelections.Add(row);
        }
        else if (userId is { } u && u != Guid.Empty && row.UserId is null)
        {
            // Explicit save adopts this browser's guest selection into the signed-in account.
            row.UserId = u;
            row.SessionKey = writeKey;
        }
        row.DeliveryType = input.DeliveryType;
        row.Platforms = input.Platforms;
        row.Users = input.Users;
        row.Companies = input.Companies;
        row.ProductIdsJson = JsonSerializer.Serialize(ids);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("سبد هم‌زمان تغییر کرد؛ آن را تازه کرده و دوباره تلاش کنید.", "package_cart_conflict"); }
    }

    public static async Task RemoveAsync(NorthwindDbContext db, Guid id, string? sessionKey, Guid? userId, CancellationToken ct)
    {
        var row = await Owned(db, sessionKey, userId).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("بستهٔ سبد", id);
        db.PackageCartSelections.Remove(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("سبد تغییر کرده است؛ دوباره تلاش کنید.", "package_cart_conflict"); }
    }
}
