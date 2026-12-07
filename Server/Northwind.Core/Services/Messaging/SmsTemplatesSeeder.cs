// ساختِ الگوهایِ شش‌گانهٔ پیامک در پایگاه‌داده — تکرارپذیر و بی‌خطر.
//
// چرا سیدرِ جدا؟ چون پایگاه‌دادهٔ موجود (که پیش‌تر ساخته شده) هم باید پس از این
// دور الگوها را داشته باشد، بدونِ نیاز به «دادهٔ نمایشیِ تازه». این متد در
// راه‌اندازیِ برنامه یک بار صدا زده می‌شود و اگر همهٔ کلیدها موجود باشند هیچ
// کاری نمی‌کند.

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Northwind.Data.Entities.Support;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Messaging;

public static class SmsTemplatesSeeder
{
    public static async Task EnsureAsync(NorthwindDbContext db, IConfiguration? configuration = null, CancellationToken ct = default)
    {
        var existing = await db.SmsTemplates.ToListAsync(ct);
        var changed = false;

        foreach (var def in SmsTemplateCatalog.All)
        {
            var configKey = def.Key switch
            {
                SmsTemplateCatalog.OrderCustomer => "OrderCreatedTemplate",
                SmsTemplateCatalog.OrderAdmin => "AdminReceivedTemplate",
                SmsTemplateCatalog.ConsultCustomer => "ConsultReceivedTemplate",
                SmsTemplateCatalog.DemoCustomer => "DemoReceivedTemplate",
                _ => null
            };
            var configuredName = configKey is null ? null : configuration?[$"KavenegarSms:{configKey}"];
            var patternName = string.IsNullOrWhiteSpace(configuredName) ? def.PatternName : configuredName.Trim();
            var row = existing.FirstOrDefault(t =>
                string.Equals(t.Key, def.Key, StringComparison.OrdinalIgnoreCase));

            if (row is null)
            {
                db.SmsTemplates.Add(new SmsTemplate
                {
                    Key = def.Key,
                    Title = def.Title,
                    Audience = def.Audience,
                    PatternCode = patternName,
                    Body = def.Body,
                    TokenHint = def.TokenHint,
                    // Only the four patterns supplied as approved are enabled for new installations.
                    IsActive = def.Key is SmsTemplateCatalog.OrderCustomer or SmsTemplateCatalog.OrderAdmin
                        or SmsTemplateCatalog.ConsultCustomer or SmsTemplateCatalog.DemoCustomer,
                    SortOrder = def.SortOrder
                });

                changed = true;
                continue;
            }

            /* نام و متنِ الگو از کاتالوگ می‌آید (دورِ ۴۱ — کاربر خواست الگوها در
               کد باشند). «فعال/غیرفعال» و بقیهٔ وضعیت‌ها در پنل می‌مانند و
               بازنویسی نمی‌شوند. فقط وقتی چیزی عوض شده ذخیره می‌کنیم. */
            if (row.PatternCode != patternName || row.Body != def.Body
                || row.Title != def.Title || row.Audience != def.Audience
                || row.TokenHint != def.TokenHint || row.SortOrder != def.SortOrder)
            {
                row.PatternCode = patternName;
                row.Body = def.Body;
                row.Title = def.Title;
                row.Audience = def.Audience;
                row.TokenHint = def.TokenHint;
                row.SortOrder = def.SortOrder;
                row.UpdatedAt = DateTime.UtcNow;
                changed = true;
            }
        }

        if (changed) await db.SaveChangesAsync(ct);
    }
}
