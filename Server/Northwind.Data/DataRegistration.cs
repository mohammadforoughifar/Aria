using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Northwind.Data.Persistence;

namespace Northwind.Data;

public static class DataRegistration
{
    /// <summary>
    /// تنظیماتِ اتصال را از <c>Database:ConnectionString</c> یا از بخشِ متعارفِ
    /// <c>ConnectionStrings</c> می‌خواند.
    ///
    /// چرا چند کلید؟ چون همه یک نامِ ثابت نمی‌گذارند: کافی بود کلید <c>Default</c>
    /// باشد تا رشتهٔ اتصال دیده نشود و کاربر بپرسد «چرا چیزی در SQL Server نیست؟».
    /// </summary>
    public static DatabaseOptions ReadDatabaseOptions(this IConfiguration configuration)
    {
        var options = configuration
            .GetSection(DatabaseOptions.SectionName)
            .Get<DatabaseOptions>() ?? new DatabaseOptions();

        if (options.HasSqlServer)
        {
            options.ConnectionSource = $"{DatabaseOptions.SectionName}:ConnectionString";
            return options;
        }

        // نام‌هایِ رایج، به‌ترتیبِ اولویت.
        foreach (var key in new[] { "Northwind", "Default", "SqlServer", "NorthwindStorefront", "Main" })
        {
            var value = configuration.GetConnectionString(key);
            if (LooksLikeSqlServer(value))
            {
                options.ConnectionString = value;
                options.ConnectionSource = $"ConnectionStrings:{key}";
                return options;
            }
        }

        // هر کلیدِ دیگری که واقعاً رشتهٔ اتصالِ SQL Server باشد هم پذیرفته می‌شود
        // (مثلاً ConnectionStrings:MyDb).
        foreach (var entry in configuration.GetSection("ConnectionStrings").GetChildren())
        {
            if (LooksLikeSqlServer(entry.Value))
            {
                options.ConnectionString = entry.Value!.Trim();
                options.ConnectionSource = $"ConnectionStrings:{entry.Key}";
                return options;
            }
        }

        return options;
    }

    /// <summary>
    /// آیا این رشته، اتصالِ SQL Server است؟ متنِ خالی یا رشته‌ای که به فایلِ
    /// <c>*.db</c> اشاره کند، «نه» است تا اشتباهی به SqlClient داده نشود.
    /// </summary>
    public static bool LooksLikeSqlServer(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return false;

        var cs = connectionString.Trim();
        if (cs.EndsWith(".db", StringComparison.OrdinalIgnoreCase)) return false;
        if (cs.Contains("Filename=", StringComparison.OrdinalIgnoreCase) &&
            !cs.Contains("Server=", StringComparison.OrdinalIgnoreCase) &&
            !cs.Contains("Data Source=tcp", StringComparison.OrdinalIgnoreCase))
            return false;

        return cs.Contains("Server=", StringComparison.OrdinalIgnoreCase)
            || cs.Contains("Data Source=", StringComparison.OrdinalIgnoreCase)
            || cs.Contains("Initial Catalog=", StringComparison.OrdinalIgnoreCase)
            || cs.Contains("Database=", StringComparison.OrdinalIgnoreCase)
            || cs.Contains("tcp:", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// یک اتصالِ کوتاه به SQL Server پیش از بالا آمدنِ برنامه: سرور و ورودِ کاربر
    /// آزموده می‌شود و اگر پایگاه‌دادهٔ مقصد نبود، همین‌جا ساخته می‌شود (وگرنه
    /// SqlClient پیش از رسیدن به مهاجرت‌ها با «Cannot open database… login failed»
    /// برمی‌گردد).
    /// </summary>
    public static async Task<SqlServerProbeResult> ProbeSqlServerAsync(
        string connectionString, TimeSpan timeout)
        => await SqlServerProbe.TryConnectAsync(connectionString, timeout);

    /// <summary>
    /// ثبتِ زمینهٔ داده — **فقط SQL Server**.
    ///
    /// این پروژه عمداً هیچ پایگاه‌دادهٔ دیگری به‌عنوانِ جانشین ندارد: دادهٔ فروشگاه باید یک‌جا و در SQL Server باشد. اگر رشتهٔ
    /// اتصال تنظیم نشده باشد، برنامه با پیامِ روشن بالا نمی‌آید تا کسی فکر
    /// نکند «ثبت شد» ولی در واقع جایی دیگر ذخیره شده است.
    /// </summary>
    public static IServiceCollection AddNorthwindData(
        this IServiceCollection services,
        IConfiguration configuration,
        DatabaseOptions? options = null,
        Action<DatabaseOptions>? configure = null)
    {
        options ??= configuration.ReadDatabaseOptions();
        configure?.Invoke(options);

        if (!options.HasSqlServer)
            throw new InvalidOperationException(
                "رشتهٔ اتصالِ SQL Server تنظیم نشده است. بخشِ «Database:ConnectionString» را در " +
                "Server/Northwind.Api/appsettings.json (یا appsettings.Development.json) بگذارید.");

        services.AddSingleton(options);

        services.AddDbContext<NorthwindDbContext>(db =>
            db.UseSqlServer(options.ConnectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(NorthwindDbContext).Assembly.FullName);
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "dbo");
                sql.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(options.ConnectRetrySeconds),
                    errorNumbersToAdd: null);
                sql.CommandTimeout(30);
            }));

        return services;
    }

    /// <summary>
    /// آماده‌سازیِ پایگاه‌داده هنگامِ شروع:
    /// رویِ SQL Server مهاجرت‌ها اعمال می‌شوند (طرح از رویِ مدل ساخته نمی‌شود).
    /// </summary>
    public static async Task<bool> InitializeNorthwindDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Northwind.Database");
        var options = scope.ServiceProvider.GetRequiredService<DatabaseOptions>();
        var db = scope.ServiceProvider.GetRequiredService<NorthwindDbContext>();

        try
        {
            if (options.ApplyMigrationsOnStartup)
            {
                logger.LogInformation("اعمالِ مهاجرت‌هایِ SQL Server…");
                await db.Database.MigrateAsync(cancellationToken);
            }

            // شمارشِ رکوردها بهترین نشانه است که داده‌ها از همان پایگاه‌داده
            // خوانده می‌شوند و اتصال واقعاً کار می‌کند.
            var products = await db.Products.CountAsync(cancellationToken);
            logger.LogInformation("پایگاه‌داده آماده است — {Count} محصول از SQL Server خوانده شد.", products);

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "آماده‌سازیِ پایگاه‌داده شکست خورد");
            return false;
        }
    }
}
