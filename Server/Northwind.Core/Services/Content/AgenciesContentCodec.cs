using System.Text.Json;
using Northwind.Core.Models.Content;

namespace Northwind.Core.Services.Content;

/// <summary>
/// سریال‌سازی، پاک‌سازی و مقادیرِ پیش‌فرضِ فهرستِ نمایندگی‌ها.
///
/// فهرست در ستونِ JSONِ همان رکوردِ تکیِ SiteSettings می‌نشیند؛ بنابراین
/// «تنظیماتِ سایت» مالکِ آن است، اما شکلِ API همچنان strongly-typed می‌مانَد.
/// فهرستِ خالیِ عمدی حفظ می‌شود و فقط نبودِ کاملِ محتوا به پیش‌فرض برمی‌گردد.
/// </summary>
public static class AgenciesContentCodec
{
    public const int MaxAgencies = 50;
    public const int MaxServicesPerAgency = 8;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>فهرستِ فعلیِ نمایندگی‌ها؛ برایِ نصبِ تازه و رکوردهایِ قدیمی.</summary>
    public static IReadOnlyList<AgencyViewModel> Defaults() => new[]
    {
        new AgencyViewModel(
            City: "تهران",
            Name: "فروغ آریا پارسیان — دفترِ مرکزی",
            Manager: "مهندس احمدی",
            Phone: "۰۲۱-۹۱۰۰۰۰۰۰",
            Email: "tehran@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "استقرار", "آموزش" },
            IsActive: true),
        new AgencyViewModel(
            City: "اصفهان",
            Name: "نمایندگی اصفهان",
            Manager: "مهندس کریمی",
            Phone: "۰۳۱-۳۶۲۰۰۰۰۰",
            Email: "isfahan@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "استقرار" },
            IsActive: true),
        new AgencyViewModel(
            City: "مشهد",
            Name: "نمایندگی مشهد",
            Manager: "مهندس رضوی",
            Phone: "۰۵۱-۳۸۴۰۰۰۰۰",
            Email: "mashhad@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "پشتیبانی" },
            IsActive: true),
        new AgencyViewModel(
            City: "شیراز",
            Name: "نمایندگی شیراز",
            Manager: "مهندس زارع",
            Phone: "۰۷۱-۳۲۳۰۰۰۰۰",
            Email: "shiraz@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "آموزش" },
            IsActive: true),
        new AgencyViewModel(
            City: "تبریز",
            Name: "نمایندگی تبریز",
            Manager: "مهندس صادقی",
            Phone: "۰۴۱-۳۳۳۰۰۰۰۰",
            Email: "tabriz@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "استقرار", "پشتیبانی" },
            IsActive: true),
        new AgencyViewModel(
            City: "اهواز",
            Name: "نمایندگی اهواز",
            Manager: "مهندس عباسی",
            Phone: "۰۶۱-۳۳۳۰۰۰۰۰",
            Email: "ahvaz@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "پشتیبانی" },
            IsActive: true),
    };

    /// <summary>خواندنِ JSON؛ دادهٔ خراب یا غایب نباید صفحهٔ عمومی را بشکند.</summary>
    public static IReadOnlyList<AgencyViewModel> Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Defaults();

        try
        {
            return Normalize(JsonSerializer.Deserialize<List<AgencyInput>>(json, JsonOptions));
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return Defaults();
        }
    }

    public static string Write(IReadOnlyList<AgencyViewModel> agencies)
        => JsonSerializer.Serialize(agencies, JsonOptions);

    /// <summary>
    /// برشِ طول، حذفِ ردیف‌هایِ کاملاً خالی، یکدست‌سازیِ خدمات و محدودکردنِ تعداد.
    /// هم اعتبارسنجیِ دادهٔ ورودی است و هم تضمین می‌کند JSONِ ذخیره‌شده شکلِ
    /// قابلِ اتکا دارد.
    /// </summary>
    public static IReadOnlyList<AgencyViewModel> Normalize(IEnumerable<AgencyInput>? input)
    {
        if (input is null) return Array.Empty<AgencyViewModel>();

        return input
            .Where(x => x is not null)
            .Select(x => new AgencyViewModel(
                Text(x.City, 120),
                Text(x.Name, 200),
                Text(x.Manager, 160),
                Text(x.Phone, 64),
                Text(x.Email, 256),
                Text(x.Address, 500),
                Services(x.Services),
                x.IsActive))
            .Where(x => !string.IsNullOrWhiteSpace(x.City)
                     || !string.IsNullOrWhiteSpace(x.Name)
                     || !string.IsNullOrWhiteSpace(x.Manager)
                     || !string.IsNullOrWhiteSpace(x.Phone)
                     || !string.IsNullOrWhiteSpace(x.Email)
                     || !string.IsNullOrWhiteSpace(x.Address)
                     || x.Services.Count > 0)
            .Take(MaxAgencies)
            .ToList();
    }

    private static IReadOnlyList<string> Services(IEnumerable<string>? services)
        => (services ?? Enumerable.Empty<string>())
            .Where(x => x is not null)
            .Select(x => Text(x, 60))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxServicesPerAgency)
            .ToList();

    private static string Text(string? value, int maxLength)
    {
        var text = (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        return text.Length <= maxLength ? text : text[..maxLength];
    }
}
