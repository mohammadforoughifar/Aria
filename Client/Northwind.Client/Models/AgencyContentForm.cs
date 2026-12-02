using Northwind.Client.Contracts;

namespace Northwind.Client.Models;

/// <summary>
/// شکلِ قابلِ ویرایشِ یک نمایندگی (دورِ ۶۷). پیش‌تر کلاسِ خصوصیِ صفحهٔ تنظیمات
/// بود؛ حالا که «نمایندگی‌ها» صفحهٔ خودش را دارد، مدل هم بیرون آمد.
/// خدمات به‌صورتِ متنِ جدا با کاما نگه داشته می‌شود و هنگامِ ذخیره به فهرست
/// تبدیل می‌شود.
/// </summary>
public sealed class AgencyForm
{
    public string City { get; set; } = "";
    public string Name { get; set; } = "";
    public string Manager { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string ServicesText { get; set; } = "";
    public bool IsActive { get; set; } = true;

    public AgencyForm() { }

    public AgencyForm(AgencyDto source)
    {
        City = source.City;
        Name = source.Name;
        Manager = source.Manager;
        Phone = source.Phone;
        Email = source.Email;
        Address = source.Address;
        ServicesText = string.Join("، ", source.Services ?? Array.Empty<string>());
        IsActive = source.IsActive;
    }

    public AgencyDto ToDto() => new(
        City.Trim(), Name.Trim(), Manager.Trim(), Phone.Trim(), Email.Trim(),
        Address.Trim(), ParseServices(ServicesText), IsActive);

    private static IReadOnlyList<string> ParseServices(string? text)
        => (text ?? "")
            .Split(new[] { ',', '،', ';', '؛', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(AgencyContentDefaults.MaxServicesPerAgency)
            .ToList();
}
