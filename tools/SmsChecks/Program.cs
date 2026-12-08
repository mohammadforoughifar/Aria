using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Northwind.Api.Messaging;
using Northwind.Core.Services.Messaging;
using Northwind.Data.Persistence;
using System.Net;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
var options = new DbContextOptionsBuilder<NorthwindDbContext>().UseInMemoryDatabase("sms-tests").Options;
var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["KavenegarSms:Sender"]="2000660110", ["KavenegarSms:ApiKey"]="boot-key" }).Build();
await using var db = new NorthwindDbContext(options);
await KavenegarSettingsBootstrap.EnsureAsync(db, config);
var existing = await db.SiteSettings.SingleAsync();
Check(existing.SmsApiKey == "boot-key" && existing.SmsSenderNumber == "2000660110" && !existing.SmsEnabled && existing.SmsSdkSendEnabled == false, "bootstrap defaults");
existing.SmsApiKey = "database-key"; existing.SmsSenderNumber="123456"; existing.SmsEnabled=true; existing.SmsAdminNumber="09120000002"; await db.SaveChangesAsync();
await KavenegarSettingsBootstrap.EnsureAsync(db, config);
Check(existing.SmsApiKey == "database-key" && existing.SmsSenderNumber=="123456", "bootstrap overwrote settings");
await SmsTemplatesSeeder.EnsureAsync(db);
var order = await db.SmsTemplates.SingleAsync(x=>x.Key==SmsTemplateCatalog.OrderCustomer);
var admin = await db.SmsTemplates.SingleAsync(x=>x.Key==SmsTemplateCatalog.OrderAdmin);
Check(order.PatternCode=="Order-Created" && admin.PatternCode=="Admin-received", "pattern names");
Check(!(await db.SmsTemplates.SingleAsync(x=>x.Key==SmsTemplateCatalog.ConsultAdmin)).IsActive, "unapproved default");
admin.PatternCode="order-admin"; admin.IsActive=false; await db.SaveChangesAsync();
await SmsTemplatesSeeder.EnsureAsync(db);
Check(admin.PatternCode=="Admin-received" && !admin.IsActive, "existing migration and status");
admin.IsActive=true; await db.SaveChangesAsync();
var recorder = new Recorder();
var service = new SmsService(db, recorder, NullLogger<SmsService>.Instance, config);
var view = await service.SettingsAsync();
Check(view.HasApiKey && !view.ApiKeyMasked.Contains("database-key"), "key leaked");
await service.UpdateSettingsAsync(new SmsSettingsInput {Enabled=true, ApiKey="", SenderNumber="123456", AdminNumber="09120000002"});
await using(var second = new NorthwindDbContext(options)) { var persisted=await second.SiteSettings.SingleAsync(); Check(persisted.SmsApiKey=="database-key" && persisted.SmsSenderNumber=="123456", "settings persistence"); }
await service.NotifyOrderPlacedAsync(Guid.NewGuid(), "09120000001", "علی رضایی", "A-123", 1234567);
await service.NotifyConsultRequestAsync("09120000001", "علی رضایی", "موضوع");
await service.NotifyDemoRequestAsync("09120000001", "علی رضایی", "موضوع");
Check(recorder.Requests.Count==4, "number of requests");
Check(recorder.Requests[0].PatternCode=="Order-Created" && recorder.Requests[0].Tokens.SequenceEqual(new[]{"علی","A-123"}), "order tokens");
Check(recorder.Requests[1].PatternCode=="Admin-received" && recorder.Requests[1].Tokens.SequenceEqual(new[]{"A-123","علی","1234567"}), "admin tokens");
Check(recorder.Requests[2].PatternCode=="Consult-Received" && recorder.Requests[3].PatternCode=="Demo-Received", "consult/demo");
Check((await db.SmsLogs.CountAsync())==4, "send logs");
var demoAdmin = await db.SmsTemplates.SingleAsync(x=>x.Key==SmsTemplateCatalog.DemoAdmin);
var beforeDemo = recorder.Requests.Count;
await service.NotifyDemoRequestAsync("09120000001", "سارا محمدی", "حسابداری");
Check(recorder.Requests.Count == beforeDemo + 1 && recorder.Requests[^1].PatternCode == "Demo-Received", "disabled admin demo must not affect customer");
demoAdmin.IsActive = true; await db.SaveChangesAsync();
await service.NotifyDemoRequestAsync("09120000001", "سارا محمدی", "حسابداری");
Check(recorder.Requests.Count == beforeDemo + 3 && recorder.Requests[^1].PatternCode == "demo-admin"
    && recorder.Requests[^1].Receptor == "09120000002"
    && recorder.Requests[^1].Tokens.SequenceEqual(new[]{"سارا", "09120000001", "حسابداری"}), "admin demo enabled and tokens");
demoAdmin.IsActive = false; await db.SaveChangesAsync();
var before = recorder.Requests.Count;
var defaultTest = await service.SendTestAsync(new SmsTestInput {Phone="09120000001"});
Check(defaultTest.Success && recorder.Requests[^1].PatternCode == "Order-Created" && recorder.Requests[^1].Tokens.SequenceEqual(new[]{"کاربرِ", "TEST-1001"}), "default test uses approved pattern");
var adminTest = await service.SendTestAsync(new SmsTestInput {Phone="09120000001", TemplateKey=SmsTemplateCatalog.OrderAdmin});
Check(adminTest.Success && recorder.Requests[^1].PatternCode == "Admin-received" && recorder.Requests[^1].Tokens.SequenceEqual(new[]{"TEST-1001", "کاربرِ", "1250000"}), "selected pattern test tokens");
var invalidTest = await service.SendTestAsync(new SmsTestInput {Phone="09120000001", TemplateKey="nonexistent"});
var disabledTest = await service.SendTestAsync(new SmsTestInput {Phone="09120000001", TemplateKey=SmsTemplateCatalog.ConsultAdmin});
Check(invalidTest.Skipped && disabledTest.Skipped && recorder.Requests.Count == before + 2, "invalid or disabled test must not fall back to plain SMS");
var fake = new FakeHandler();
var sender = new KavenegarSmsSender(new HttpClient(fake), db, NullLogger<KavenegarSmsSender>.Instance, config);
var result = await sender.SendAsync(recorder.Requests[1]);
Check(result.Success && fake.Uri is not null && fake.Uri.AbsolutePath.Contains("database-key/verify/lookup") && fake.Uri.Query.Contains("template=Admin-received") && fake.Uri.Query.Contains("token3=1234567"), "HTTP pattern request");
Check(!KavenegarProtocol.Parse("{}", HttpStatusCode.OK).Success, "unstructured response must not count as sent");
Check(KavenegarProtocol.Parse("{\"return\":{\"status\":427,\"message\":\"test\"}}", HttpStatusCode.Forbidden).ProviderCode == 427, "provider code must be available for safe diagnostics");
var sdkConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["KavenegarSms:SdkSendEnabled"]="true"}).Build();
// The stored flag wins over a later configuration change.
await KavenegarSettingsBootstrap.EnsureAsync(db, sdkConfig);
Check(existing.SmsSdkSendEnabled == false, "stored false overwritten by configuration");
var ignoredConfig = await new KavenegarSmsSender(new HttpClient(fake), db, NullLogger<KavenegarSmsSender>.Instance, sdkConfig).SendAsync(recorder.Requests[0]);
Check(ignoredConfig.Success, "sender must use database flag");
await service.UpdateSettingsAsync(new SmsSettingsInput { Enabled=true, SenderNumber="123456", AdminNumber="09120000002", SdkSendEnabled=true });
await using (var second = new NorthwindDbContext(options))
    Check((await second.SiteSettings.SingleAsync()).SmsSdkSendEnabled == true, "SDK flag not persisted");
var noSdk = await sender.SendAsync(recorder.Requests[0]);
Check(!noSdk.Success, "unsupported SDK must not silently send");
await KavenegarSettingsBootstrap.EnsureAsync(db, config);
Check(existing.SmsSdkSendEnabled == true, "stored true overwritten by configuration");
var customConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["KavenegarSms:OrderCreatedTemplate"]="CustomOrder"}).Build();
await SmsTemplatesSeeder.EnsureAsync(db, customConfig);
Check(order.PatternCode == "CustomOrder", "configured template name not applied");
await SmsTemplatesSeeder.EnsureAsync(db, config);
Check(order.PatternCode == "Order-Created", "template default not restored");
var bootOptions = new DbContextOptionsBuilder<NorthwindDbContext>().UseInMemoryDatabase("sms-sdk-bootstrap").Options;
await using (var bootDb = new NorthwindDbContext(bootOptions)) {
    await KavenegarSettingsBootstrap.EnsureAsync(bootDb, sdkConfig);
    Check((await bootDb.SiteSettings.SingleAsync()).SmsSdkSendEnabled == true, "SDK flag config bootstrap");
}
Console.WriteLine("PASS: defaults, persistence, status, four templates and tokens, HTTP stub, SDK flag, response validation");
class Recorder : ISmsSender { public string Provider => "fake"; public List<SmsSendRequest> Requests {get;} = new(); public Task<SmsSendResult> SendAsync(SmsSendRequest request, CancellationToken ct=default) { Requests.Add(request); return Task.FromResult(SmsSendResult.Ok("1")); } }
class FakeHandler : HttpMessageHandler { public Uri? Uri; protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) { Uri=request.RequestUri; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"return\":{\"status\":200},\"entries\":[{\"messageid\":123}]}")}); } }
