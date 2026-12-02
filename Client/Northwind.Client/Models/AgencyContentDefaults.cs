using Northwind.Client.Contracts;

namespace Northwind.Client.Models;

/// <summary>
/// فهرستِ پیش‌فرضِ نمایندگی‌ها در سمتِ کلاینت.
///
/// سرور هم همین فهرست را برایِ رکوردهایِ قدیمی برمی‌گرداند؛ این نسخه فقط
/// سپرِ اطمینان است تا اگر API در دسترس نبود یا پاسخِ قدیمی آمد، صفحه سفید
/// نشود. به‌محضِ ذخیره در «تنظیماتِ سایت»، مقدارِ سرور جایِ آن را می‌گیرد.
/// </summary>
public static class AgencyContentDefaults
{
    public const int MaxAgencies = 50;
    public const int MaxServicesPerAgency = 8;

    public static IReadOnlyList<AgencyDto> Create() => new[]
    {
        new AgencyDto(
            City: "تهران",
            Name: "فروغ آریا پارسیان — دفترِ مرکزی",
            Manager: "مهندس احمدی",
            Phone: "۰۲۱-۹۱۰۰۰۰۰۰",
            Email: "tehran@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "استقرار", "آموزش" },
            IsActive: true),
        new AgencyDto(
            City: "اصفهان",
            Name: "نمایندگی اصفهان",
            Manager: "مهندس کریمی",
            Phone: "۰۳۱-۳۶۲۰۰۰۰۰",
            Email: "isfahan@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "استقرار" },
            IsActive: true),
        new AgencyDto(
            City: "مشهد",
            Name: "نمایندگی مشهد",
            Manager: "مهندس رضوی",
            Phone: "۰۵۱-۳۸۴۰۰۰۰۰",
            Email: "mashhad@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "پشتیبانی" },
            IsActive: true),
        new AgencyDto(
            City: "شیراز",
            Name: "نمایندگی شیراز",
            Manager: "مهندس زارع",
            Phone: "۰۷۱-۳۲۳۰۰۰۰۰",
            Email: "shiraz@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "آموزش" },
            IsActive: true),
        new AgencyDto(
            City: "تبریز",
            Name: "نمایندگی تبریز",
            Manager: "مهندس صادقی",
            Phone: "۰۴۱-۳۳۳۰۰۰۰۰",
            Email: "tabriz@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "استقرار", "پشتیبانی" },
            IsActive: true),
        new AgencyDto(
            City: "اهواز",
            Name: "نمایندگی اهواز",
            Manager: "مهندس عباسی",
            Phone: "۰۶۱-۳۳۳۰۰۰۰۰",
            Email: "ahvaz@forougharia.example",
            Address: "",
            Services: new[] { "فروش", "پشتیبانی" },
            IsActive: true),
    };
}
