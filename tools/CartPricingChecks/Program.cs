using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Commerce;
using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Commerce;
using Northwind.Core.Services.Common;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
static async Task Reject(Func<Task> action, string code) {
    try { await action(); throw new Exception("Expected " + code); }
    catch (AppException ex) { Check(ex.Code == code, $"Expected {code}, got {ex.Code}"); }
}
var options = new DbContextOptionsBuilder<NorthwindDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
await using var db = new NorthwindDbContext(options);
var category = new Category { Name = "Test", Slug = "test", UsersIncluded = 30, CompaniesIncluded = 1,
    MaxUsers = 100, MaxExtraCompanies = 10, AllowMultiCompany = true, AllowMobileAddons = true,
    PricePerUserToman = 2_000_000, PricePerExtraCompanyToman = 3_000_000, PriceAndroidToman = 4_000_000, PriceIosToman = 5_000_000 };
var product = new Product { Name = "Product", Slug = "product", Category = category, CategoryId = category.Id,
    BasePriceToman = 10_000_000, Platforms = PlatformKind.All, CloudEnabled = true, CloudAnnualPriceToman = 24_000_000, IsActive = true };
var other = new Product { Name = "Other", Slug = "other", Category = category, CategoryId = category.Id,
    BasePriceToman = 20_000_000, Platforms = PlatformKind.All, IsActive = true };
var plan = new Plan { Product = product, ProductId = product.Id, Name = "Obsolete", PriceToman = 50_000_000, Seats = 5 };
db.AddRange(category, product, other, plan); await db.SaveChangesAsync();
var pricing = new ModulePricingService(db); var cart = new CartService(db, pricing, new CampaignPricingService(db)); var user = Guid.NewGuid();
var view = await cart.AddAsync(new AddToCartInput { PlanId = plan.Id }, user);
var line = view.Items.Single();
Check(line.Users == 30 && line.IncludedUsers == 30 && line.BaseUnitPriceToman == 10_000_000, "old plan should identify product, not set price or seats");
view = await cart.UpdateLineConfigurationAsync(null, user, line.Id, new CartLineConfigInput { Users = 35, ExtraCompanies = 1, IncludeAndroid = true });
Check(view.Items.Single().BaseUnitPriceToman == 17_000_000 && view.CategoryCapacities!.Single().AmountToman == 10_000_000, "product addons separate from shared users");
view = await cart.AddAsync(new AddToCartInput { ProductId = other.Id, Users = 35 }, user);
Check(view.CategoryCapacities!.Count == 1 && view.CategoryCapacities.Single().AmountToman == 10_000_000 && view.SubtotalToman == 47_000_000, "shared users charged once");
view = await cart.UpdateQuantityAsync(null, user, line.Id, 2);
Check(view.CategoryCapacities!.Single().AmountToman == 10_000_000, "quantity must not multiply shared fee");
view = await cart.UpdateLineConfigurationAsync(null, user, line.Id, new CartLineConfigInput { Users = 36, ExtraCompanies = 1, IncludeAndroid = true });
Check(view.Items.All(x => x.Users == 36) && view.CategoryCapacities!.Single().AmountToman == 12_000_000, "shared update should synchronize rows");
var stored = await db.CartItems.Include(c => c.Plan).ThenInclude(p => p!.Product).ThenInclude(p => p!.Category).SingleAsync(c => c.Id == line.Id);
CartPricing.ValidateCheckout(pricing, stored);
product.BasePriceToman += 1; await db.SaveChangesAsync();
try { CartPricing.ValidateCheckout(pricing, stored); throw new Exception("stale product price accepted"); }
catch (BusinessRuleException ex) { Check(ex.Code == "cart_price_changed", "stale product price wrong error"); }
var old = new CartItem { Plan = plan, PlanId = plan.Id, UserId = Guid.NewGuid(), SessionKey = "old-session", PricingOrigin = CartPricingOrigin.Legacy };
db.CartItems.Add(old); await db.SaveChangesAsync();
Check(CartPricing.RequiresReconfiguration(old), "old cart should be rejected");
await Reject(() => cart.UpdateLineConfigurationAsync(null, old.UserId, old.Id, new CartLineConfigInput { Users = 30 }), "cart_reconfigure_required");
await cart.RemoveAsync(null, old.UserId, old.Id);
Check(!await db.CartItems.AnyAsync(x => x.Id == old.Id), "legacy cart must be removable");
var cloudUser = Guid.NewGuid();
view = await cart.AddAsync(new AddToCartInput { ProductId = product.Id, CloudMonths = 12 }, cloudUser);
Check(view.Items.Single().Users == 30 && view.Items.Single().BaseUnitPriceToman == 24_000_000, "cloud category users");
await Reject(() => cart.AddAsync(new AddToCartInput { ProductId = product.Id, CloudMonths = 12, IncludeAndroid = true }, Guid.NewGuid()), "cloud_options_invalid");
var quote = await pricing.QuoteAsync(new[] { new ModuleSelection { ProductId = product.Id, Users = 35 }, new ModuleSelection { ProductId = other.Id, Users = 35 } });
Check(quote.Lines.Sum(x => x.Price.UsersToman) == 10_000_000, "catalog quote charged users twice");
Console.WriteLine("PASS: category pricing, plan compatibility, cart grouping, quantities, updates, addons, stale prices, legacy carts, cloud and estimates");
