using Microsoft.Data.SqlClient;

namespace Northwind.Data;

/// <summary>
/// آزمونِ کوتاهِ دسترسی به SQL Server پیش از بالا آمدنِ برنامه.
///
/// چرا لازم است؟ پیش‌تر اگر رشتهٔ اتصال تنظیم شده بود ولی سرور خاموش/دور بود،
/// برنامه با خطایِ مبهم بالا می‌آمد. حالا همان اول معلوم می‌شود و دلیلش
/// («سرور در دسترس نیست») هم در لاگ و هم در پنلِ مدیریت دیده می‌شود.
/// </summary>
public static class SqlServerProbe
{
    public static async Task<(bool Ok, string? Message)> TryConnectAsync(string connectionString, TimeSpan timeout)
    {
        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString)
            {
                ConnectTimeout = Math.Max(2, (int)timeout.TotalSeconds)
            };

            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync();
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }
}
