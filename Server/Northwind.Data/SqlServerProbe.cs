using Microsoft.Data.SqlClient;
using Northwind.Data.Persistence;

namespace Northwind.Data;

/// <summary>
/// نتیجهٔ آزمونِ اتصال به SQL Server.
/// </summary>
/// <param name="Ok">آیا اتصال (و در صورتِ نیاز، ساختِ پایگاه‌داده) موفق بود؟</param>
/// <param name="Message">پیامِ خامِ ران‌تایم برایِ گزارش در لاگ.</param>
/// <param name="Hint">راه‌حلِ فارسی و مشخص برایِ همین خطا.</param>
/// <param name="Server">نشانیِ سرور (بدونِ رمز).</param>
/// <param name="Database">نامِ پایگاه‌داده.</param>
/// <param name="DatabaseCreated">آیا پایگاه‌داده در همین اجرا ساخته شد؟</param>
public sealed record SqlServerProbeResult(
    bool Ok,
    string? Message,
    string? Hint,
    string Server,
    string Database,
    bool DatabaseCreated);

/// <summary>
/// آزمونِ کوتاهِ دسترسی به SQL Server پیش از بالا آمدنِ برنامه — و ساختِ
/// پایگاه‌داده اگر هنوز نباشد.
///
/// <para>
/// چرا پیش از بالا آمدن؟ پیش‌تر اگر رشتهٔ اتصال تنظیم شده بود ولی سرور خاموش/دور
/// بود، برنامه با خطایِ مبهم بالا می‌آمد. حالا همان اول معلوم می‌شود.
/// </para>
/// <para>
/// چرا با <c>master</c> شروع می‌کند؟ اگر رشتهٔ اتصال به پایگاه‌داده‌ای اشاره کند که
/// ساخته نشده، SqlClient پیش از هر کاری با خطایِ گمراه‌کنندهٔ
/// «Cannot open database … The login failed» برمی‌گردد — و برنامه هیچ‌وقت به
/// مرحلهٔ ساختنِ طرح نمی‌رسید. پس نخست به <c>master</c> وصل می‌شویم (که همیشه
/// هست)، وجودِ پایگاه‌داده را می‌پرسیم و در صورتِ نبودن می‌سازیمش؛ آن‌گاه خودِ
/// برنامه با رشتهٔ اتصالِ اصلی کار می‌کند و مهاجرت‌ها اعمال می‌شوند.
/// </para>
/// </summary>
public static class SqlServerProbe
{
    public static async Task<SqlServerProbeResult> TryConnectAsync(string connectionString, TimeSpan timeout)
    {
        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString)
            {
                ConnectTimeout = Math.Max(2, (int)timeout.TotalSeconds)
            };
        }
        catch (Exception ex)
        {
            return Fail(ex, "رشتهٔ اتصال خوانده نشد", "-", "-", 0, false);
        }

        var server = string.IsNullOrWhiteSpace(builder.DataSource) ? "-" : builder.DataSource;
        var database = string.IsNullOrWhiteSpace(builder.InitialCatalog)
            ? DatabaseOptions.DefaultDatabaseName
            : builder.InitialCatalog;

        // ---------- ۱. اتصال به master: سرور و ورودِ کاربر ----------
        var master = new SqlConnectionStringBuilder(builder.ConnectionString) { InitialCatalog = "master" };

        try
        {
            await using var masterConnection = new SqlConnection(master.ConnectionString);
            await masterConnection.OpenAsync();

            // ---------- ۲. آیا پایگاه‌داده هست؟ ----------
            var exists = false;
            await using (var check = masterConnection.CreateCommand())
            {
                check.CommandText = "SELECT COUNT(*) FROM sys.databases WHERE name = @name";
                check.Parameters.AddWithValue("@name", database);
                exists = Convert.ToInt32(await check.ExecuteScalarAsync()) > 0;
            }

            var created = false;
            if (!exists)
            {
                // ---------- ۳. ساختِ پایگاه‌داده ----------
                await using var create = masterConnection.CreateCommand();
                create.CommandText = $"CREATE DATABASE [{database.Replace("]", "]]")}]";
                create.CommandTimeout = Math.Max(30, (int)timeout.TotalSeconds);
                await create.ExecuteNonQueryAsync();
                created = true;
            }

            return new SqlServerProbeResult(true, null, null, server, database, created);
        }
        catch (Exception ex)
        {
            var number = (ex as SqlException)?.Number ?? 0;

            // خطاهایِ «شبکه» عددِ ثابتی ندارند (معمولاً ۰ با متنِ TCP Provider)؛
            // پس متن را هم می‌بینیم تا راه‌حلِ درست داده شود.
            var text = ex.ToString();
            if (number == 0)
            {
                if (text.Contains("network-related", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Could not open a connection", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("server was not found", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("No such host is known", StringComparison.OrdinalIgnoreCase))
                    number = 40;
                else if (text.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
                         text.Contains("timed out", StringComparison.OrdinalIgnoreCase))
                    number = 10060;
            }

            // اگر ساختِ پایگاه‌داده شکست خورد (اجازهٔ نداشتن)، پیامِ روشن بده.
            var hint = number switch
            {
                18456 => "ورود ناموفق: نامِ کاربر یا رمز اشتباه است، یا ورودِ SQL فعال نیست. " +
                         "در SSMS → راست‌کلیک رویِ سرور → Properties → Security حالتِ «SQL Server and Windows Authentication mode» را انتخاب کنید، " +
                         "سپس کاربرِ sa را فعال و سرویس را ری‌استارت کنید.",

                4060 => "کاربر به این پایگاه‌داده دسترسی ندارد یا پایگاه‌داده آفلاین است. " +
                        "اگر خودتان آن را Offline کرده‌اید آن را Online کنید، وگرنه کاربرِ رشتهٔ اتصال باید اجازهٔ اتصال داشته باشد.",

                229 or 262 => "کاربرِ رشتهٔ اتصال اجازهٔ ساختِ پایگاه‌داده ندارد. " +
                              "یک‌بار به‌صورتِ دستی در SSMS پایگاه‌داده را بسازید: " +
                              $"CREATE DATABASE [{database.Replace("]", "]]")}];",

                -2 or 53 or 40 or 10060 or 10061 => "سرور در دسترس نیست: سرویس خاموش است یا پورت/فایروال بسته است. " +
                        "سرویسِ SQL Server را روشن کنید و در SQL Server Configuration Manager → Protocols → TCP/IP را Enable و پورت را ست کنید.",

                233 => "اتصال بسته شد (معمولاً TLS/پروتکل). در SSMS ببینید سرور رمزنگاری را اجباری نکرده باشد؛ " +
                        "TrustServerCertificate=True در رشتهٔ اتصال هست، پس علت در سمتِ سرور است.",

                _ => "رشتهٔ اتصال یا دسترسیِ سرور را بررسی کنید."
            };

            return Fail(ex, hint, server, database, number, true);
        }
    }

    private static SqlServerProbeResult Fail(
        Exception ex, string hint, string server, string database, int number, bool reachable)
        => new(false,
               reachable ? $"{(number == 0 ? "" : $"({number}) ")}{ex.Message}" : ex.Message,
               hint,
               server,
               database,
               false);
}
