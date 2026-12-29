using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.Hosting.StaticWebAssets;
using Microsoft.EntityFrameworkCore;
using Northwind.Api;
using Northwind.Api.Middleware;
using Northwind.Api.Storage;
using Northwind.Core.Services.Security;
using Northwind.Core.Services.Seed;
using Northwind.Data;
using Northwind.Data.Persistence;

/* ---------- سروِ فایل‌هایِ کلاینت در اجرایِ تک‌پروژه‌ای (ویندوز/ویژوال استودیو) ----------
   وقتی API را تنها اجرا می‌کنید، پوشهٔ wwwroot کنارِ خودش خالی است و آدرسِ API
   صفحهٔ سفید نشان می‌داد. اگر متغیرِ ASPNETCORE_WEBROOT ست نشده باشد، هم
   منابعِ wwwroot کلاینت سرو می‌شود، هم خروجیِ بیلد (_framework) و هم باندلِ
   استایل‌هایِ ایزوله‌شده (Northwind.Client.styles.css در obj/.../scopedcss/bundle)
   که بدون آن کامپوننت‌هایِ Razor (از جمله موشن اینترو) بی‌استایل می‌مانند؛
   نتیجه: http://localhost:5182 خودش سایت را کامل نشان می‌دهد و به اجرایِ
   هم‌زمانِ دو پروژه نیازی نیست. (ریشهٔ وب باید پیش از ساختِ builder تعیین
   شود، وگرنه ASP.NET Core خطایِ «web root changed» می‌دهد.)                 */
(string? WebRoot, string? FrameworkRoot, string? ScopedCssRoot, string? ClientManifest) ClientStaticRoots()
{
    var publishedWebRoot = Environment.GetEnvironmentVariable("ASPNETCORE_WEBROOT");
    if (!string.IsNullOrWhiteSpace(publishedWebRoot))
    {
        // اسکریپتِ انتشار ریشهٔ آمادهٔ کلاینت را می‌دهد؛ اما پیش‌تر اینجا
        // همه‌چیز null برمی‌گشت و MapFallback آن را «کلاینت بیلد نشده» می‌دید.
        // حالا وجودِ boot.json و CSSِ ایزوله را در همان ریشه می‌سنجیم تا
        // انتشارِ سالم، صفحهٔ ۵۰۳ِ اشتباه نگیرد.
        var webRoot = Path.GetFullPath(publishedWebRoot);
        if (!Directory.Exists(webRoot)) return (null, null, null, null);

        var publishedFramework = Path.Combine(webRoot, "_framework");
        var hasFramework = HasClientRuntime(publishedFramework);
        var hasScopedCss = File.Exists(Path.Combine(webRoot, "Northwind.Client.styles.css"));

        return (webRoot,
                hasFramework ? publishedFramework : null,
                hasScopedCss ? webRoot : null, null);
    }

    static bool HasClientRuntime(string path) =>
        File.Exists(Path.Combine(path, "blazor.boot.json")) &&
        File.Exists(Path.Combine(path, "blazor.webassembly.js")) &&
        File.Exists(Path.Combine(path, "dotnet.js"));

    static string? FindClientProjectDir()
    {
        var candidates = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
        foreach (var start in candidates)
        {
            if (string.IsNullOrWhiteSpace(start)) continue;
            var dir = new DirectoryInfo(Path.GetFullPath(start));
            while (dir is not null)
            {
                var probe = Path.Combine(dir.FullName, "Client", "Northwind.Client");
                if (File.Exists(Path.Combine(probe, "Northwind.Client.csproj")))
                    return probe;
                dir = dir.Parent;
            }
        }
        var fallback = Path.GetFullPath(Path.Combine(
            Directory.GetCurrentDirectory(), "..", "..", "Client", "Northwind.Client"));
        return Directory.Exists(fallback) ? fallback : null;
    }

    var client = FindClientProjectDir();
    if (client is null)
        return (null, null, null, null);

    var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
    var preferredConfig = string.IsNullOrEmpty(env) || env.Equals("Development", StringComparison.OrdinalIgnoreCase)
        ? "Debug" : "Release";
    var configs = preferredConfig == "Debug"
        ? new[] { "Debug", "Release" }
        : new[] { "Release", "Debug" };

    // فایل‌هایِ خودِ سایت (index.html، css، فونت‌ها) در سورسِ کلاینت‌اند.
    var web = Path.Combine(client, "wwwroot");

    var sandboxBuild = Environment.GetEnvironmentVariable("ARIA_SANDBOX")?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
    var sandboxBuildRoot = Environment.GetEnvironmentVariable("ARIA_BUILD_DIR");
    if (sandboxBuild && string.IsNullOrWhiteSpace(sandboxBuildRoot))
        sandboxBuildRoot = "/tmp/aria-build/";

    string? framework = null;
    string? scopedCss = null;
    string? clientManifest = null;

    foreach (var cfg in configs)
    {
        var binWwwrootCandidates = new List<string>
        {
            Path.Combine(client, "bin", cfg, "net9.0", "wwwroot")
        };
        var objBundleCandidates = new List<string>
        {
            Path.Combine(client, "obj", cfg, "net9.0", "scopedcss", "bundle")
        };

        if (sandboxBuild && !string.IsNullOrWhiteSpace(sandboxBuildRoot))
        {
            binWwwrootCandidates.Insert(0, Path.Combine(sandboxBuildRoot, "bin", "Northwind.Client", cfg, "net9.0", "wwwroot"));
            objBundleCandidates.Insert(0, Path.Combine(sandboxBuildRoot, "obj", "Northwind.Client", cfg, "net9.0", "scopedcss", "bundle"));
        }

        if (framework is null && clientManifest is null)
        {
            foreach (var www in binWwwrootCandidates)
            {
                var fw = Path.Combine(www, "_framework");
                if (HasClientRuntime(fw))
                {
                    framework = fw;
                    break;
                }
            }
            // SDK 10/11 may keep build assets in obj and expose them via this manifest.
            // Prefer the active configuration's manifest over an older build of another config.
            if (framework is null)
            {
                foreach (var www in binWwwrootCandidates)
                {
                    var manifest = Path.Combine(Directory.GetParent(www)!.FullName, "Northwind.Client.staticwebassets.runtime.json");
                    if (File.Exists(manifest)) { clientManifest = manifest; break; }
                }
            }
        }

        if (scopedCss is null)
        {
            foreach (var dir in objBundleCandidates.Concat(binWwwrootCandidates))
            {
                if (File.Exists(Path.Combine(dir, "Northwind.Client.styles.css")))
                {
                    scopedCss = dir;
                    break;
                }
            }
        }

        if ((framework is not null || clientManifest is not null) && scopedCss is not null)
            break;
    }

    return (Directory.Exists(web) ? web : null, framework, scopedCss, clientManifest);
}

/* کنسولِ ویندوز (به‌ویژه پنجرهٔ Outputِ ویژوال استودیو) با کدپیجِ پیش‌فرض، متنِ
   فارسیِ لاگ‌ها را «?????» نشان می‌دهد. خروجی را UTF-8 می‌کنیم تا پیام‌هایِ راهنما
   خوانا بمانند؛ اگر کنسول پشتیبانی نکند بی‌صدا رد می‌شویم. */
try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { /* بی‌اهمیت */ }

var (clientWebRoot, clientFrameworkRoot, clientScopedCssRoot, clientManifest) = ClientStaticRoots();
var builder = clientWebRoot is null
    ? WebApplication.CreateBuilder(args)
    : WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = clientWebRoot });

// Load only the trusted local build manifest, never a request-supplied path.
// This is needed when the SDK exposes framework files virtually instead of copying
// them to bin/.../wwwroot/_framework. Published apps keep using their physical files.
var clientFrameworkAvailable = clientFrameworkRoot is not null;
if (!clientFrameworkAvailable && builder.Environment.IsDevelopment() && clientManifest is not null)
{
    var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        [WebHostDefaults.StaticWebAssetsKey] = clientManifest
    }).Build();
    StaticWebAssetsLoader.UseStaticWebAssets(builder.Environment, config);
    var provider = builder.Environment.WebRootFileProvider;
    clientFrameworkAvailable = provider.GetFileInfo("_framework/blazor.boot.json").Exists
        && provider.GetFileInfo("_framework/blazor.webassembly.js").Exists
        && provider.GetFileInfo("_framework/dotnet.js").Exists;
}

/* ------------------------------- پایگاه‌داده -------------------------------
   قاعده: پایگاه‌دادهٔ اصلی SQL Server است. اما اگر سورس را رویِ ماشینی اجرا
   کنید که SQL Server ندارد (یا سرور خاموش است)، برنامه دیگر با «بالا نیامدن»
   جریمه نمی‌شود: رویِ پایگاه‌دادهٔ نمایشیِ درون‌حافظه بالا می‌آید و صریح می‌گوید
   که داده موقتی است. با Database:Provider = sqlserver همان رفتارِ سختِ پیشین
   برمی‌گردد (برایِ تولید).                                                    */
var dbOptions = builder.Configuration.ReadDatabaseOptions();

/* فاز ۵ — سخت‌گیری تولید: با سکرتِ پیش‌فرض، دادهٔ نمایشی یا پرداختِ Mock در Production
   برنامه بالا نمی‌آید (ProductionHardening). در Development بی‌اثر است. */
ProductionHardening.Validate(builder.Configuration, builder.Environment, dbOptions);

var dbFailure = await Northwind.Data.DataRegistration.ResolveProviderAsync(
    dbOptions, builder.Environment.IsDevelopment());

if (dbFailure is not null)
{
    Console.Error.WriteLine(dbFailure);
    Environment.Exit(1);
}

if (dbOptions.UseSqlServer)
{
    if (dbOptions.Probe is { DatabaseCreated: true })
        Console.WriteLine($"▸ پایگاه‌دادهٔ «{dbOptions.Probe.Database}» وجود نداشت و رویِ {dbOptions.Probe.Server} ساخته شد.");

    Console.WriteLine($"▸ پایگاه‌داده: SQL Server — {dbOptions.Reason}");
}
else
{
    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine($"""
        ▸ پایگاه‌داده: حالتِ نمایشیِ درون‌حافظه — {dbOptions.Reason}
          چرا؟ SQL Server در دسترس نبود یا Provider=memory تنظیم شده است.
          یعنی: سایت کامل بالا می‌آید و با دادهٔ نمایشی پر می‌شود، ولی تغییرات با
          بستنِ برنامه پاک می‌شوند. برایِ دادهٔ ماندگار، SQL Server را روشن کنید
          (docker compose up -d) یا Database:Provider را روی sqlserver بگذارید.
        """);
    Console.ResetColor();
}

builder.Services.AddNorthwindData(builder.Configuration, dbOptions);
builder.Services.AddNorthwindApi(builder.Configuration);

/* --------------------------------- API ------------------------------------ */
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        o.JsonSerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        o.JsonSerializerOptions.DefaultIgnoreCondition =
            System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
    });

/* --------------------------- فشرده‌سازیِ پاسخ ---------------------------
   کتابخانهٔ دات‌نت برای اجرا در مرورگر چند مگابایت است و بدونِ فشرده‌سازی،
   بارِ اول بسیار سنگین می‌شود (اندازه‌گیری: ۷٫۶ مگابایت برای نخستین بار).
   با Brotli این حجم حدود یک‌چهارم می‌شود.                                  */
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
    // نوع‌هایِ پیش‌فرض شاملِ wasm و فونت نیست — باید دستی اضافه شوند
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
    {
        "application/wasm", "application/octet-stream",
        "font/woff2", "image/svg+xml", "application/json",
    });
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Optimal);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Optimal);

builder.Services.AddCors(o => o.AddPolicy("client", p =>
    p.AllowAnyHeader().AllowAnyMethod().AllowCredentials().SetIsOriginAllowed(_ => true)
     // کلاینت برایِ نمایشِ «کدِ پیگیری» و «زمانِ انتظار» به این هدرها نیاز دارد.
     .WithExposedHeaders("X-Trace-Id", "Retry-After")));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new() { Title = "نورث‌ویند — API", Version = "v1" });
});

/* ---------- سروِ فایل‌های کلاینت (تک‌مبدأ: رابط و API روی یک آدرس) ----------
   مسیرِ ریشهٔ فایل‌ها با متغیرِ استانداردِ ASPNETCORE_WEBROOT مشخص می‌شود
   (اسکریپتِ start-preview.sh آن را به خروجیِ انتشارِ کلاینت اشاره می‌دهد).
   نتیجه: رابط و API روی یک مبدأ هستند و نه به CORS نیاز است و نه به پروکسی.   */

var app = builder.Build();
app.Logger.LogInformation("ریشهٔ فایل‌های کلاینت: {Path}", builder.Environment.WebRootPath);

/* اگر کاربر فقط API را اجرا کرده و کلاینت هنوز بیلد نشده باشد، به‌جایِ صفحهٔ
   سفید، صریح در لاگ می‌گوییم چه کاری لازم است.                                  */
if (!clientFrameworkAvailable && clientWebRoot is not null)
    app.Logger.LogWarning(
        "خروجیِ بیلدِ کلاینت پیدا نشد — یک بار «dotnet build Client/Northwind.Client» " +
        "یا «run.cmd» / «run.sh» (یا start-windows.cmd) را اجرا کنید، وگرنه مرورگر فایل‌هایِ _framework را ۴۰۴ می‌گیرد.");
if (clientScopedCssRoot is null && clientWebRoot is not null)
    app.Logger.LogWarning(
        "باندلِ استایل‌های ایزوله‌شدهٔ کلاینت (Northwind.Client.styles.css) پیدا نشد — یک بار " +
        "«dotnet build Client/Northwind.Client» را اجرا کنید، وگرنه استایلِ کامپوننت‌ها بارگذاری نمی‌شود.");

/* ------------------ آماده‌سازیِ پایگاه‌داده + دادهٔ نمایشی ------------------ */
await app.Services.InitializeNorthwindDatabaseAsync();
using (var scope = app.Services.CreateScope())
{
    var apiDb = scope.ServiceProvider.GetRequiredService<NorthwindDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    if (dbOptions.SeedDemoData && !app.Environment.IsProduction())
        await DemoSeeder.SeedAsync(apiDb, hasher, app.Logger);
    else if (dbOptions.SeedDemoData)
        app.Logger.LogError("SeedDemoData در محیطِ تولید نادیده گرفته شد؛ دادهٔ نمایشی و حساب‌های نمونه هرگز در تولید ساخته نمی‌شوند.");

    /* فاز ۶ — اولین ادمینِ واقعی از متغیر محیطی (فقط اگر چنین کاربری نباشد)؛
       بدون متغیر بوت‌استرپ هیچ حسابی ساخته نمی‌شود و حساب موجود هرگز دست نمی‌خورد. */
    await InitialAdminBootstrap.EnsureAsync(apiDb, hasher, app.Configuration, app.Logger);

    /* فاز ۶ — اگر هنوز هیچ ادمینی نیست، در لاگ بگویید راهش چیست (صفحه ورود خودش فرم ساخت اولین مدیر را نشان می‌دهد). */
    if (!await apiDb.Users.AnyAsync(u => u.Role == Northwind.Data.Enums.Role.Admin))
        app.Logger.LogWarning("پایگاه‌داده هنوز هیچ ادمینی ندارد؛ از صفحهٔ ورود اولین حساب مدیر را بسازید (یا Auth__InitialAdminEmail/Password را در محیط ست کنید).");

    // مقادیر اولیه فقط برای فیلدهای خالی؛ تنظیمات ذخیره‌شده مدیر بازنویسی نمی‌شود.
    await Northwind.Api.Messaging.KavenegarSettingsBootstrap.EnsureAsync(apiDb, app.Configuration);

    /* الگوهایِ پیامک (دورِ ۴۱) — برایِ پایگاه‌دادهٔ موجود هم ساخته می‌شوند. */
    await Northwind.Core.Services.Messaging.SmsTemplatesSeeder.EnsureAsync(apiDb, app.Configuration);

    if (dbOptions.UseSqlServer)
    {
        app.Logger.LogInformation("API روی SQL Server آماده است — پایگاه‌دادهٔ {Database}",
            apiDb.Database.GetDbConnection().Database);
    }
    else
    {
        app.Logger.LogInformation("API در حالتِ نمایشی بالا آمد — پایگاه‌دادهٔ درون‌حافظه، {Count} محصولِ نمایشی",
            await apiDb.Products.CountAsync());
    }
}

/* ------------------- قاعدهٔ کشِ فایل‌هایِ _framework -------------------
   فقط فایل‌هایِ «اثرانگشت‌دار» را می‌توان برایِ همیشه کش کرد: نامشان با هر بیلد
   عوض می‌شود (مثلِ Northwind.Client.f6608lwfbc.wasm). فایل‌هایِ بی‌اثرانگشت —
   به‌ویژه blazor.boot.json و blazor.webassembly.js — اگر immutable کش شوند،
   پس از نخستین بیلدِ تازه مرورگر همان نسخهٔ کهنه را نگه می‌دارد، نامِ فایل‌هایِ
   حذف‌شده را می‌خواهد، ۴۰۴ می‌گیرد و صفحه تا ابد رویِ «در حال آماده‌سازی…»
   می‌مانَد — حتی با Ctrl+Shift+R. پس آن‌ها no-cache می‌شوند (فقط اعتبارسنجی). */
static bool IsFingerprintedAsset(string path)
{
    var name = Path.GetFileName(path);
    var parts = name.Split('.');
    if (parts.Length < 3) return false;               // dotnet.js و مانندِ آن
    var candidate = parts[^2];
    return candidate.Length == 10
        && candidate.All(char.IsAsciiLetterOrDigit)
        && candidate.Any(char.IsAsciiDigit);
}

static string CacheControlFor(string path)
{
    if (path.StartsWith("/_framework/", StringComparison.OrdinalIgnoreCase))
        return IsFingerprintedAsset(path)
            ? "public, max-age=31536000, immutable"
            : "no-cache";

    // Images and fonts may be replaced under the same name: use a short, revalidatable cache.
    if (new[] { ".woff2", ".woff", ".png", ".jpg", ".jpeg", ".webp", ".svg", ".ico" }
        .Any(ext => path.EndsWith(ext, StringComparison.OrdinalIgnoreCase)))
        return "public, max-age=86400";

    if (path.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        || (!path.StartsWith("/lib/", StringComparison.OrdinalIgnoreCase)
            && (path.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".js", StringComparison.OrdinalIgnoreCase))))
        return "no-cache";

    return "";
}

app.UseSwagger();
app.UseSwaggerUI(o => { o.SwaggerEndpoint("/swagger/v1/swagger.json", "فروغ آریا پارسیان API"); o.RoutePrefix = "swagger"; });

// خطاهایِ API را یکدست می‌کند و باید پیش از بقیه باشد.
app.UseMiddleware<ApiExceptionMiddleware>();

app.UseCors("client");
app.UseResponseCompression();     // باید پیش از سروِ فایل‌های ایستا باشد

// Allow crawlers to fetch private routes and see the directive, even without JavaScript.
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path;
    if (path.StartsWithSegments("/dashboard") || path.StartsWithSegments("/cart") ||
        path.StartsWithSegments("/checkout") || path.StartsWithSegments("/package-purchase") || path.StartsWithSegments("/login") ||
        path.StartsWithSegments("/register") || path.StartsWithSegments("/forgot-password"))
        ctx.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    await next();
});

// فریم‌ورکِ بیلدشدهٔ کلاینت (فقط در اجرایِ تک‌پروژه‌ای؛ در حالتِ انتشار ریشهٔ
// وب همین را دارد و این میان‌افزار لازم نیست).
if (clientFrameworkRoot is not null)
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(clientFrameworkRoot),
        RequestPath = "/_framework",
        // پسوندهایی مثلِ dll/pdb/dat در نقشهٔ نوعِ محتوایِ پیش‌فرض نیستند و
        // بدونِ این دو خط ۴۰۴ می‌گیرند — همان چیزی که باعث می‌شد موتورِ
        // بلیزر بالا نیاید («Failed to fetch … .pdb»).
        ServeUnknownFileTypes = true,
        DefaultContentType = "application/octet-stream",
        OnPrepareResponse = ctx =>
        {
            var path = ctx.Context.Request.Path.Value ?? "";
            var cc = CacheControlFor(path);
            if (cc.Length > 0) ctx.Context.Response.Headers.CacheControl = cc;
        }
    });
}

// A development manifest may map framework assets to obj rather than wwwroot.
// Unknown extensions (e.g. .pdb) must be served for Blazor, but only under
// /_framework; never enable unknown-file serving for the whole site.
if (clientFrameworkAvailable && clientFrameworkRoot is null)
{
    app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/_framework"), branch =>
        branch.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = builder.Environment.WebRootFileProvider,
            ServeUnknownFileTypes = true,
            DefaultContentType = "application/octet-stream",
            OnPrepareResponse = ctx =>
            {
                var cc = CacheControlFor(ctx.Context.Request.Path.Value ?? "");
                if (cc.Length > 0) ctx.Context.Response.Headers.CacheControl = cc;
            }
        }));
}

// باندلِ استایل‌هایِ ایزوله‌شدهٔ کلاینت (Northwind.Client.styles.css) هنگامِ اجرایِ تک‌پروژه‌ای:
// در dotnet build این فایل در obj/<Config>/net9.0/scopedcss/bundle ساخته می‌شود و در wwwroot نیست.
if (clientScopedCssRoot is not null)
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(clientScopedCssRoot),
        OnPrepareResponse = ctx =>
        {
            var path = ctx.Context.Request.Path.Value ?? "";
            var cc = CacheControlFor(path);
            if (cc.Length > 0) ctx.Context.Response.Headers.CacheControl = cc;
        }
    });
}
/* ------------------- سروِ فایل‌هایِ بارگذاری‌شده (/files) -------------------
   کاربر (مدیر) تصویر را از سیستمِ خودش انتخاب می‌کند، سرور آن را در
   wwwroot/files ذخیره می‌کند و همین میان‌افزار همان پوشه را رویِ نشانیِ
   /files سرو می‌کند. پس فایلِ تازه بلافاصله با /files/<نام> خوانده می‌شود،
   بدونِ نیاز به ری‌استارت. (پوشه در FileStorage ساخته می‌شود.)            */
var filesRoot = app.Services.GetRequiredService<IFileStorage>().RootPath;
Directory.CreateDirectory(filesRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(filesRoot),
    RequestPath = FileStorage.RequestPath,
    // تصویرها با نامِ یکتا ذخیره می‌شوند؛ پس کشِ بلندمدت امن است.
    OnPrepareResponse = ctx =>
        ctx.Context.Response.Headers.CacheControl = "public, max-age=604800"
});

app.UseDefaultFiles();

/* ------------------------- حافظهٔ مرورگر -------------------------
   فایل‌هایِ _framework اثرانگشت دارند (با هر تغییر، نامشان عوض می‌شود)،
   پس می‌توان آن‌ها را برای همیشه کش کرد: بارِ دوم تقریباً بی‌درنگ است.
   در مقابل، index.html و فایل‌هایِ داده باید هر بار بررسی شوند که اگر
   نسخهٔ تازه‌ای منتشر شد، کاربر همان را ببیند.                        */
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var path = ctx.Context.Request.Path.Value ?? "";
        var cc = CacheControlFor(path);
        if (cc.Length > 0) ctx.Context.Response.Headers.CacheControl = cc;
    }
});
app.UseAuthentication();

/* نگهبانِ نشست — کاربرِ توکن باید در پایگاه‌داده باشد. اگر نباشد (مثلاً
   پایگاه‌داده بازنشانی شده و توکنِ کهنه در مرورگر مانده)، پاسخ ۴۰۱ با کدِ
   session_expired می‌رود، نه استثنایِ «کاربر پیدا نشد». */
app.UseMiddleware<SessionGuardMiddleware>();

app.UseAuthorization();

/* اعلامِ خودکارِ تغییرِ داده برایِ صفحه‌هایِ باز (بدونِ حملِ داده).
   پس از احراز هویت/مجوز و پیش از پایانه‌ها. */
app.UseMiddleware<Northwind.Api.Realtime.RealtimeBroadcastMiddleware>();

app.MapControllers();

/* ------------------------------ بی‌درنگ -------------------------------
   هابِ اعلان پشتِ همان احراز هویتِ JWT است؛ توکن از کوئریِ access_token
   خوانده می‌شود (تنظیم در DependencyInjection). مسیر: /hubs/notify */
app.MapHub<Northwind.Api.Hubs.NotifyHub>("/hubs/notify");

/* نقطهٔ پایانیِ تشخیصی — فقط در محیطِ توسعه. برایِ آزمودنِ مسیرِ خطایِ
   پیش‌بینی‌نشده (۵۰۰) و اطمینان از این‌که هیچ استک‌تریسی به بیرون نمی‌رود. */
if (app.Environment.IsDevelopment())
{
    app.MapGet("/api/v1/_diag/boom", () => { throw new InvalidOperationException("خطایِ عمدیِ تشخیصی"); });
}

/* ------------------- آزمونِ خودکارِ مرورگر (/_selftest) -------------------
   وقتی صفحه رویِ «در حال آماده‌سازی…» می‌مانَد، باید بدانیم کدام حلقه شکسته است:
   فایل‌ها ۴۰۴ می‌شوند، کشِ کهنه است، یا موتورِ WASM اجرا نمی‌شود. این صفحه
   همان سنجش را داخلِ خودِ مرورگرِ کاربر انجام می‌دهد و گزارشِ قابلِ کپی می‌دهد. */
app.MapGet("/_selftest", () => Results.Content(SelfTestPage(), "text/html; charset=utf-8"));

/* ------------------------------- سئو: robots و sitemap -------------------------------
   خزشگرها باید بتوانند noindex مسیرهای خصوصی را ببینند؛ این مسیرها
   مسدود نمی‌شوند و نقشهٔ سایت از خودِ
   پایگاه‌داده ساخته می‌شود تا محصول/مقالهٔ تازه بی‌درنگ در آن بیاید. */
app.MapGet("/robots.txt", (HttpContext ctx) =>
{
    var baseUrl = PublicBaseUrl(ctx, app.Configuration);
    var body = $"""
        User-agent: *
        Allow: /
        Disallow: /api/
        Disallow: /files/
        Disallow: /swagger/
        Disallow: /hubs/
        Disallow: /_selftest

        Sitemap: {baseUrl}/sitemap.xml
        """;
    ctx.Response.Headers.CacheControl = "public, max-age=3600";
    return Results.Content(body, "text/plain; charset=utf-8");
});

app.MapGet("/sitemap.xml", async (HttpContext ctx) =>
{
    var baseUrl = PublicBaseUrl(ctx, app.Configuration);
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<NorthwindDbContext>();

    var products = await db.Products.AsNoTracking()
        .Where(p => p.IsActive && !string.IsNullOrWhiteSpace(p.Slug))
        .Select(p => new { p.Slug, p.UpdatedAt, p.CreatedAt })
        .ToListAsync(ctx.RequestAborted);
    var articles = await db.Articles.AsNoTracking()
        .Where(a => a.IsPublished && !string.IsNullOrWhiteSpace(a.Slug))
        .Select(a => new { a.Slug, a.PublishedAt, a.UpdatedAt })
        .ToListAsync(ctx.RequestAborted);

    var urls = new List<(string Loc, string? LastMod)>
    {
        ($"{baseUrl}/", null),
        ($"{baseUrl}/catalog", null),
        ($"{baseUrl}/systems", null),
        ($"{baseUrl}/solutions", null),
        ($"{baseUrl}/agencies", null),
        ($"{baseUrl}/support", null),
        ($"{baseUrl}/training", null),
        ($"{baseUrl}/about", null),
        ($"{baseUrl}/blog", null),
        ($"{baseUrl}/contact", null),
        ($"{baseUrl}/api-docs", null),
        ($"{baseUrl}/compare", null),
        ($"{baseUrl}/pricing", null),
        ($"{baseUrl}/legal/terms", null),
        ($"{baseUrl}/legal/privacy", null),
        ($"{baseUrl}/legal/refund", null),
        ($"{baseUrl}/legal/license", null),
    };
    urls.AddRange(products.Select(p =>
        new ValueTuple<string, string?>( $"{baseUrl}/products/{Uri.EscapeDataString(p.Slug)}", (p.UpdatedAt ?? p.CreatedAt).ToString("yyyy-MM-dd"))));
    urls.AddRange(articles.Select(a =>
        new ValueTuple<string, string?>( $"{baseUrl}/blog/{Uri.EscapeDataString(a.Slug)}", (a.UpdatedAt ?? a.PublishedAt).ToString("yyyy-MM-dd"))));

    var sb = new System.Text.StringBuilder();
    sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
    sb.AppendLine("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
    foreach (var (loc, lastMod) in urls)
    {
        sb.Append("  <url><loc>");
        sb.Append(System.Security.SecurityElement.Escape(loc));
        sb.Append("</loc>");
        if (!string.IsNullOrWhiteSpace(lastMod))
            sb.Append("<lastmod>").Append(lastMod).Append("</lastmod>");
        sb.AppendLine("</url>");
    }
    sb.AppendLine("</urlset>");

    ctx.Response.Headers.CacheControl = "public, max-age=3600";
    return Results.Content(sb.ToString(), "application/xml; charset=utf-8");
});

/* نشانیِ ناشناخته زیرِ /api باید ۴۰۴ با بدنهٔ JSON بدهد، نه صفحهٔ HTMLِ سایت.
   پیش‌تر «/api/v1/nope» صفحهٔ اصلی را با کدِ ۲۰۰ برمی‌گرداند و کلاینت فکر
   می‌کرد پاسخِ درستی گرفته است. */
app.MapFallback("/api/{**slug}", (HttpContext ctx) =>
    Results.Json(new Northwind.Core.Models.Common.ApiErrorViewModel
    {
        Code = "not_found",
        Message = "این نشانی در API وجود ندارد یا شناسهٔ آن معتبر نیست.",
        Status = StatusCodes.Status404NotFound,
        TraceId = ctx.TraceIdentifier
    }, statusCode: StatusCodes.Status404NotFound));

/* اگر خروجیِ بیلدِ کلاینت نباشد، index.html را نمی‌فرستیم: مرورگر صفحهٔ
   بارگذاری را نشان می‌داد و چون _framework وجود نداشت، تا ابد رویِ اسپینر
   می‌ماند. به‌جایش یک صفحهٔ فارسیِ روشن با کدِ ۵۰۳ و دستورِ دقیق می‌فرستیم. */
if (!clientFrameworkAvailable)
{
    app.MapFallback((HttpContext ctx) =>
    {
        ctx.Response.Headers.CacheControl = "no-store";
        return Results.Content(ClientNotBuiltPage(), "text/html; charset=utf-8",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    });
}
else
{
    /* فالبکِ SPA با ۴۰۴ واقعی: مسیرهای شناخته‌شدهٔ کلاینت index.html می‌گیرند،
       اما نشانی ناشناخته دیگر ۲۰۰ نمی‌دهد. نسخهٔ غیرمتعارفِ مسیر (حروف بزرگ
       یا خطِ انتهایی) هم با ۳۰۱ به شکلِ متعارف هدایت می‌شود تا محتوای
       تکراری ساخته نشود. */
    app.MapFallback(async (HttpContext ctx, NorthwindDbContext db) =>
    {
        var rawPath = ctx.Request.Path.Value ?? "/";
        var canonical = CanonicalClientPath(rawPath);
        if (canonical is not null && !string.Equals(canonical, rawPath, StringComparison.Ordinal))
            return Results.Redirect(canonical + ctx.Request.QueryString, permanent: true);

        if (IsKnownClientRoute(rawPath))
        {
            var segments = rawPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 2)
            {
                var slug = segments[1];
                var found = segments[0] switch
                {
                    "products" => await db.Products.AsNoTracking().AnyAsync(p => p.IsActive && p.Slug == slug, ctx.RequestAborted),
                    "blog" => await db.Articles.AsNoTracking().AnyAsync(a => a.IsPublished && a.Slug == slug, ctx.RequestAborted),
                    "legal" => slug is "terms" or "privacy" or "refund" or "license",
                    _ => true
                };
                if (!found)
                {
                    ctx.Response.Headers.CacheControl = "no-store";
                    return Results.Content(NotFoundPage(), "text/html; charset=utf-8", statusCode: StatusCodes.Status404NotFound);
                }
            }
            ctx.Response.Headers.CacheControl = "no-cache";
            return Results.File(Path.Combine(clientWebRoot!, "index.html"), "text/html; charset=utf-8");
        }

        ctx.Response.Headers.CacheControl = "no-store";
        return Results.Content(NotFoundPage(), "text/html; charset=utf-8", statusCode: StatusCodes.Status404NotFound);
    });
}

app.Run();

/* شکلِ متعارفِ مسیرِ کلاینت: بدونِ خطِ انتهایی و با حروفِ کوچک. اگر مسیر
   شناخته‌شده باشد ولی شکلش متعارف نباشد، null برنمی‌گردد تا ۳۰۱ بدهیم. */
// Set Seo:PublicBaseUrl to the public HTTPS origin when behind a reverse proxy.
static string PublicBaseUrl(HttpContext ctx, IConfiguration configuration)
{
    var configured = configuration["Seo:PublicBaseUrl"];
    if (!string.IsNullOrWhiteSpace(configured))
    {
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
            !string.IsNullOrEmpty(uri.UserInfo))
            throw new InvalidOperationException("Seo:PublicBaseUrl must be an HTTP(S) origin without a path.");
        return uri.GetLeftPart(UriPartial.Authority);
    }
    return $"{ctx.Request.Scheme}://{ctx.Request.Host}";
}

static string? CanonicalClientPath(string? rawPath)
{
    if (string.IsNullOrWhiteSpace(rawPath)) return "/";
    var path = rawPath.Trim();
    if (path.Length > 1) path = path.TrimEnd('/');
    path = path.ToLowerInvariant();
    return IsKnownClientRoute(path) ? path : null;
}

/* هر `@page` تازهٔ کلاینت باید همین‌جا هم ثبت شود؛ وگرنه این فهرست، صفحه را
   ناشناخته می‌داند و پیش از بالا آمدنِ Blazor، ۴۰۴ِ سرور را می‌فرستد. */
static bool IsKnownClientRoute(string? rawPath)
{
    if (string.IsNullOrWhiteSpace(rawPath)) return true;
    var path = rawPath.Trim();
    if (path.Length > 1) path = path.TrimEnd('/');
    path = path.ToLowerInvariant();
    if (path == "/") return true;

    var lastSegment = path.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
    if (lastSegment.Contains('.')) return false;

    var exact = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "/catalog", "/systems", "/solutions", "/agencies", "/support", "/training",
        "/training/request",
        "/about", "/blog", "/contact", "/api-docs", "/compare", "/pricing",
        "/cart", "/checkout", "/package-purchase", "/login", "/register", "/forgot-password",
        "/dashboard", "/dashboard/orders", "/dashboard/tickets", "/dashboard/installations", "/dashboard/category-capacities",
        "/dashboard/notifications", "/dashboard/my-testimonials", "/dashboard/profile",
        "/dashboard/downloads", "/dashboard/invoices", "/dashboard/training", "/dashboard/demo-requests",
        "/dashboard/admin", "/dashboard/admin/products", "/dashboard/admin/products/new",
        "/dashboard/admin/categories", "/dashboard/admin/customers", "/dashboard/admin/orders", "/dashboard/admin/category-capacities",
        "/dashboard/admin/discounts", "/dashboard/admin/campaigns", "/dashboard/admin/campaigns/report",
        "/dashboard/admin/testimonials", "/dashboard/admin/tickets", "/dashboard/admin/reviews",
        "/dashboard/admin/blog", "/dashboard/admin/demo-requests", "/dashboard/admin/installations",
        "/dashboard/admin/requests", "/dashboard/admin/requests/installations",
        "/dashboard/admin/requests/demo", "/dashboard/admin/requests/training",
        "/dashboard/admin/settings", "/dashboard/admin/settings/sms", "/dashboard/admin/settings/about", "/dashboard/admin/settings/agencies",
    };
    if (exact.Contains(path)) return true;

    var seg = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (seg.Length == 2 && seg[0] is "products" or "blog" or "legal" && seg[1].Length > 0) return true;
    if (seg.Length == 3 && seg[0] == "dashboard" && seg[1] == "tickets" && seg[2].Length > 0) return true;
    if (seg.Length == 4 && seg[0] == "dashboard" && seg[1] == "admin" && seg[2] == "products" && seg[3].Length > 0) return true;
    return false;
}

static string NotFoundPage() => """
<!DOCTYPE html>
<html lang="fa" dir="rtl">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>صفحه یافت نشد — فروغ آریا پارسیان</title>
  <style>
    body { margin: 0; min-height: 100vh; display: grid; place-content: center;
           font-family: Vazirmatn, Tahoma, system-ui, sans-serif; background: #F4F6FB; color: #0A1128; }
    .card { width: min(520px, calc(100vw - 32px)); background: #fff; border: 1px solid #E2E8F0;
            border-radius: 18px; padding: 28px; text-align: center; box-shadow: 0 18px 48px rgba(10,17,40,.10); }
    h1 { margin: 0 0 10px; font-size: 1.3rem; }
    p { margin: 0 0 18px; line-height: 2; color: #5B6B87; }
    a { display: inline-block; background: #4F46E5; color: #fff; text-decoration: none;
        padding: 10px 18px; border-radius: 10px; font-weight: 700; }
  </style>
</head>
<body>
  <div class="card">
    <h1>این صفحه وجود ندارد</h1>
    <p>آدرسی که وارد کرده‌اید پیدا نشد. شاید محصول تغییر نام داده باشد.</p>
    <a href="/">بازگشت به خانه</a>
  </div>
</body>
</html>
""";

static string SelfTestPage() => """
<!DOCTYPE html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>آزمونِ خودکارِ مرورگر — فروغ آریا پارسیان</title>
<style>
  :root { color-scheme: light; }
  body { margin: 0; padding: 24px 16px 48px; background: #F4F6FB; color: #0A1128;
         font-family: Vazirmatn, Tahoma, system-ui, sans-serif; }
  .wrap { max-width: 860px; margin: 0 auto; }
  h1 { font-size: 1.2rem; margin: 0 0 6px; }
  .sub { color: #5B6B87; font-size: .9rem; margin: 0 0 18px; line-height: 1.9; }
  .card { background: #fff; border: 1px solid #E2E8F0; border-radius: 16px; padding: 18px;
          box-shadow: 0 10px 30px rgba(10,17,40,.07); margin-bottom: 16px; }
  table { width: 100%; border-collapse: collapse; font-size: .9rem; }
  td { padding: 7px 6px; border-bottom: 1px solid #EEF1F6; vertical-align: top; }
  td:first-child { white-space: nowrap; width: 1%; }
  .ok { color: #047857; font-weight: 700; }
  .bad { color: #B91C1C; font-weight: 700; }
  .warn { color: #B45309; font-weight: 700; }
  code, pre { font-family: ui-monospace, Menlo, Consolas, monospace; direction: ltr;
              unicode-bidi: embed; font-size: .82rem; }
  pre { background: #0B1F3A; color: #E2E8F0; padding: 14px; border-radius: 12px;
        overflow: auto; max-height: 320px; white-space: pre-wrap; }
  button { appearance: none; cursor: pointer; font: inherit; font-weight: 600;
           padding: 9px 18px; border-radius: 999px; border: 1px solid transparent;
           background: #2563EB; color: #fff; margin-inline-end: 8px; }
  button.ghost { background: #fff; color: #0A1128; border-color: #D7DEEA; }
  .verdict { font-size: .95rem; line-height: 2; padding: 12px 14px; border-radius: 12px; }
  .verdict.ok { background: #ECFDF5; color: #065F46; font-weight: 500; }
  .verdict.bad { background: #FEF2F2; color: #991B1B; font-weight: 500; }
  .verdict.warn { background: #FFFBEB; color: #92400E; font-weight: 500; }
</style>
</head>
<body>
<div class="wrap">
  <h1>آزمونِ خودکارِ مرورگر</h1>
  <p class="sub">
    این صفحه همان کاری را می‌کند که مرورگر برایِ بالا آوردنِ برنامه می‌کند: خواندنِ
    <code>blazor.boot.json</code> و گرفتنِ فایل‌هایِ <code>_framework</code>. اگر همه‌چیز
    ✔ بود، سرور سالم است و تنها مشکل، کشِ کهنهٔ مرورگر است.
  </p>

  <div class="card"><div id="verdict" class="verdict warn">در حال سنجش…</div></div>

  <div class="card">
    <table id="rows"><tbody></tbody></table>
  </div>

  <div class="card">
    <pre id="report">در حال آماده‌سازیِ گزارش…</pre>
    <button id="copy">کپیِ گزارش</button>
    <button id="clear" class="ghost">پاک‌کردنِ کش و تلاشِ دوباره</button>
  </div>
</div>

<script>
(function () {
  var rows = document.querySelector('#rows tbody');
  var report = [];
  var failed = 0, warned = 0;

  function add(mark, label, detail) {
    var tr = document.createElement('tr');
    var m = mark === 'ok' ? '<span class="ok">✔</span>'
          : mark === 'bad' ? '<span class="bad">✖</span>'
          : '<span class="warn">•</span>';
    tr.innerHTML = '<td>' + m + '</td><td><b></b></td><td></td>';
    tr.children[1].querySelector('b').textContent = label;
    tr.children[2].textContent = detail || '';
    rows.appendChild(tr);
    report.push((mark === 'ok' ? 'OK   ' : mark === 'bad' ? 'FAIL ' : 'WARN ') + label + (detail ? ' — ' + detail : ''));
    if (mark === 'bad') failed++;
    if (mark === 'warn') warned++;
  }

  function head(url) {
    return fetch(url, { cache: 'no-store' });
  }

  async function run() {
    // ۱) توانِ مرورگر
    var wasm = typeof WebAssembly === 'object' && typeof WebAssembly.instantiate === 'function';
    add(wasm ? 'ok' : 'bad', 'پشتیبانیِ WebAssembly', wasm ? 'هست' : 'نیست — مرورگر قدیمی است یا WASM خاموش شده');
    add(typeof fetch === 'function' ? 'ok' : 'bad', 'fetch', typeof fetch === 'function' ? 'هست' : 'نیست');

    // ۲) خودِ فایلِ راه‌انداز
    var jsStatus = 0;
    try {
      var js = await head('_framework/blazor.webassembly.js');
      jsStatus = js.status;
      var jsType = (js.headers.get('content-type') || '').toLowerCase();
      var jsHtml = jsType.indexOf('text/html') === 0;
      add(js.ok && !jsHtml ? 'ok' : 'bad', 'blazor.webassembly.js',
          jsHtml ? 'به‌جایِ اسکریپت، HTML برگشت — کلاینت بیلد نشده است'
                 : 'کدِ ' + js.status + ' — نوعِ محتوا: ' + (jsType || '—'));
    } catch (e) { add('bad', 'blazor.webassembly.js', 'خطایِ شبکه: ' + e.message); }

    // ۳) فهرستِ منابع
    var boot = null, total = 0, resources = [];
    try {
      var r = await head('_framework/blazor.boot.json');
      add(r.ok ? 'ok' : 'bad', 'blazor.boot.json', 'کدِ ' + r.status +
          ' — Cache-Control: ' + (r.headers.get('cache-control') || '—'));
      if (r.ok) {
        boot = await r.json();
        var res = boot.resources || {};
        for (var group in res) {
          if (!res[group] || typeof res[group] !== 'object') continue;
          /* ساختارِ boot.json: resources.assembly = { "نامِ فایل": "sha256-..." } —
             کلید، نامِ فایل است و مقدار، هشِ یکپارچگی (نه نشانی). */
          for (var name in res[group]) resources.push({ group: group, file: name, hash: res[group][name] });
        }
        total = resources.length;
        add(total > 0 ? 'ok' : 'bad', 'منابعِ داخلِ boot.json', total + ' فایل');
      }
    } catch (e) { add('bad', 'blazor.boot.json', 'خطایِ شبکه/JSON: ' + e.message); }

    // ۴) نمونه‌گیری از اسمبلی‌ها و فایل‌هایِ زمانِ اجرا
    if (resources.length > 0) {
      var sample = resources.filter(function (x) { return x.group === 'assembly'; }).slice(0, 4)
        .concat(resources.filter(function (x) { return x.group === 'runtime' || x.group === 'js'; }).slice(0, 2));
      for (var i = 0; i < sample.length; i++) {
        var f = sample[i];
        try {
          var res2 = await head('_framework/' + f.file);
          var ctype = (res2.headers.get('content-type') || '').toLowerCase();
          /* نکتهٔ مهم: اگر فایل نباشد، MapFallback صفحهٔ index.html را با کدِ ۲۰۰
             برمی‌گرداند. پس «۲۰۰» به‌تنهایی ملاک نیست — نوعِ محتوا هم باید بخوانَد. */
          var htmlInstead = ctype.indexOf('text/html') === 0;
          add(res2.ok && !htmlInstead ? 'ok' : 'bad', f.file,
              htmlInstead ? 'به‌جایِ فایل، HTML برگشت (فایل نیست — کشِ کهنه یا بیلدِ ناقص)'
                          : 'کدِ ' + res2.status + ' — ' + ctype + ' — ' +
                            (res2.headers.get('content-length')
                              ? res2.headers.get('content-length') + ' بایت'
                              : 'فشرده (حجم در پاسخ نیست)'));
        } catch (e) { add('bad', f.file, 'خطا: ' + e.message); }
      }
    }

    // ۵) نتیجه
    var verdict = document.getElementById('verdict');
    if (failed === 0) {
      verdict.className = 'verdict ok';
      verdict.textContent = 'همه‌چیزِ سرور سالم است. اگر صفحه بالا نمی‌آید، کشِ مرورگر کهنه است: ' +
        'F12 → Application → Storage → Clear site data؛ یا همین سایت را با http://127.0.0.1:5182 باز کنید.';
    } else {
      verdict.className = 'verdict bad';
      verdict.textContent = 'سرور یا فایل‌هایِ بیلدِ کلاینت مشکل دارند — خطوطِ ✖ را ببینید. ' +
        'اگر بلافاصله پس از بیلدِ تازه این را می‌بینید، کشِ مرورگر را پاک کنید؛ ' +
        'اگر همچنان ۴۰۴ است، یک بار «dotnet build Client/Northwind.Client» را اجرا کنید.';
    }

    report.push('', 'URL: ' + location.href,
      'UA: ' + navigator.userAgent,
      'زمان: ' + new Date().toISOString());
    document.getElementById('report').textContent = report.join('\n');
  }

  document.getElementById('copy').addEventListener('click', function () {
    var text = document.getElementById('report').textContent;
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(function () {
        document.getElementById('copy').textContent = 'کپی شد ✔';
      });
    } else {
      var ta = document.createElement('textarea');
      ta.value = text; document.body.appendChild(ta); ta.select();
      document.execCommand('copy'); document.body.removeChild(ta);
      document.getElementById('copy').textContent = 'کپی شد ✔';
    }
  });

  document.getElementById('clear').addEventListener('click', function () {
    try {
      if (window.caches && caches.keys) caches.keys().then(function (ks) { ks.forEach(function (k) { caches.delete(k); }); });
      if (navigator.serviceWorker && navigator.serviceWorker.getRegistrations)
        navigator.serviceWorker.getRegistrations().then(function (rs) { rs.forEach(function (r) { r.unregister(); }); });
    } catch (e) { }
    setTimeout(function () { location.reload(); }, 300);
  });

  run().catch(function (e) {
    add('bad', 'اجرایِ آزمون', e.message);
    document.getElementById('report').textContent = report.join('\n');
  });
})();
</script>
</body>
</html>
""";

/* صفحهٔ «کلاینت بیلد نشده» — بدونِ وابستگی به هیچ فایلی، تا حتی وقتی
   wwwroot هم ناقص است خوانا باشد. */
static string ClientNotBuiltPage() => """
<!DOCTYPE html>
<html lang="fa" dir="rtl">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>کلاینت بیلد نشده است — فروغ آریا پارسیان</title>
  <style>
    :root { color-scheme: light; }
    body { margin: 0; min-height: 100vh; display: grid; place-content: center;
           font-family: Vazirmatn, Tahoma, system-ui, sans-serif; background: #F4F6FB; color: #0A1128; }
    .card { width: min(620px, calc(100vw - 32px)); background: #fff; border: 1px solid #E2E8F0;
            border-radius: 18px; padding: 28px; box-shadow: 0 18px 48px rgba(10,17,40,.10); }
    h1 { margin: 0 0 10px; font-size: 1.25rem; color: #B91C1C; }
    p  { margin: 0 0 14px; line-height: 2; font-size: .95rem; }
    li { line-height: 2.1; font-size: .92rem; }
    code { font-family: ui-monospace, Menlo, Consolas, monospace; direction: ltr; unicode-bidi: embed;
           background: #EEF1F6; padding: .12em .4em; border-radius: 6px; font-size: .85em; }
    .ok { color: #047857; font-weight: 600; }
  </style>
</head>
<body>
  <div class="card">
    <h1>فایل‌هایِ اجراییِ رابط پیدا نشد</h1>
    <p>
      سرور بالا آمده و API کار می‌کند، اما خروجیِ بیلدِ کلاینت (<code>_framework</code>) وجود ندارد؛
      به همین دلیل صفحه‌ای برایِ نمایش نیست. یک بار کلاینت را بیلد کنید:
    </p>
    <ul>
      <li>ویندوز: در ریشهٔ مخزن <code>run.cmd</code> را اجرا کنید.</li>
      <li>لینوکس/مک: <code>./run.sh</code></li>
      <li>یا دستی: <code>dotnet build Client/Northwind.Client</code> و بعد همین سرور را دوباره اجرا کنید.</li>
    </ul>
    <p class="ok">API سالم است: <code>/api/v1/settings</code> و <code>/swagger</code> همین حالا کار می‌کنند.</p>
  </div>
</body>
</html>
""";
