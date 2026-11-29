namespace Northwind.Data.Persistence;

/// <summary>تنظیماتِ اتصال به SQL Server که از <c>appsettings</c> خوانده می‌شود.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>نامِ پیش‌فرضِ پایگاه‌داده، وقتی رشتهٔ اتصال نامی ندهد.</summary>
    public const string DefaultDatabaseName = "NorthwindStorefront";

    /// <summary>
    /// رشتهٔ اتصالِ SQL Server. خالی گذاشتنش مجاز نیست: برنامه به‌جایِ
    /// افتادن رویِ پایگاه‌دادهٔ دیگری، با پیامِ روشن بالا نمی‌آید.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>اعمالِ مهاجرت‌ها هنگامِ شروع.</summary>
    public bool ApplyMigrationsOnStartup { get; set; } = true;

    /// <summary>پرکردنِ دادهٔ نمایشی در شروع (اگر پایگاه‌داده خالی باشد).</summary>
    public bool SeedDemoData { get; set; } = true;

    /// <summary>آستانهٔ تلاشِ دوباره هنگامِ اتصال به SQL Server.</summary>
    public int ConnectRetrySeconds { get; set; } = 3;

    /// <summary>کلیدِ تنظیماتی که رشتهٔ اتصال از آن خوانده شد (برایِ عیب‌یابی).</summary>
    public string? ConnectionSource { get; set; }

    public bool HasSqlServer => !string.IsNullOrWhiteSpace(ConnectionString);
}
