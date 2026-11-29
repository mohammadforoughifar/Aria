using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Northwind.Data.Persistence;

namespace Northwind.Api.Controllers;

/* ========================= وضعیتِ پایگاه‌داده =========================
   پرسشِ همیشگیِ مدیر: «محصولی که ساختم کجاست؟» این نقطهٔ پایانی می‌گوید
   برنامه به کدام SQL Server و کدام پایگاه‌داده وصل است، اتصال برقرار است یا نه
   و همین حالا چند رکورد در آن هست. هیچ پایگاه‌دادهٔ جانشینی وجود ندارد.     */

[ApiController]
[Route("api/v1/admin/system")]
[Tags("مدیریت")]
[Authorize(Roles = "Admin")]
public sealed class SystemController : ControllerBase
{
    private readonly NorthwindDbContext _db;
    private readonly DatabaseOptions _options;

    public SystemController(NorthwindDbContext db, DatabaseOptions options)
    {
        _db = db;
        _options = options;
    }

    /// <summary>موتورِ پایگاه‌داده، نشانیِ سرور/پایگاه‌داده و شمارِ رکوردهایِ اصلی.</summary>
    [HttpGet("database")]
    public async Task<object> Database(CancellationToken ct)
    {
        var (server, database) = DescribeTarget(_options.ConnectionString);
        var reachable = await _db.Database.CanConnectAsync(ct);

        long sizeBytes = 0;
        if (reachable)
        {
            try
            {
                // حجمِ واقعیِ فایل‌هایِ پایگاه‌داده رویِ سرور (اگر دسترسی داشته باشیم).
                var connection = _db.Database.GetDbConnection();
                if (connection.State != System.Data.ConnectionState.Open)
                    await connection.OpenAsync(ct);

                await using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    SELECT SUM(CAST(size AS bigint)) * 8 * 1024
                    FROM sys.database_files
                    """;
                var result = await cmd.ExecuteScalarAsync(ct);
                if (result is not null && result != DBNull.Value) sizeBytes = Convert.ToInt64(result);
            }
            catch
            {
                // شمارشِ حجم اختیاری است؛ نبودش نباید کارت را خراب کند.
            }
        }

        return new
        {
            provider = "SQL Server",
            server,
            database,
            location = $"{server}/{database}",
            sizeBytes,
            reachable,
            connectionSource = _options.ConnectionSource,
            counts = reachable
                ? new
                {
                    products = await _db.Products.CountAsync(ct),
                    categories = await _db.Categories.CountAsync(ct),
                    users = await _db.Users.CountAsync(ct),
                    orders = await _db.Orders.CountAsync(ct),
                    licenses = await _db.Licenses.CountAsync(ct),
                    articles = await _db.Articles.CountAsync(ct),
                }
                : null,
        };
    }

    /// <summary>«Server/Database» بدونِ رمز.</summary>
    private static (string Server, string Database) DescribeTarget(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return ("—", "—");

        try
        {
            var b = new SqlConnectionStringBuilder(connectionString);
            return (b.DataSource, string.IsNullOrWhiteSpace(b.InitialCatalog) ? "—" : b.InitialCatalog);
        }
        catch
        {
            return ("—", "—");
        }
    }
}
