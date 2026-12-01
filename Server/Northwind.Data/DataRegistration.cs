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
    /// انتخابِ موتورِ داده پیش از ساختِ برنامه.
    ///
    /// <list type="bullet">
    ///   <item><c>Database:Provider = memory</c> → همیشه درون‌حافظه.</item>
    ///   <item><c>Database:Provider = sqlserver</c> → فقط SQL Server؛ اگر در دسترس
    ///         نباشد <paramref name="failure"/> پر می‌شود و برنامه بالا نمی‌آید
    ///         (رفتارِ خواسته‌شده برایِ تولید).</item>
    ///   <item><c>auto</c> (پیش‌فرض) → اگر SQL Server جواب داد همان، وگرنه
    ///         درون‌حافظه — تا سورس رویِ هر ماشینی، حتی بدونِ SQL Server، اجرا شود.</item>
    /// </list>
    /// </summary>
    public static async Task<string?> ResolveProviderAsync(
        DatabaseOptions options, bool isDevelopment, CancellationToken ct = default)
    {
        var provider = (options.Provider ?? "auto").Trim().ToLowerInvariant();
        var allowMemory = options.AllowMemoryFallback ?? isDevelopment;

        if (provider == "memory")
        {
            options.UseSqlServer = false;
            options.Reason = "درخواستِ صریحِ Database:Provider=memory";
            return null;
        }

        if (!options.HasSqlServer)
        {
            if (provider == "sqlserver")
                return """
                    ✖ رشتهٔ اتصالِ SQL Server تنظیم نشده است و Database:Provider = sqlserver است.
                      بخشِ «Database:ConnectionString» را در Server/Northwind.Api/appsettings.json بگذارید
                      (نمونه در appsettings.SqlServer.Example.json) یا Provider را به auto بگذارید.
                    """;

            if (!allowMemory)
                return """
                    ✖ رشتهٔ اتصالِ SQL Server تنظیم نشده است.
                      بخشِ «Database:ConnectionString» را در Server/Northwind.Api/appsettings.json بگذارید
                      (نمونه در appsettings.SqlServer.Example.json)،
                      یا برایِ اجرایِ نمایشی Database:Provider را روی memory بگذارید.
                    """;

            options.UseSqlServer = false;
            options.Reason = "رشتهٔ اتصالِ SQL Server تنظیم نشده است";
            return null;
        }

        var probe = await ProbeSqlServerAsync(options.ConnectionString!, TimeSpan.FromSeconds(4));

        if (probe.Ok)
        {
            options.UseSqlServer = true;
            options.Reason = $"{probe.Server}/{probe.Database} (از {options.ConnectionSource})";
            options.Probe = probe;
            return null;
        }

        if (provider == "sqlserver" || !allowMemory)
        {
            return $"""
                ✖ اتصال به SQL Server برقرار نشد — برنامه بدونِ پایگاه‌داده بالا نمی‌آید.
                  هدف: {probe.Server}/{probe.Database}
                  مبدأ تنظیم: {options.ConnectionSource}
                  دلیل: {probe.Message}
                  راه‌حل: {probe.Hint}
                """;
        }

        options.UseSqlServer = false;
        options.Reason = $"SQL Server در دسترس نبود ({probe.Message})";
        options.Probe = probe;
        return null;
    }

    /// <summary>
    /// ثبتِ زمینهٔ داده. موتور بر پایهٔ <see cref="DatabaseOptions.UseSqlServer"/> انتخاب
    /// می‌شود که پیش‌تر با <see cref="ResolveProviderAsync"/> تعیین شده است.
    /// </summary>
    public static IServiceCollection AddNorthwindData(
        this IServiceCollection services,
        IConfiguration configuration,
        DatabaseOptions? options = null,
        Action<DatabaseOptions>? configure = null)
    {
        options ??= configuration.ReadDatabaseOptions();
        configure?.Invoke(options);

        if (options.UseSqlServer && !options.HasSqlServer)
            throw new InvalidOperationException(
                "رشتهٔ اتصالِ SQL Server تنظیم نشده است. بخشِ «Database:ConnectionString» را در " +
                "Server/Northwind.Api/appsettings.json (یا appsettings.Development.json) بگذارید.");

        services.AddSingleton(options);

        if (options.UseSqlServer)
        {
            services.AddDbContext<NorthwindDbContext>(db =>
                db.UseSqlServer(options.ConnectionString!, sql =>
                {
                    sql.MigrationsAssembly(typeof(NorthwindDbContext).Assembly.FullName);
                    sql.MigrationsHistoryTable("__EFMigrationsHistory", "dbo");
                    sql.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(options.ConnectRetrySeconds),
                        errorNumbersToAdd: null);
                    sql.CommandTimeout(30);
                }));
        }
        else
        {
            /* پایگاه‌دادهٔ نمایشیِ درون‌حافظه: هیچ فایلی، هیچ سروری. با هر بار اجرا
               از نو ساخته و با دادهٔ نمایشی پر می‌شود. تراکنش پشتیبانی نمی‌شود،
               پس هشدارِ مربوطه خاموش می‌شود تا مسیرِ سفارش هم کار کند. */
            services.AddDbContext<NorthwindDbContext>(db =>
                db.UseInMemoryDatabase("northwind-demo")
                  .ConfigureWarnings(w => w.Ignore(
                      Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
        }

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
            if (!options.UseSqlServer)
            {
                await db.Database.EnsureCreatedAsync(cancellationToken);
                logger.LogInformation(
                    "پایگاه‌دادهٔ نمایشیِ درون‌حافظه آماده است — داده‌ها با بستنِ برنامه پاک می‌شوند " +
                    "(دلیل: {Reason}).", options.Reason ?? "بدونِ SQL Server");

                return true;
            }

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
