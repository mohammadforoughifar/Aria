namespace Northwind.Data.Persistence;

/// <summary>
/// تنظیماتِ پایگاه‌داده که از <c>appsettings</c> خوانده می‌شود.
///
/// <para>
/// قاعدهٔ پروژه: پایگاه‌دادهٔ اصلی <b>SQL Server</b> است. اما اگر کسی سورس را رویِ
/// ماشینی اجرا کند که SQL Server ندارد (یا سرور خاموش است)، برنامه نباید با
/// «بالا نیامدن» جریمه شود؛ در آن حالت رویِ پایگاه‌دادهٔ <b>درون‌حافظه</b> بالا
/// می‌آید و صریح در لاگ می‌گوید که داده‌ها نمایشی و موقتی‌اند.
/// </para>
/// </summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>نامِ پیش‌فرضِ پایگاه‌داده، وقتی رشتهٔ اتصال نامی ندهد.</summary>
    public const string DefaultDatabaseName = "NorthwindStorefront";

    /// <summary>
    /// <c>auto</c> (پیش‌فرض): اگر SQL Server در دسترس باشد همان، وگرنه درون‌حافظه.
    /// <c>sqlserver</c>: فقط SQL Server — اگر نباشد برنامه بالا نمی‌آید (حالتِ تولید).
    /// <c>memory</c>: همیشه درون‌حافظه (برایِ دمو و آموزش، بدونِ هیچ سروری).
    /// </summary>
    public string Provider { get; set; } = "auto";

    /// <summary>
    /// اجازهٔ افتادن رویِ پایگاه‌دادهٔ درون‌حافظه وقتی SQL Server در دسترس نیست.
    /// خالی (پیش‌فرض) یعنی «در محیطِ Development بله، در بقیه خیر».
    /// </summary>
    public bool? AllowMemoryFallback { get; set; }

    /// <summary>
    /// رشتهٔ اتصالِ SQL Server. با <see cref="Provider"/> = auto می‌تواند خالی هم باشد.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>اعمالِ مهاجرت‌ها هنگامِ شروع.</summary>
    public bool ApplyMigrationsOnStartup { get; set; } = true;

    /// <summary>پرکردنِ دادهٔ نمایشی در شروع (اگر پایگاه‌داده خالی باشد). پیش‌فرض خاموش است؛ فقط محیطِ توسعه صریحاً روشنش می‌کند و در تولید هرگز اجرا نمی‌شود.</summary>
    public bool SeedDemoData { get; set; } = false;

    /// <summary>آستانهٔ تلاشِ دوباره هنگامِ اتصال به SQL Server.</summary>
    public int ConnectRetrySeconds { get; set; } = 3;

    /// <summary>کلیدِ تنظیماتی که رشتهٔ اتصال از آن خوانده شد (برایِ عیب‌یابی).</summary>
    public string? ConnectionSource { get; set; }

    public bool HasSqlServer => !string.IsNullOrWhiteSpace(ConnectionString);

    /// <summary>
    /// انتخابِ نهاییِ موتور — پس از <c>ResolveProviderAsync</c> پر می‌شود.
    /// </summary>
    public bool UseSqlServer { get; set; }

    /// <summary>دلیلِ انتخاب، برایِ لاگ و برایِ نشان دادن در رابط.</summary>
    public string? Reason { get; set; }

    /// <summary>آیا در حالِ اجرا رویِ پایگاه‌دادهٔ نمایشیِ درون‌حافظه هستیم؟</summary>
    public bool IsDemoStore => !UseSqlServer;

    /// <summary>نتیجهٔ کاوشِ SQL Server (برایِ پیامِ عیب‌یابی؛ می‌تواند تهی باشد).</summary>
    public SqlServerProbeResult? Probe { get; set; }
}
