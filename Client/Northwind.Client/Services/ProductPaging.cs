using Northwind.Client.Contracts;

namespace Northwind.Client.Services;

/// <summary>
/// خواندنِ چند صفحهٔ محصول در یک درخواستِ منطقی.
///
/// <para>
/// سرور سقفِ <c>pageSize</c> دارد (<c>ListQuery.MaxPageSize = 100</c>) و مقدارِ
/// بیشتر را با ۴۰۰ رد می‌کند. پیش‌تر بعضی صفحه‌ها <c>PageSize = 200</c> می‌فرستادند
/// و در نتیجه فهرستِ خالی می‌گرفتند — بدونِ هیچ پیامی. این کمکی می‌گذارد صفحه
/// هر چقدر بخواهد، و خودش صفحه‌ها را پشتِ‌سرِ‌هم می‌خواند.
/// </para>
/// </summary>
public static class ProductPaging
{
    /// <summary>هم‌گام با <c>Northwind.Core.Models.Common.ListQuery.MaxPageSize</c>.</summary>
    public const int MaxPageSize = 100;

    /// <summary>سقفِ ایمنی تا یک صفحه نتواند صدها درخواست بفرستد.</summary>
    public const int MaxWanted = 500;

    /// <summary>
    /// تا <c>query.PageSize</c> محصول می‌خواند (سقفِ <see cref="MaxWanted"/>).
    /// خروجی همیشه صادق است: اگر صفحه‌ای خطا بدهد، همان‌قدر که خوانده شده برمی‌گردد
    /// و باقی نمی‌ماند؛ تشخیصِ خطا با <see cref="IStoreApi.LastError"/> است.
    /// </summary>
    public static async Task<IReadOnlyList<ProductListItemDto>> FetchAsync(
        this IStoreApi api, ProductQuery query, CancellationToken ct = default)
    {
        var wanted = Math.Clamp(query.PageSize, 1, MaxWanted);
        var collected = new List<ProductListItemDto>(wanted);
        var page = Math.Max(1, query.Page);

        while (collected.Count < wanted)
        {
            ct.ThrowIfCancellationRequested();

            var take = Math.Min(MaxPageSize, wanted - collected.Count);
            var result = await api.GetProductsAsync(query with { Page = page, PageSize = take });

            if (result.Items.Count == 0) break;

            collected.AddRange(result.Items);

            // آخرین صفحه یا خطا در خواندن ← تمام
            if (result.Items.Count < take || page >= result.Meta.TotalPages) break;

            page++;
        }

        return collected;
    }
}
