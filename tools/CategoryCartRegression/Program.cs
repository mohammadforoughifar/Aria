using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Reflection;
using Northwind.Core.Services.Messaging;
using Northwind.Core.Services.Realtime;
using Northwind.Data.Entities.Identity;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Commerce;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

static IConfiguration TestConfig() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:AllowDevelopmentMockCheckout"] = "true" }).Build();
var options = new DbContextOptionsBuilder<NorthwindDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
await using var db = new NorthwindDbContext(options);
var category = new Category { Name = "Automation", Slug = "automation", UsersIncluded = 30, MaxUsers = 100, PricePerUserToman = 100_000m };
var product1 = new Product { Name = "Product A", Slug = "product-a", Category = category, CategoryId = category.Id, BasePriceToman = 1_000_000m, IsActive = true, Platforms = PlatformKind.All, CloudEnabled = true, CloudAnnualPriceToman = 1_200_000m };
var product2 = new Product { Name = "Product B", Slug = "product-b", Category = category, CategoryId = category.Id, BasePriceToman = 2_000_000m, IsActive = true, Platforms = PlatformKind.All };
var plan1 = new Plan { Product = product1, ProductId = product1.Id, Name = "Old plan A", Seats = 1, PriceToman = 700_000m };
var plan2 = new Plan { Product = product2, ProductId = product2.Id, Name = "Old plan B", Seats = 1, PriceToman = 900_000m };
db.AddRange(category, product1, product2, plan1, plan2); await db.SaveChangesAsync();
var module = new ModulePricingService(db);
var cart = new CartService(db, module, new CampaignPricingService(db));
var user = Guid.NewGuid();
db.Users.Add(new User { Id = user, FullName = "Test buyer", Email = "test@example.com" }); await db.SaveChangesAsync();
var view = await cart.AddAsync(new AddToCartInput { ProductId = product1.Id, Users = 35 }, user);
view = await cart.AddAsync(new AddToCartInput { ProductId = product2.Id, Users = 35 }, user);
Console.WriteLine($"Two products, 35 users: expected subtotal=3500000; actual={view.SubtotalToman:0}; line user fees={string.Join(",", view.Items.Select(i => i.UsersToman.ToString("0")))}");
var ok = view.SubtotalToman == 3_500_000m;
var order = new OrderService(db, null!, module, DispatchProxy.Create<INotifyService, NoopTaskProxy>(), DispatchProxy.Create<ISmsService, NoopTaskProxy>(), new CampaignPricingService(db), new TestDevelopmentEnvironment(), TestConfig());
var checkout = await order.CheckoutAsync(new CheckoutInput { RequestId = Guid.NewGuid(), SessionKey = "test-session", BillingName = "Test", BillingEmail = "test@example.com", BillingMobile = "09120000000", ExpectedTotalToman = view.TotalToman }, user);
Console.WriteLine($"Checkout same cart: expected total=3500000; actual={checkout.Order.TotalToman:0}");
ok &= checkout.Order.TotalToman == 3_500_000m;
var mockOrder = await db.Orders.AsNoTracking().SingleAsync(x => x.Id == checkout.Order.Id);
var recovery = await order.RecoverCheckoutAsync(new CheckoutRecoveryInput { RequestId = mockOrder.RequestId!.Value, SessionKey = "test-session" }, user);
Console.WriteLine($"Mock payment recovered as real successful payment: {recovery.Result?.PaymentSucceeded}");
ok &= recovery.Result?.PaymentSucceeded == false;
// A second order for another product must not charge for already acquired category capacity.
var later = await cart.AddAsync(new AddToCartInput { ProductId = product2.Id, Users = 35 }, user);
Console.WriteLine($"Later order for same category: expected subtotal=2000000; actual={later.SubtotalToman:0}");
ok &= later.SubtotalToman == 2_000_000m;
var cloudUser = Guid.NewGuid();
var cloud = await cart.AddAsync(new AddToCartInput { PlanId = plan1.Id, CloudMonths = 12 }, cloudUser);
Console.WriteLine($"Cloud product: expected included=30; actual users={cloud.Items.Single().Users}, included={cloud.Items.Single().IncludedUsers}");
ok &= cloud.Items.Single().Users == 30 && cloud.Items.Single().IncludedUsers == 30;
var planUser = Guid.NewGuid();
var planCart = await cart.AddAsync(new AddToCartInput { PlanId = plan1.Id }, planUser);
Console.WriteLine($"Legacy plan path: expected base=1000000, included=30; actual base={planCart.Items.Single().BaseUnitPriceToman:0}, users={planCart.Items.Single().Users}, included={planCart.Items.Single().IncludedUsers}");
ok &= planCart.Items.Single().BaseUnitPriceToman == 1_000_000m && planCart.Items.Single().Users == 30;
// Old configured cap must not reject a larger category-wide quantity.
var highUser = Guid.NewGuid();
db.Users.Add(new User { Id = highUser, FullName = "High user test", Email = "high@example.com" }); await db.SaveChangesAsync();
var high = await cart.AddAsync(new AddToCartInput { ProductId = product1.Id, Users = 1500 }, highUser);
high = await cart.AddAsync(new AddToCartInput { ProductId = product2.Id, Users = 1500 }, highUser);
Console.WriteLine($"Two products, 1500 users with old max=100: subtotal={high.SubtotalToman:0}");
ok &= high.SubtotalToman == 150_000_000m;
var highCheckout = await order.CheckoutAsync(new CheckoutInput { RequestId = Guid.NewGuid(), SessionKey = "high-test-session", BillingName = "High", BillingEmail = "high@example.com", BillingMobile = "09120000000", ExpectedTotalToman = high.TotalToman }, highUser);
ok &= highCheckout.Order.TotalToman == 150_000_000m;
if (!ok) { Console.WriteLine("FAIL: existing cart does not implement the category-based business rules"); return 1; }
Console.WriteLine("PASS"); return 0;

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
