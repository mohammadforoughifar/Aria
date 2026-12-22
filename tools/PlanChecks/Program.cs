using Microsoft.EntityFrameworkCore;
using Northwind.Core.Models.Catalog;
using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Common;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;
using Northwind.Data.Persistence;

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
var options = new DbContextOptionsBuilder<NorthwindDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
await using var db = new NorthwindDbContext(options);
var product = new Product { Id = Guid.NewGuid(), Name = "test", Slug = "test" };
var old = new Plan { Id = Guid.NewGuid(), ProductId = product.Id, Name = "old", BillingType = BillingType.Annual,
    LicenseMonths = 50, Seats = 50, PriceToman = 1234567, Features = new() { "keep" }, SortOrder = 7, Description = "keep description" };
var oneTime = new Plan { Id = Guid.NewGuid(), ProductId = product.Id, Name = "one-time", BillingType = BillingType.OneTime, LicenseMonths = 50 };
db.Products.Add(product); db.Plans.AddRange(old, oneTime); await db.SaveChangesAsync();
var service = new ProductService(db, null!);
var before = await db.Plans.AsNoTracking().SingleAsync(x => x.Id == old.Id);
Check(before.LicenseMonths == 50, "Existing plan must not be silently changed");
try { await service.AddPlanAsync(product.Id, new PlanInput { Name = "bad", BillingType = BillingType.Annual, LicenseMonths = 50 }); throw new Exception("Annual 50 months accepted"); }
catch (BadRequestException e) { Check(e.Code == "annual_duration_invalid", "Unexpected validation error"); }
try { await service.UpdatePlanAsync(old.Id, new PlanInput { Name = "bad", BillingType = BillingType.Annual, LicenseMonths = 50 }); throw new Exception("Annual invalid update accepted"); }
catch (BadRequestException e) { Check(e.Code == "annual_duration_invalid", "Unexpected update validation error"); }
try { await service.FixAnnualPlanDurationAsync(oneTime.Id); throw new Exception("Non-annual plan changed"); }
catch (BadRequestException e) { Check(e.Code == "not_annual_plan", "Unexpected non-annual validation error"); }
var result = await service.FixAnnualPlanDurationAsync(old.Id);
Check(result.LicenseMonths == 12 && result.Seats == 50 && result.PriceToman == 1234567, "Annual repair or value preservation failed");
var after = await db.Plans.AsNoTracking().SingleAsync(x => x.Id == old.Id);
Check(after.Features.SequenceEqual(new[] { "keep" }) && after.SortOrder == 7 && after.Description == "keep description", "Plan data was lost");
Check((await db.Plans.AsNoTracking().SingleAsync(x => x.Id == oneTime.Id)).LicenseMonths == 50, "Other plan was changed");
var created = await service.AddPlanAsync(product.Id, new PlanInput { Name = "annual", BillingType = BillingType.Annual, Seats = 50, LicenseMonths = 12, PriceToman = 1234 });
Check(created.Seats == 50 && created.LicenseMonths == 12 && created.PriceToman == 1234, "Valid annual plan failed");
Console.WriteLine("PASS: annual validation, targeted repair, preserved prices/users/features, existing and one-time data unchanged");
