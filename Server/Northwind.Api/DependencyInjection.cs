using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Northwind.Core;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Common;
using Northwind.Api.Storage;
using Northwind.Core.Services.Messaging;
using Northwind.Core.Services.Realtime;
using Northwind.Core.Services.Security;
using Northwind.Api.Realtime;
using Microsoft.Extensions.Logging;

namespace Northwind.Api;

public static class DependencyInjection
{
    /// <summary>
    /// ثبتِ لایهٔ API: احراز هویت، کنترلرها و شکلِ یکسانِ خطاها.
    /// منطقِ کاری از <see cref="Northwind.Core.DependencyInjection.AddNorthwindCore"/> می‌آید.
    /// </summary>
    public static IServiceCollection AddNorthwindApi(this IServiceCollection services, IConfiguration configuration)
    {
        /* ------------------------ منطقِ کاری (لایهٔ هسته) ------------------------ */
        services.AddNorthwindCore(configuration);

        /* ------------------------------ امنیتِ HTTP --------------------------- */
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.SigningKey,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                /* توکن برایِ اتصالِ بی‌درنگ (WebSocket/SSE) از کوئری می‌آید.
                   چرا؟ مرورگر برایِ WebSocket امکانِ گذاشتنِ هدرِ Authorization
                   نمی‌دهد. این پرش **فقط** برایِ مسیرِ /hubs است؛ بقیهٔ درخواست‌ها
                   همچنان باید هدرِ Bearer داشته باشند و نوشتنِ توکن در URL برایِ
                   API عادی راه باز نمی‌کند. */
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ctx =>
                    {
                        var token = ctx.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token)
                            && ctx.HttpContext.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
                        {
                            ctx.Token = token;
                        }
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization();

        /* --------------------------- بی‌درنگ (SignalR) --------------------------- */
        // یک هاب، یک پروتکل: JSON با کلیدهایِ camelCase تا نامِ فیلدها با همان
        // چیزی که بقیهٔ API می‌دهد یکی باشد.
        services.AddSignalR(o =>
        {
            // کلاینت هیچ پیامی نمی‌فرستد؛ سقفِ کوچک کافی و امن است.
            o.MaximumReceiveMessageSize = 32 * 1024;
            o.EnableDetailedErrors = false;
            o.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
            o.KeepAliveInterval = TimeSpan.FromSeconds(15);
        })
        .AddJsonProtocol(o => o.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);

        services.AddScoped<INotifyService, NotifyService>();

        /* ------------------------------- پیامک -------------------------------
           HttpClient با مهلتِ کوتاه: پیامک بخشی از جریانِ اصلی نیست و نباید
           پاسخِ کاربر را معطل کند. */
        services.AddHttpClient<ISmsSender, Messaging.KavenegarSmsSender>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("KavenegarSms:TimeoutSeconds", 20), 1, 120));
            c.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        }).RemoveAllLoggers(); // کاوه‌نگار کلید API را در مسیر URL می‌گیرد؛ URL نباید لاگ شود.

        /* چت‌بات — کلاینتِ سرویسِ هوش مصنوعیِ سازگار با OpenAI؛ مهلتِ کوتاه‌تر،
           چون پاسخِ چت نباید بیش از این منتظر بماند و در timeout به دانشِ
           داخلی/پیامِ پیش‌فرض برمی‌گردیم. */
        services.AddHttpClient("chatbot", c => c.Timeout = TimeSpan.FromSeconds(25));

        // نگهبانِ نشست نتیجهٔ بررسیِ وجودِ کاربر را کوتاه‌مدت کش می‌کند
        // تا هر درخواست یک پرس‌وجویِ اضافی به پایگاه‌داده نزند.
        services.AddMemoryCache();

        /* --------------------------- فایل‌هایِ بارگذاری‌شده --------------------------- */
        // پوشهٔ wwwroot/files پشتِ همین سرویس است؛ هم کنترلرِ بارگذاری و هم
        // میان‌افزارِ فایل‌هایِ ایستا از یک مسیر می‌خوانند.
        services.AddSingleton<IFileStorage, FileStorage>();

        /* ----------------------------- کنترلرها ----------------------------- */
        services.AddControllers()
            .AddApplicationPart(typeof(DependencyInjection).Assembly)
            .AddJsonOptions(o =>
            {
                o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                o.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
                o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
                // هم‌شکل با API قدیمی: enumها رویِ سیم رشته می‌شوند، نه عدد.
                o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });

        // اعتبارسنجیِ ورودی هم با همان شکلِ خطایِ یکسان برگردد.
        services.Configure<ApiBehaviorOptions>(options =>
        {
            // پیش‌فرضِ چارچوب، پاسخ‌هایِ ۴۰۰/۴۰۴/۴۱۵ و مانندِ آن را به
            // ProblemDetails انگلیسی تبدیل می‌کند؛ خاموشش می‌کنیم تا همهٔ
            // خطاها از یک مسیر (میان‌افزارِ خطا) با پیامِ فارسی بیرون بروند.
            options.SuppressMapClientErrors = true;

            options.InvalidModelStateResponseFactory = context =>
            {
                // کلیدهایِ «$» و «input» از خودِ JSON‌خوان می‌آیند و پیامشان
                // انگلیسی و فنی است؛ کاربر چیزی از آن‌ها نمی‌فهمد، پس جدا می‌شوند
                // و یک پیامِ فارسیِ روشن جایش می‌نشیند.
                var parserFailed = context.ModelState.Any(kv =>
                    kv.Key is "$" or "input" || kv.Key.Contains("$.", StringComparison.Ordinal));

                var errors = context.ModelState
                    .Where(kv => kv.Value?.Errors.Count > 0 && kv.Key is not ("$" or "input"))
                    .ToDictionary(
                        // کلیدهایِ JSON‌خوان به‌شکلِ «$.type» می‌آیند؛ همان نامِ
                        // فیلد برایِ کلاینت گویاتر است.
                        kv => JsonNamingPolicy.CamelCase.ConvertName(CleanKey(kv.Key)),
                        kv => kv.Value!.Errors
                            .Select(e => ErrorText.Persian(e.ErrorMessage))
                            .Where(m => m.Length > 0)
                            .Distinct()
                            .ToArray())
                    .Where(kv => kv.Value.Length > 0)
                    .ToDictionary(kv => kv.Key, kv => kv.Value);

                // این ۴۰۰ها پیش از کنترلر رخ می‌دهند و هیچ‌جا لاگ نمی‌شدند؛
                // یعنی کاربر کدِ رهگیری می‌داد و ما نمی‌دانستیم کدام فیلد رد
                // شده است. حالا مسیر، فیلدها و همان کدِ رهگیری در لاگ می‌آید.
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("Northwind.Api.Validation");
                logger.LogWarning(
                    "اعتبارسنجیِ درخواست رد شد [{Method} {Path}] — کدِ رهگیری: {TraceId} — فیلدها: {Fields}",
                    context.HttpContext.Request.Method,
                    context.HttpContext.Request.Path.Value,
                    context.HttpContext.TraceIdentifier,
                    string.Join(" | ", errors.Select(kv => $"{kv.Key}: {string.Join(", ", kv.Value)}")));

                if (parserFailed && errors.Count == 0)
                {
                    return new BadRequestObjectResult(new ApiErrorViewModel
                    {
                        Code = "invalid_json",
                        Message = "بدنهٔ درخواست JSON معتبر نیست.",
                        Status = StatusCodes.Status400BadRequest,
                        TraceId = context.HttpContext.TraceIdentifier
                    });
                }

                return new BadRequestObjectResult(new ApiErrorViewModel
                {
                    Code = "validation_failed",
                    Message = "برخی از فیلدها معتبر نیستند.",
                    Status = StatusCodes.Status400BadRequest,
                    Errors = errors,
                    TraceId = context.HttpContext.TraceIdentifier
                });
            };
        });

        return services;
    }

    /// <summary>«$.type» ← «type» و «$» ← «input».</summary>
    private static string CleanKey(string key)
    {
        if (key is "$" or "" ) return "input";
        var cleaned = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        return cleaned.Contains('.') ? cleaned[(cleaned.LastIndexOf('.') + 1)..] : cleaned;
    }
}
