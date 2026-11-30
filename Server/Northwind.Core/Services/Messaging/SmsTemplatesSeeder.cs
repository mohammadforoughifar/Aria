// ساختِ الگوهایِ شش‌گانهٔ پیامک در پایگاه‌داده — تکرارپذیر و بی‌خطر.
//
// چرا سیدرِ جدا؟ چون پایگاه‌دادهٔ موجود (که پیش‌تر ساخته شده) هم باید پس از این
// دور الگوها را داشته باشد، بدونِ نیاز به «دادهٔ نمایشیِ تازه». این متد در
// راه‌اندازیِ برنامه یک بار صدا زده می‌شود و اگر همهٔ کلیدها موجود باشند هیچ
// کاری نمی‌کند.

using Microsoft.EntityFrameworkCore;
using Northwind.Data.Entities.Support;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Messaging;

public static class SmsTemplatesSeeder
{
    public static async Task EnsureAsync(NorthwindDbContext db, CancellationToken ct = default)
    {
        var existing = await db.SmsTemplates.Select(t => t.Key).ToListAsync(ct);
        var missing = SmsTemplateCatalog.All
            .Where(d => !existing.Contains(d.Key, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (missing.Count == 0) return;

        foreach (var def in missing)
        {
            db.SmsTemplates.Add(new SmsTemplate
            {
                Key = def.Key,
                Title = def.Title,
                Audience = def.Audience,
                PatternCode = "",
                Body = def.Body,
                TokenHint = def.TokenHint,
                IsActive = true,
                SortOrder = def.SortOrder
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
