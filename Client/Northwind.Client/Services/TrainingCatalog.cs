using Northwind.Client.Contracts;

namespace Northwind.Client.Services;

/// <summary>
/// سرفصل‌هایِ ثابتِ آکادمی — یک منبع برایِ صفحهٔ «آموزش»، فرمِ «درخواست» و
/// پنلِ مشتری. هر جا عنوانِ دوره لازم شود از همین‌جا خوانده می‌شود تا با
/// تغییرِ یک سطر، همه‌جا هم‌زمان عوض شود.
/// </summary>
public static class TrainingCatalog
{
    /// <summary>یک سرفصلِ دوره؛ <see cref="Key"/> در نشانیِ فرمِ درخواست می‌آید.</summary>
    public sealed record Course(
        string Key, string Title, TrainingLevel Level, string Icon, string Desc,
        string[] Topics, int Hours, string Mode, string Audience);

    public static readonly IReadOnlyList<Course> All = new[]
    {
        new Course("basics", "آموزشِ مقدماتیِ کاربران", TrainingLevel.Beginner, "calculator",
            "ورودِ اطلاعاتِ پایه، صدورِ فاکتور و کار با کارتابلِ روزانه.",
            new[] { "آشنایی با محیط", "تعریفِ اشخاص و کالا", "صدورِ فاکتور", "گزارش‌های روزانه" },
            8, "حضوری / آنلاین", "کاربرانِ روزمره"),

        new Course("accounting", "آموزشِ حسابداری و مالی", TrainingLevel.Intermediate, "receipt",
            "ثبتِ اسناد، سرفصل‌ها و تهیهٔ گزارش‌های مالی و مالیاتی.",
            new[] { "کدینگ و سرفصل‌ها", "اسنادِ حسابداری", "گزارشِ سود و زیان", "اعلامیه‌های مالیاتی" },
            16, "حضوری / آنلاین", "واحدِ مالی"),

        new Course("inventory", "مدیریتِ انبار و بازرگانی", TrainingLevel.Intermediate, "boxes",
            "کنترلِ موجودی، رسید و حواله و گردشِ کالا در چند انبار.",
            new[] { "تعریفِ انبار", "رسید و حواله", "انبارگردانی", "گزارشِ گردشِ کالا" },
            12, "حضوری / آنلاین", "انباردار و بازرگانی"),

        new Course("reports", "گزارش‌سازی و تحلیل", TrainingLevel.Advanced, "chart",
            "ساختِ گزارش‌های مدیریتی و داشبورد برای تصمیم‌گیری.",
            new[] { "گزارش‌ساز", "داشبوردِ مدیریتی", "خروجیِ اکسل", "اتصال به هوشِ تجاری" },
            10, "آنلاین", "مدیرانِ میانی و کارشناسانِ تحلیل"),

        new Course("production", "مدیریتِ تولید", TrainingLevel.Advanced, "server",
            "فرمولِ تولید، برنامه‌ریزی و محاسبهٔ بهای تمام‌شده.",
            new[] { "BOM و فرمول", "برنامه‌ریزیِ تولید", "بهای تمام‌شده", "کنترلِ ضایعات" },
            14, "حضوری / آنلاین", "واحدِ تولید"),

        new Course("managers", "آموزشِ مدیران", TrainingLevel.Manager, "award",
            "آنچه یک مدیر باید از سیستم بخواهد: شاخص‌ها و کنترل‌ها.",
            new[] { "شاخص‌های کلیدی", "کنترل‌های داخلی", "تفکیکِ وظایف", "خلاصهٔ مدیریتی" },
            6, "آنلاین", "مدیران و تصمیم‌گیران"),
    };

    public static Course? Find(string? key) =>
        string.IsNullOrWhiteSpace(key)
            ? null
            : All.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>عنوانِ فارسیِ شیوهٔ برگزاری — هم‌خوان با متنِ سرور.</summary>
    public static string ModeText(TrainingMode mode) => mode switch
    {
        TrainingMode.Online => "آنلاینِ زنده",
        TrainingMode.InPerson => "حضوری در محل",
        TrainingMode.Recorded => "ویدیویِ ضبط‌شده",
        _ => "دوره"
    };

    public static string LevelText(TrainingLevel level) => level switch
    {
        TrainingLevel.Beginner => "مبتدی",
        TrainingLevel.Intermediate => "متوسط",
        TrainingLevel.Advanced => "پیشرفته",
        TrainingLevel.Manager => "مدیریتی",
        _ => "عمومی"
    };

    public static string SlotText(TrainingTimeSlot slot) => slot switch
    {
        TrainingTimeSlot.Morning => "صبح (۹ تا ۱۲)",
        TrainingTimeSlot.Afternoon => "بعدازظهر (۱۳ تا ۱۶)",
        TrainingTimeSlot.Evening => "عصر (۱۷ تا ۲۰)",
        _ => "هر ساعت"
    };
}
