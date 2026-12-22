using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Commerce;
using Northwind.Core.Services.Common;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Entities.Commerce;
using Northwind.Data.Entities.Identity;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
static async Task Reject(Func<Task> action, string code) {
    try { await action(); throw new Exception("Expected " + code); }
    catch (AppException ex) { Check(ex.Code == code, $"Expected {code}, got {ex.Code}"); }
}
var options = new DbContextOptionsBuilder<NorthwindDbContext>()
    .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
await using var db = new NorthwindDbContext(options);
var category = new Category { Id = Guid.NewGuid(), Name = "Test", Slug = "test", UsersIncluded = 1, CompaniesIncluded = 1,
    MaxUsers = 100, MaxExtraCompanies = 10, AllowMultiCompany = true, AllowMobileAddons = true,
    PricePerUserToman = 2_000_000, PricePerExtraCompanyToman = 3_000_000, PriceAndroidToman = 4_000_000, PriceIosToman = 5_000_000 };
var product = new Product { Id = Guid.NewGuid(), Name = "Product", Slug = "product", Category = category, CategoryId = category.Id,
    BasePriceToman = 10_000_000, Platforms = PlatformKind.All, CloudEnabled = true, CloudAnnualPriceToman = 24_000_000, IsActive = true };
var plan = new Plan { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Name = "Five users", PriceToman = 50_000_000, Seats = 5 };
var second = new Plan { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Name = "Ten users", PriceToman = 80_000_000, Seats = 10 };
var campaign = new DiscountCampaign { Id = Guid.NewGuid(), Title = "10%", PercentOff = 10, StartsAt = DateTime.UtcNow.AddDays(-1), EndsAt = DateTime.UtcNow.AddDays(1),
    Targets = new List<DiscountCampaignTarget> { new() { Id = Guid.NewGuid(), ProductId = product.Id } } };
db.AddRange(category, product, plan, second, campaign); await db.SaveChangesAsync();
var pricing = new ModulePricingService(db); var discounts = new CampaignPricingService(db); var cart = new CartService(db, pricing, discounts);
var user = Guid.NewGuid();
var view = await cart.AddAsync(new AddToCartInput { PlanId = plan.Id }, user);
var line = view.Items.Single();
Check(line.Users == 5 && line.IncludedUsers == 5 && line.BaseToman == 50_000_000 && line.UnitPriceToman == 45_000_000, "initial plan");
view = await cart.AddAsync(new AddToCartInput { PlanId = second.Id }, user);
Check(view.Items.Single(x => x.PlanId == plan.Id).UnitPriceToman == 45_000_000 && view.Items.Single(x => x.PlanId == second.Id).UnitPriceToman == 72_000_000, "two plan discount collision");
var id = line.Id;
view = await cart.UpdateLineConfigurationAsync(null, user, id, new CartLineConfigInput { Users = 6 });
line = view.Items.Single(x => x.Id == id);
Check(line.BaseToman == 50_000_000 && line.UsersToman == 2_000_000 && line.BaseUnitPriceToman == 52_000_000 && line.UnitPriceToman == 46_800_000, "extra user");
view = await cart.UpdateLineConfigurationAsync(null, user, id, new CartLineConfigInput { Users = 6, ExtraCompanies = 1, IncludeAndroid = true });
line = view.Items.Single(x => x.Id == id);
Check(line.BaseToman == 50_000_000 && line.UsersToman == 2_000_000 && line.CompaniesToman == 3_000_000 && line.AndroidToman == 4_000_000 && line.BaseUnitPriceToman == 59_000_000 && line.UnitPriceToman == 53_100_000, "add-ons");
Check(line.BaseToman + line.UsersToman + line.CompaniesToman + line.AndroidToman + line.IosToman == line.BaseUnitPriceToman, "breakdown sum");
view = await cart.UpdateLineConfigurationAsync(null, user, id, new CartLineConfigInput { Users = 5 });
Check(view.Items.Single(x => x.Id == id).BaseUnitPriceToman == 50_000_000, "return to plan base");
await Reject(() => cart.UpdateLineConfigurationAsync(null, user, id, new CartLineConfigInput { Users = 4 }), "users_below_plan");
await Reject(() => cart.AddAsync(new AddToCartInput { ProductId = product.Id, Users = 6 }, user), "cart_pricing_origin_conflict");
var other = Guid.NewGuid();
view = await cart.AddAsync(new AddToCartInput { ProductId = product.Id, Users = 6 }, other);
line = view.Items.Single();
Check(line.PricingOrigin == "Module" && line.BaseToman == 10_000_000 && line.UsersToman == 10_000_000 && line.BaseUnitPriceToman == 20_000_000 && line.IncludedUsers == 1, "module pricing changed");
view = await cart.UpdateLineConfigurationAsync(null, other, line.Id, new CartLineConfigInput { Users = 7, ExtraCompanies = 1 });
Check(view.Items.Single().BaseUnitPriceToman == 25_000_000, "module reconfiguration");
await Reject(() => cart.AddAsync(new AddToCartInput { PlanId = plan.Id }, other), "cart_pricing_origin_conflict");
var stored = await db.CartItems.Include(c => c.Plan).ThenInclude(p => p!.Product).ThenInclude(p => p!.Category).SingleAsync(c => c.Id == id);
CartPricing.ValidateCheckout(pricing, stored);
category.PricePerUserToman = 9_000_000; await db.SaveChangesAsync();
// Price changes affect checkout only if the configured row's calculation changes.
stored.Users = 6; stored.ConfiguredUnitPriceToman = 52_000_000;
try { CartPricing.ValidateCheckout(pricing, stored); throw new Exception("stale price accepted"); }
catch (BusinessRuleException ex) { Check(ex.Code == "cart_price_changed", "stale price wrong error"); }
var old = new CartItem { Id = Guid.NewGuid(), PlanId = plan.Id, Plan = plan, UserId = Guid.NewGuid(), SessionKey = "old-session", Users = 6,
    ConfiguredUnitPriceToman = 12_000_000, PricingOrigin = CartPricingOrigin.Legacy };
db.CartItems.Add(old); await db.SaveChangesAsync();
Check(CartPricing.RequiresReconfiguration(old), "legacy not flagged");
try { CartPricing.ValidateCheckout(pricing, old); throw new Exception("legacy accepted"); }
catch (BusinessRuleException ex) { Check(ex.Code == "cart_reconfigure_required", "legacy wrong error"); }
await Reject(() => cart.UpdateLineConfigurationAsync(null, old.UserId, old.Id, new CartLineConfigInput { Users = 7 }), "cart_reconfigure_required");
// Exercise actual checkout entry point for rejected legacy/stale carts, not just the helper.
var checkoutService = new OrderService(db, null!, pricing, null!, null!, discounts);
var checkoutInput = new CheckoutInput { SessionKey = "test-session", BillingName = "Test", BillingEmail = "test@example.com", BillingMobile = "09120000000" };
db.Users.Add(new User { Id = old.UserId!.Value, FullName = "Legacy", Email = "legacy@example.com" });
db.Users.Add(new User { Id = user, FullName = "Stale", Email = "stale@example.com" });
await db.SaveChangesAsync();
await Reject(() => checkoutService.CheckoutAsync(checkoutInput, old.UserId), "cart_reconfigure_required");
await Reject(() => checkoutService.CheckoutAsync(checkoutInput, user), "cart_price_changed");
Check(await db.Orders.CountAsync() == 0 && await db.CartItems.AnyAsync(x => x.Id == old.Id), "failed checkout modified order/cart");
await cart.RemoveAsync(null, old.UserId, old.Id);
Check(!await db.CartItems.AnyAsync(x => x.Id == old.Id), "legacy row cannot be removed");
// A plan can include more users than the category cap: the included seats remain valid, but no extras.
category.MaxUsers = 3;
var atMinimum = pricing.CalculateForPlan(product, category, plan, new ModuleSelection { Users = 5 });
Check(atMinimum.TotalToman == 50_000_000, "category cap invalidated included seats");
try { pricing.CalculateForPlan(product, category, plan, new ModuleSelection { Users = 6 }); throw new Exception("category cap ignored"); }
catch (BadRequestException e) { Check(e.Code == "users_out_of_range", "unexpected cap error"); }
category.MaxUsers = 100;
var cloudUser = Guid.NewGuid();
view = await cart.AddAsync(new AddToCartInput { PlanId = plan.Id, CloudMonths = 12 }, cloudUser);
Check(view.Items.Single().BaseUnitPriceToman == 24_000_000, "cloud price");
await Reject(() => cart.UpdateLineConfigurationAsync(null, cloudUser, view.Items.Single().Id, new CartLineConfigInput { Users = 6 }), "cloud_not_configurable");
Console.WriteLine("PASS: plan base, included seats, users/companies/mobile, repeat edits, minimum, campaign per plan, module, collisions, legacy, stale checkout rejection, cap and cloud");
