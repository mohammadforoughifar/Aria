using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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

static void Check(bool condition, string what) { if (!condition) throw new Exception(what); Console.WriteLine("PASS " + what); }
static async Task Reject(Func<Task> operation, string code) { try { await operation(); throw new Exception("accepted " + code); } catch (AppException ex) { Check(ex.Code == code, "reject " + code); } }
static IConfiguration TestConfig() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:AllowDevelopmentMockCheckout"] = "true" }).Build();
var opts = new DbContextOptionsBuilder<NorthwindDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
await using var db = new NorthwindDbContext(opts);
var a = new Category { Name = "A", Slug = "a", PackageWebPriceToman = 10, PackageAndroidPriceToman = 20, PackageIosPriceToman = 30, UsersIncluded = 2, CompaniesIncluded = 1, MaxExtraCompanies = 5 };
var b = new Category { Name = "B", Slug = "b", PackageWebPriceToman = 10, PackageAndroidPriceToman = 20, PackageIosPriceToman = 30 };
var product = new Product { Name = "A1", Slug = "a1", Category = a, CategoryId = a.Id, Platforms = PlatformKind.All, IsActive = true, BasePriceToman = 100 };
var productB = new Product { Name = "B1", Slug = "b1", Category = b, CategoryId = b.Id, Platforms = PlatformKind.Windows, IsActive = true, BasePriceToman = 200 };
var buyer = new User { FullName = "Buyer", Email = "buyer@example.test" };
var other = new User { FullName = "Other", Email = "other@example.test" };
db.AddRange(a,b,product,productB,buyer,other); await db.SaveChangesAsync();
var module = new ModulePricingService(db);
var campaign = new CampaignPricingService(db);
var cart = new CartService(db, module, campaign);
var input = new PackageCartSelectionInput { SessionKey = "guest-test-1234", Platforms = 3, Users = 1500, Companies = 2, ProductIds = new() { product.Id } };
await PackageCart.SaveAsync(db,a.Id,input,null,default);
var first = await cart.GetAsync(input.SessionKey,null);
Check(first.Packages?.Count == 1 && first.Packages[0].Users == 1500 && first.Packages[0].Products.Single().Id == product.Id && first.ItemCount == 1, "guest selection round trip");
Check((await cart.GetAsync("guest-other-1234",null)).Packages?.Count == 0, "other guest isolated");
await Reject(() => PackageCart.RemoveAsync(db, first.Packages![0].Id,"guest-other-1234",null,default), "not_found");
var invalid = new PackageCartSelectionInput { SessionKey = input.SessionKey, Platforms = 2, Users = 1, Companies = 1, ProductIds = new() { productB.Id } };
await Reject(() => PackageCart.SaveAsync(db,b.Id,invalid,null,default), "package_selection_invalid");
invalid.Platforms = 1;
await PackageCart.SaveAsync(db,b.Id,invalid,null,default);
Check((await cart.GetAsync(input.SessionKey,null)).Packages?.Count == 2, "multiple packages");
var merged = await cart.GetAsync(input.SessionKey,buyer.Id);
Check(merged.Packages?.Count == 2 && (await cart.GetAsync(null,buyer.Id)).Packages?.Count == 2, "guest adopted to account");
Check((await cart.GetAsync(input.SessionKey,other.Id)).Packages?.Count == 0, "account ownership isolation");
input.Users = 3;
await PackageCart.SaveAsync(db,a.Id,input,buyer.Id,default);
Check((await cart.GetAsync(null,buyer.Id)).Packages?.Single(x=>x.CategoryId==a.Id).Users == 3, "edit persisted");
// A separate guest browser with the same category must not silently overwrite the account.
var conflicting = new PackageCartSelectionInput { SessionKey = "guest-conflict-123", Platforms = 1, Users = 2, Companies = 1, ProductIds = new() { product.Id } };
await PackageCart.SaveAsync(db, a.Id, conflicting, null, default);
var conflictCart = await cart.GetAsync(conflicting.SessionKey, buyer.Id);
Check(conflictCart.Packages?.Count(x => x.CategoryId == a.Id && x.HasCategoryConflict) == 2, "conflicting guest and account selections preserved");
await Reject(() => PackageCart.SaveAsync(db, a.Id, conflicting, buyer.Id, default), "package_cart_merge_conflict");
var guestConflict = await db.PackageCartSelections.SingleAsync(x => x.SessionKey == conflicting.SessionKey && x.UserId == null);
await PackageCart.RemoveAsync(db, guestConflict.Id, conflicting.SessionKey, buyer.Id, default);
var plan = new Plan { Product = product, ProductId = product.Id, Name = "legacy", Seats = 1, PriceToman = 100 };
db.Plans.Add(plan); await db.SaveChangesAsync();
await cart.AddAsync(new AddToCartInput { ProductId = product.Id, Users = 2 }, buyer.Id);
var noMock = new OrderService(db, null!, module, DispatchProxy.Create<INotifyService, NoopTaskProxy>(), DispatchProxy.Create<ISmsService, NoopTaskProxy>(), campaign);
await Reject(() => noMock.CheckoutAsync(new CheckoutInput(), buyer.Id), "payment_gateway_unavailable");
var production = new TestDevelopmentEnvironment { EnvironmentName = "Production" };
var prodMock = new OrderService(db, null!, module, DispatchProxy.Create<INotifyService, NoopTaskProxy>(), DispatchProxy.Create<ISmsService, NoopTaskProxy>(), campaign, production, TestConfig());
await Reject(() => prodMock.CheckoutAsync(new CheckoutInput(), buyer.Id), "payment_gateway_unavailable");
var order = new OrderService(db, null!, module, DispatchProxy.Create<INotifyService, NoopTaskProxy>(), DispatchProxy.Create<ISmsService, NoopTaskProxy>(), campaign, new TestDevelopmentEnvironment(), TestConfig());
await Reject(() => order.CheckoutAsync(new CheckoutInput { CardNumber = "not-a-card-test" }, buyer.Id), "card_data_not_allowed");
await Reject(() => order.CheckoutAsync(new CheckoutInput { RequestId = Guid.NewGuid(), SessionKey = input.SessionKey, BillingName = "Buyer", BillingEmail = "buyer@example.test", BillingMobile = "09120000000" }, buyer.Id), "package_checkout_not_available");
var storedProduct = await db.Products.SingleAsync(p => p.Id == product.Id); storedProduct.Platforms = PlatformKind.Windows; await db.SaveChangesAsync();
Check((await cart.GetAsync(null,buyer.Id)).Packages?.Single(x => x.CategoryId == a.Id).RequiresReconfiguration == true, "catalog change flagged");
var own = (await cart.GetAsync(null,buyer.Id)).Packages!;
await PackageCart.RemoveAsync(db,own[0].Id,null,buyer.Id,default);
Check((await cart.GetAsync(null,buyer.Id)).Packages?.Count == 1, "remove one");
await cart.ClearAsync(null,buyer.Id);
Check((await cart.GetAsync(null,buyer.Id)).Packages?.Count == 0, "clear packages");
Console.WriteLine("InMemory only: SQL locking, migrations and concurrent transactions not tested.");
public class NoopTaskProxy : DispatchProxy
{
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method?.ReturnType == typeof(Task)) return Task.CompletedTask;
        throw new NotSupportedException(method?.Name);
    }
}

public sealed class TestDevelopmentEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } = "Development";
    public string ApplicationName { get; set; } = "Tests";
    public string ContentRootPath { get; set; } = ".";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
