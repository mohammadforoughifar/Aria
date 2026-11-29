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
    /// چرا چند کلید؟ چون همه یک نامِ ثابت نمی‌گذارند و بی‌سروصدا رویِ SQLite
    /// می‌افتادیم: کافی بود کلید <c>Default</c> باشد تا رشتهٔ اتصال دیده نشود و
    /// کاربر بپرسد «چرا چیزی در SQL Server نیست؟».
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
    /// آیا این رشته، اتصالِ SQL Server است؟ رشتهٔ SQLite (<c>Data Source=*.db</c>)
    /// یا متنِ خالی، «نه» است تا اشتباهی به SqlClient داده نشود.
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
    /// یک اتصالِ کوتاه به SQL Server تا پیش از بالا آمدنِ برنامه بدانیم سرور
    /// در دسترس است یا نه. اگر نبود، به‌جایِ سکوت، «دلیلِ فالبک» ثبت می‌شود.
    /// </summary>
    public static async Task<(bool Ok, string? Message)> ProbeSqlServerAsync(
        string connectionString, TimeSpan timeout)
        => await SqlServerProbe.TryConnectAsync(connectionString, timeout);

    /// <summary>
    /// ثبتِ زمینهٔ داده.
    ///
    /// <para>
    /// اولویت با SQL Server است. اگر رشتهٔ اتصال تنظیم نشده باشد و
    /// <see cref="DatabaseOptions.UseSqliteFallback"/> روشن باشد، برنامه رویِ SQLite
    /// بالا می‌آید تا سایت بدونِ پایگاه‌داده هم قابلِ دیدن باشد.
    /// </para>
    /// </summary>
    public static IServiceCollection AddNorthwindData(
        this IServiceCollection services,
        IConfiguration configuration,
        DatabaseOptions? options = null,
        Action<DatabaseOptions>? configure = null)
    {
        options ??= configuration.ReadDatabaseOptions();
        configure?.Invoke(options);

        services.AddSingleton(options);

        services.AddDbContext<NorthwindDbContext>(db =>
        {
            if (options.Resolve() == DatabaseProvider.SqlServer)
            {
                db.UseSqlServer(options.ConnectionString, sql =>
                {
                    sql.MigrationsAssembly(typeof(NorthwindDbContext).Assembly.FullName);
                    sql.MigrationsHistoryTable("__EFMigrationsHistory", "dbo");
                    sql.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(options.ConnectRetrySeconds),
                        errorNumbersToAdd: null);
                    sql.CommandTimeout(30);
                });
            }
            else
            {
                db.UseSqlite($"Data Source={ResolveSqlitePath(options)}");
            }
        });

        return services;
    }

    /// <summary>
    /// آماده‌سازیِ پایگاه‌داده هنگامِ شروع:
    /// رویِ SQL Server مهاجرت‌ها اعمال می‌شوند، رویِ SQLite طرح از رویِ مدل ساخته می‌شود.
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
            if (db.Database.IsSqlServer())
            {
                if (options.ApplyMigrationsOnStartup)
                {
                    logger.LogInformation("اعمالِ مهاجرت‌هایِ SQL Server…");
                    await db.Database.MigrateAsync(cancellationToken);
                }
            }
            else
            {
                var path = ResolveSqlitePath(options);
                var existed = File.Exists(path);

                if (options.IsFallback)
                    logger.LogWarning(
                        "به‌ناچار رویِ SQLite: {Path} — دلیل: {Reason}", path, options.FallbackReason);
                else
                    logger.LogWarning(
                        "رشتهٔ اتصالِ SQL Server تنظیم نشده — حالتِ نمایشی رویِ SQLite: {Path}. " +
                        "برایِ SQL Server بخشِ «Database» را در appsettings.Development.json بگذارید.", path);
                logger.LogInformation(
                    "فایلِ پایگاه‌داده {State}؛ این همان فایلی است که بینِ اجراهایِ برنامه می‌مانَد.",
                    existed ? "از پیش موجود بود" : "نبود و همین حالا ساخته می‌شود");

                await db.Database.EnsureCreatedAsync(cancellationToken);

                // EnsureCreated فقط پایگاه‌دادهٔ تازه را می‌سازد؛ ستون‌هایی که در
                // نسخه‌هایِ بعدی اضافه شده‌اند باید رویِ فایلِ موجود هم بنشینند،
                // وگرنه خواندنِ همان جدول‌ها خطا می‌دهد.
                await PatchSqliteColumnsAsync(db, logger, cancellationToken);

                // شمارشِ رکوردها بهترین نشانه است که داده‌ها از همان فایل خوانده
                // می‌شوند؛ اگر پس از راه‌اندازی دوباره عددِ صفر دیدید، یعنی مسیرِ
                // فایل عوض شده است.
                var products = await db.Products.CountAsync(cancellationToken);
                logger.LogInformation("پایگاه‌داده آماده است — {Count} محصول از فایل خوانده شد.", products);
            }

            return true;
        }
        catch (Exception ex)
        {
            // پایگاه‌داده نباید سایت را از کار بیندازد؛ خطا ثبت و ادامه داده می‌شود.
            logger.LogError(ex, "آماده‌سازیِ پایگاه‌داده شکست خورد");
            return false;
        }
    }

    /* ------------------- ستون‌هایِ تازه رویِ فایلِ SQLite -------------------
       SQLite دستورِ «ALTER COLUMN» و مهاجرتِ خودکار ندارد و در این پروژه
       طرح با EnsureCreated ساخته می‌شود. هر بار که مدل ستونی تازه می‌گیرد،
       این فهرست هم به‌روز می‌شود تا پایگاه‌داده‌هایِ موجود بدونِ از دست دادنِ
       داده به‌روز شوند.                                                            */
    private static readonly (string Table, string Column, string Definition)[] SqliteColumnPatches =
    {
        // قیمت‌گذاریِ امکاناتِ جانبی رویِ دسته
        ("Categories", "PricePerUserToman", "REAL NOT NULL DEFAULT 0"),
        ("Categories", "PricePerExtraCompanyToman", "REAL NOT NULL DEFAULT 0"),
        ("Categories", "PriceAndroidToman", "REAL NOT NULL DEFAULT 0"),
        ("Categories", "PriceIosToman", "REAL NOT NULL DEFAULT 0"),
        ("Categories", "UsersIncluded", "INTEGER NOT NULL DEFAULT 1"),
        ("Categories", "CompaniesIncluded", "INTEGER NOT NULL DEFAULT 1"),
        ("Categories", "MaxUsers", "INTEGER NOT NULL DEFAULT 50"),
        ("Categories", "MaxExtraCompanies", "INTEGER NOT NULL DEFAULT 10"),
        ("Categories", "AllowMultiCompany", "INTEGER NOT NULL DEFAULT 1"),
        ("Categories", "AllowMobileAddons", "INTEGER NOT NULL DEFAULT 1"),

        // پیکربندیِ ماژول در سبد
        ("CartItems", "Users", "INTEGER NOT NULL DEFAULT 1"),
        ("CartItems", "ExtraCompanies", "INTEGER NOT NULL DEFAULT 0"),
        ("CartItems", "IncludeAndroid", "INTEGER NOT NULL DEFAULT 0"),
        ("CartItems", "IncludeIos", "INTEGER NOT NULL DEFAULT 0"),
        ("CartItems", "ConfiguredUnitPriceToman", "REAL NULL"),

        // پیکربندیِ خریداری‌شده در ردیفِ سفارش
        ("OrderItems", "Users", "INTEGER NOT NULL DEFAULT 1"),
        ("OrderItems", "ExtraCompanies", "INTEGER NOT NULL DEFAULT 0"),
        ("OrderItems", "IncludeAndroid", "INTEGER NOT NULL DEFAULT 0"),
        ("OrderItems", "IncludeIos", "INTEGER NOT NULL DEFAULT 0"),
    };

    private static async Task PatchSqliteColumnsAsync(
        NorthwindDbContext db, ILogger logger, CancellationToken ct)
    {
        foreach (var (table, column, definition) in SqliteColumnPatches)
        {
            try
            {
                if (await ColumnExistsAsync(db, table, column, ct)) continue;

                await db.Database.ExecuteSqlRawAsync(
                    $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition}", ct);

                logger.LogInformation("ستونِ تازه به پایگاه‌داده اضافه شد: {Table}.{Column}", table, column);
            }
            catch (Exception ex)
            {
                // نباید راه‌اندازی را بشکند؛ فقط ثبت می‌شود.
                logger.LogWarning(ex, "افزودنِ ستونِ {Table}.{Column} انجام نشد", table, column);
            }
        }
    }

    private static async Task<bool> ColumnExistsAsync(
        NorthwindDbContext db, string table, string column, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open) await connection.OpenAsync(ct);

        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info(\"{table}\")";

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
            {
                await reader.DisposeAsync();
                return true;
            }
        }

        return false;
    }

    public static string ResolveSqlitePath(DatabaseOptions options)
    {
        var path = options.SqlitePath;

        // مسیرِ نسبی هرگز نباید داخلِ پوشهٔ ساخت (bin/obj/publish) بیفتد؛ وگرنه
        // با Clean/Rebuild یا انتشارِ تازه، فایلِ پایگاه‌داده پاک می‌شود و همهٔ
        // دادهٔ کاربر ناپدید به نظر می‌رسد.
        if (!Path.IsPathRooted(path))
            path = Path.Combine(StableRoot(), path);

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        return path.Replace('\\', '/');
    }

    /// <summary>
    /// ریشه‌ای پایدار برایِ فایل‌هایِ داده: از مسیرِ اجرایِ فعلی به بالا می‌رود تا
    /// از پوشه‌هایِ ساخت (bin، obj، publish، Debug، Release، net9.0) بیرون بزند.
    /// </summary>
    public static string StableRoot()
    {
        var dir = FindStable(new DirectoryInfo(AppContext.BaseDirectory));
        return dir?.FullName ?? AppContext.BaseDirectory;
    }

    private static DirectoryInfo? FindStable(DirectoryInfo? dir)
    {
        while (dir is not null && IsBuildDirectory(dir.Name))
            dir = dir.Parent;

        return dir;
    }

    private static bool IsBuildDirectory(string name) =>
        name.Equals("bin", StringComparison.OrdinalIgnoreCase)
        || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
        || name.Equals("publish", StringComparison.OrdinalIgnoreCase)
        || name.Equals("debug", StringComparison.OrdinalIgnoreCase)
        || name.Equals("release", StringComparison.OrdinalIgnoreCase)
        || (name.StartsWith("net", StringComparison.OrdinalIgnoreCase)
            && name.Length > 3
            && char.IsDigit(name[3]));
}
