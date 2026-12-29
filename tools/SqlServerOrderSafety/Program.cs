// SQL Server integration test; never points EF at a supplied database name.
// A randomly named database is created on the specified non-production server and deleted afterwards.
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Commerce;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Messaging;
using Northwind.Core.Services.Realtime;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Entities.Identity;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

if (args.Length != 1 || args[0] != "--run-disposable")
{
    Console.Error.WriteLine("Not run. Supply --run-disposable and ARIA_SQL_TEST_CONNECTION for a dedicated NON-PRODUCTION SQL Server.");
    return 2;
}
var supplied = Environment.GetEnvironmentVariable("ARIA_SQL_TEST_CONNECTION");
if (string.IsNullOrWhiteSpace(supplied))
{
    Console.Error.WriteLine("Not run: ARIA_SQL_TEST_CONNECTION is not set. No database was accessed.");
    return 2;
}
SqlConnectionStringBuilder master;
try { master = new SqlConnectionStringBuilder(supplied) { InitialCatalog = "master", Pooling = false, ConnectTimeout = 10 }; }
catch (ArgumentException) { Console.Error.WriteLine("Invalid connection string; no database was accessed."); return 2; }
// Do not print connection strings or credentials, including on connection failures.
var name = "AriaSafetyTest_" + Guid.NewGuid().ToString("N");
var test = new SqlConnectionStringBuilder(master.ConnectionString) { InitialCatalog = name };
var made = false;
var keep = Environment.GetEnvironmentVariable("ARIA_SQL_KEEP_TEST_DB") == "1";

DbContextOptions<NorthwindDbContext> Options() => new DbContextOptionsBuilder<NorthwindDbContext>()
    .UseSqlServer(test.ConnectionString, sql => {
        sql.MigrationsHistoryTable("__EFMigrationsHistory", "dbo");
        sql.EnableRetryOnFailure(3, TimeSpan.FromSeconds(3), null);
        sql.CommandTimeout(30);
    }).Options;
static IConfiguration TestConfig() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:AllowDevelopmentMockCheckout"] = "true" }).Build();
OrderService Service(NorthwindDbContext db) => new(db, null!, new ModulePricingService(db),
    DispatchProxy.Create<INotifyService, NoopTaskProxy>(), DispatchProxy.Create<ISmsService, NoopTaskProxy>(),
    new CampaignPricingService(db), new TestDevelopmentEnvironment(), TestConfig());
static void Check(bool condition, string message) { if (!condition) throw new TestFailure(message); }

try
{
    await using (var connection = new SqlConnection(master.ConnectionString))
    {
        await connection.OpenAsync();
        Console.WriteLine("Connected to SQL Server; engine version " + connection.ServerVersion);
        Console.WriteLine("Attempting to create disposable database " + name);
        await using var create = connection.CreateCommand();
        create.CommandText = $"CREATE DATABASE [{name}]"; // generated ASCII prefix + GUID, not user input
        await create.ExecuteNonQueryAsync();
        made = true;
    }
    Console.WriteLine("Created disposable database " + name);

    var legacyUser = Guid.NewGuid();
    var legacyOrder = Guid.NewGuid();
    await using (var db = new NorthwindDbContext(Options()))
    {
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261222065705_CartPricingOrigin");
        // Legacy records are created before the new migrations; no historical capacity is invented.
        await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO [dbo].[Users]
            ([Id],[Email],[FullName],[PasswordHash],[Role],[AccountType],[Locked],[CreatedAt])
            VALUES ({legacyUser}, {'l' + "egacy@example.invalid"}, {'L' + "egacy"}, {'n' + "o-login"}, 1, 0, 0, SYSUTCDATETIME())");
        await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO [dbo].[Orders]
            ([Id],[OrderNumber],[UserId],[Status],[SubtotalToman],[DiscountToman],[TaxToman],[TotalToman],[Currency],[PlacedAt],[AccountType],[BillingEmail],[CreatedAt])
            VALUES ({legacyOrder}, {'L' + "EGACY-ORDER"}, {legacyUser}, 1, 123456, 0, 0, 123456, {'I' + "RT"}, SYSUTCDATETIME(), 0, {'l' + "egacy@example.invalid"}, SYSUTCDATETIME())");
        await migrator.MigrateAsync();
        var pending = await db.Database.GetPendingMigrationsAsync();
        Check(!pending.Any(), "Migrations remain pending");
        var legacy = await db.Orders.AsNoTracking().SingleAsync(x => x.Id == legacyOrder);
        Check(legacy.OrderNumber == "LEGACY-ORDER" && legacy.TotalToman == 123456m && legacy.Status == OrderStatus.Paid && legacy.RequestId is null,
            "Legacy order changed during migration");
        Check(!await db.CategoryCapacities.AnyAsync(x => x.UserId == legacyUser), "Migration invented legacy capacity");
        Console.WriteLine("PASS migrations: upgraded a pre-feature schema; legacy order preserved");
    }

    var user = new User { FullName = "SQL test", Email = "sql-test@example.invalid", Phone = "09121234567", PasswordHash = "not-a-login" };
    var admin = new User { FullName = "SQL admin", Email = "sql-admin@example.invalid", PasswordHash = "not-a-login", Role = Role.Admin };
    var category = new Category { Name = "SQL category", Slug = "sql-test-category", UsersIncluded = 30, MaxUsers = 100, PricePerUserToman = 100000m };
    var first = new Product { Category = category, CategoryId = category.Id, Name = "SQL product A", Slug = "sql-test-a", BasePriceToman = 1000000m, IsActive = true, Platforms = PlatformKind.All };
    var second = new Product { Category = category, CategoryId = category.Id, Name = "SQL product B", Slug = "sql-test-b", BasePriceToman = 2000000m, IsActive = true, Platforms = PlatformKind.All };
    await using (var db = new NorthwindDbContext(Options()))
    {
        db.AddRange(user, admin, category, first, second);
        await db.SaveChangesAsync();
        var cart = new CartService(db, new ModulePricingService(db), new CampaignPricingService(db));
        await cart.AddAsync(new AddToCartInput { ProductId = first.Id, Users = 35 }, user.Id);
        var view = await cart.AddAsync(new AddToCartInput { ProductId = second.Id, Users = 35 }, user.Id);
        Check(view.SubtotalToman == 3500000m, "Grouped cart price is incorrect");
        var bad = new CheckoutInput { RequestId = Guid.NewGuid(), SessionKey = "sql-test-session", BillingName = "Test", BillingEmail = user.Email!, BillingMobile = user.Phone!, ExpectedTotalToman = view.TotalToman + 1 };
        try { await Service(db).CheckoutAsync(bad, user.Id); throw new TestFailure("Stale price was accepted"); }
        catch (BusinessRuleException ex) when (ex.Code == "cart_total_changed") { }
    }
    await using (var db = new NorthwindDbContext(Options()))
    {
        Check(await db.CartItems.CountAsync(x => x.UserId == user.Id) == 2, "Cart was modified by failed checkout");
        Check(!await db.Orders.AnyAsync(x => x.UserId == user.Id), "Failed checkout left an order");
        Check(!await db.CategoryCapacities.AnyAsync(x => x.UserId == user.Id), "Failed checkout changed capacity");
        Console.WriteLine("PASS rollback: stale checkout left no order or entitlement, and preserved the cart");
    }

    var requestId = Guid.NewGuid();
    var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var ready = new CountdownEvent(5);
    var tasks = Enumerable.Range(0, 5).Select(_ => Task.Run(async () => {
        await using var db = new NorthwindDbContext(Options());
        await db.Database.OpenConnectionAsync();
        ready.Signal();
        await gate.Task;
        return await Service(db).CheckoutAsync(new CheckoutInput { RequestId = requestId, SessionKey = "sql-test-session", BillingName = "Test", BillingEmail = user.Email!, BillingMobile = user.Phone!, ExpectedTotalToman = 3500000m }, user.Id);
    })).ToArray();
    if (!ready.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("Concurrent SQL connections could not be prepared");
    gate.SetResult();
    var results = await Task.WhenAll(tasks);
    Check(results.All(x => x.Order.Id == results[0].Order.Id), "Concurrent retries returned different orders");
    await using (var db = new NorthwindDbContext(Options()))
    {
        Check(await db.Orders.CountAsync(x => x.UserId == user.Id) == 1, "Concurrent retries created multiple orders");
        Check(await db.Payments.CountAsync(x => x.OrderId == results[0].Order.Id) == 1, "Incorrect payment count");
        Check(await db.Invoices.CountAsync(x => x.OrderId == results[0].Order.Id) == 1, "Incorrect invoice count");
        Check((await db.CategoryCapacities.SingleAsync(x => x.UserId == user.Id && x.CategoryId == category.Id)).Seats == 35, "Capacity not 35");
        Check(!await db.CartItems.AnyAsync(x => x.UserId == user.Id), "Cart not cleared");
        Console.WriteLine("PASS concurrency: five simultaneous retries produced one order, payment and invoice");
    }

    // Two independent client-generated keys competing for the very same cart must not
    // create two orders. A rejected loser is expected; a provider error is not success.
    var user2 = new User { FullName = "SQL race", Email = "sql-race@example.invalid", Phone = "09121234567", PasswordHash = "not-a-login" };
    await using (var db = new NorthwindDbContext(Options()))
    {
        db.Users.Add(user2); await db.SaveChangesAsync();
        var cart = new CartService(db, new ModulePricingService(db), new CampaignPricingService(db));
        var view = await cart.AddAsync(new AddToCartInput { ProductId = first.Id, Users = 30 }, user2.Id);
        Check(view.TotalToman == 1000000m, "Independent race setup price is incorrect");
    }
    var otherGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var otherReady = new CountdownEvent(2);
    var different = Enumerable.Range(0, 2).Select(_ => Task.Run(async () => {
        await using var db = new NorthwindDbContext(Options());
        await db.Database.OpenConnectionAsync(); otherReady.Signal(); await otherGate.Task;
        try {
            var result = await Service(db).CheckoutAsync(new CheckoutInput { RequestId = Guid.NewGuid(), SessionKey = "sql-race-session", BillingName = "Race", BillingEmail = user2.Email!, BillingMobile = user2.Phone!, ExpectedTotalToman = 1000000m }, user2.Id);
            return (Success: true, Error: "", OrderId: result.Order.Id);
        } catch (BusinessRuleException e) { return (Success: false, Error: e.Code, OrderId: Guid.Empty); }
    })).ToArray();
    if (!otherReady.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("Independent race connections could not be prepared");
    otherGate.SetResult();
    var race = await Task.WhenAll(different);
    Check(race.Count(x => x.Success) == 1 && race.Single(x => !x.Success).Error is "cart_empty" or "payment_outcome_unknown", "Independent keys did not produce one success and one rejection");
    await using (var db = new NorthwindDbContext(Options()))
    {
        Check(await db.Orders.CountAsync(x => x.UserId == user2.Id) == 1, "Independent keys created duplicate orders");
        Check(await db.Invoices.CountAsync(x => x.Order!.UserId == user2.Id) == 1, "Independent keys created duplicate invoices");
        Console.WriteLine("PASS concurrency: independent requests for the same cart produced only one order");
    }

    await using (var db = new NorthwindDbContext(Options()))
    {
        var order = await Service(db).CreateManualAsync(new ManualOrderInput { RequestId = Guid.NewGuid(), UserId = user.Id, MarkPaid = true,
            Items = new() { new ManualOrderLineInput { ProductId = first.Id, Users = 37, UnitPriceToman = 12345m } } }, admin.Id);
        Check(order.SubtotalToman == 212345m && order.CategoryCapacities!.Single().AmountToman == 200000m, "Manual order did not charge shared incremental capacity exactly once");
        var refunded = await Service(db).UpdateStatusAsync(order.Id, OrderStatus.Refunded);
        Check(refunded.Payment?.Status == PaymentStatus.Refunded && refunded.Invoice?.Status == InvoiceStatus.Void, "Refund snapshots inconsistent");
        var cap = await db.CategoryCapacities.AsNoTracking().SingleAsync(x => x.UserId == user.Id && x.CategoryId == category.Id);
        Check(cap.ReviewRequired, "Refund did not trigger capacity review");
        try { await Service(db).UpdateStatusAsync(order.Id, OrderStatus.Paid); throw new TestFailure("Refunded order was reopened"); }
        catch (ConflictException ex) when (ex.Code == "invalid_transition") { }
        Console.WriteLine("PASS manual pricing and refund: shared seats, invoice/payment state and review");
    }
    Console.WriteLine("PASS: disposable SQL Server integration checks");
    return 0;
}
catch (SqlException e)
{
    Console.Error.WriteLine($"FAIL: SQL Server error {e.Number}. See server-side diagnostics; credentials are not printed.");
    return 1;
}
catch (TestFailure e)
{
    Console.Error.WriteLine($"FAIL: {e.Message}");
    return 1;
}
catch (Exception e)
{
    // Exception messages from providers can include connection information.
    Console.Error.WriteLine($"FAIL: {e.GetType().Name}. See test logs on the isolated server.");
    return 1;
}
finally
{
    SqlConnection.ClearAllPools();
    if (made && !keep)
    {
        try
        {
            await using var cleanup = new SqlConnection(master.ConnectionString);
            await cleanup.OpenAsync();
            await using var drop = cleanup.CreateCommand();
            drop.CommandText = $"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]";
            await drop.ExecuteNonQueryAsync();
            Console.WriteLine("Deleted disposable database " + name);
        }
        catch (Exception e) { Console.Error.WriteLine($"WARNING: cleanup failed ({e.GetType().Name}); manually remove disposable database {name}."); }
    }
    else if (made) Console.WriteLine("Disposable database retained by explicit ARIA_SQL_KEEP_TEST_DB=1: " + name);
    else Console.Error.WriteLine("No successful CREATE was confirmed. If CREATE timed out, check for an orphaned disposable database named " + name + ".");
}

public sealed class TestFailure(string message) : Exception(message);

public sealed class TestDevelopmentEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } = "Development";
    public string ApplicationName { get; set; } = "Tests";
    public string ContentRootPath { get; set; } = ".";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

public class NoopTaskProxy : DispatchProxy
{
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method?.ReturnType == typeof(Task)) return Task.CompletedTask;
        throw new NotSupportedException(method?.Name);
    }
}
