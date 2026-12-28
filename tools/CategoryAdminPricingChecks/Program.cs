using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Catalog;
using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Common;
using Northwind.Data.Persistence;

static void Check(bool value, string name) { if (!value) throw new Exception(name); }
var options = new DbContextOptionsBuilder<NorthwindDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
await using var db = new NorthwindDbContext(options);
var svc = new CategoryService(db);
CategoryInput Input() => new() { Name = "Package", Slug = "package", UsersIncluded = 1500, CompaniesIncluded = 2,
    PricePerUserToman = 1000m, PricePerExtraCompanyToman = 3000m, MaxUsers = 50,
    PriceAndroidToman = 700m, PriceIosToman = 900m };
var initial = await svc.CreateAsync(Input());
Check(initial.Pricing.PackageWebPriceToman is null && initial.Pricing.PackageAndroidPriceToman is null, "unconfigured is not free");
Check(initial.Pricing.UsersIncluded == 1500 && initial.Pricing.PricePerUserToman == 1000m, "included users and rate saved without previous ceiling");
var update = Input();
update.PackagePricingConfigured = true;
update.PackageWebPriceToman = 0; update.PackageAndroidPriceToman = 4_000_000; update.PackageIosPriceToman = 5_000_000;
var saved = await svc.UpdateAsync(initial.Id, update);
Check(saved.Pricing.PackageWebPriceToman == 0 && saved.Pricing.PackageAndroidPriceToman == 4_000_000 && saved.Pricing.PackageIosPriceToman == 5_000_000, "independent prices round trip including explicitly free web");
Check(saved.Pricing.PriceAndroidToman == 700 && saved.Pricing.PriceIosToman == 900, "legacy mobile prices not overwritten");
var oldClient = Input();
var preserved = await svc.UpdateAsync(initial.Id, oldClient);
Check(preserved.Pricing.PackageAndroidPriceToman == 4_000_000, "older client omission preserves package prices");
var invalid = Input(); invalid.PackagePricingConfigured = true; invalid.PackageWebPriceToman = 1; invalid.PackageAndroidPriceToman = -1; invalid.PackageIosPriceToman = 1;
try { await svc.UpdateAsync(initial.Id, invalid); throw new Exception("negative package price accepted"); }
catch (BadRequestException) { }
var missing = Input(); missing.PackagePricingConfigured = true; missing.PackageWebPriceToman = 1; missing.PackageAndroidPriceToman = 2;
try { await svc.UpdateAsync(initial.Id, missing); throw new Exception("missing package price accepted"); }
catch (BadRequestException) { }
var clear = Input(); clear.PackagePricingConfigured = false;
var cleared = await svc.UpdateAsync(initial.Id, clear);
Check(cleared.Pricing.PackageWebPriceToman is null && cleared.Pricing.PackageAndroidPriceToman is null && cleared.Pricing.PackageIosPriceToman is null, "configuration disabled");
Console.WriteLine("Category admin package prices and backwards compatibility: PASS (InMemory)");
