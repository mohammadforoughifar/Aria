using Microsoft.EntityFrameworkCore;
using Northwind.Data.Entities.Content;
using Northwind.Data.Persistence;

namespace Northwind.Api.Messaging;

/// <summary>Initial values only: persistent administrator settings always take precedence.</summary>
public static class KavenegarSettingsBootstrap
{
    public static async Task EnsureAsync(NorthwindDbContext db, IConfiguration configuration,
        CancellationToken ct = default)
    {
        var settings = await db.SiteSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new SiteSettings { Id = SiteSettings.SingletonId };
            db.SiteSettings.Add(settings);
        }

        var changed = db.Entry(settings).State == EntityState.Added;
        var sender = configuration["KavenegarSms:Sender"]?.Trim();
        var key = configuration["KavenegarSms:ApiKey"]?.Trim();
        if (string.IsNullOrWhiteSpace(settings.SmsSenderNumber) && !string.IsNullOrWhiteSpace(sender))
        {
            settings.SmsSenderNumber = sender;
            changed = true;
        }
        if (string.IsNullOrWhiteSpace(settings.SmsApiKey) && !string.IsNullOrWhiteSpace(key))
        {
            settings.SmsApiKey = key;
            changed = true;
        }
        if (settings.SmsSdkSendEnabled is null)
        {
            settings.SmsSdkSendEnabled = configuration.GetValue("KavenegarSms:SdkSendEnabled", false);
            changed = true;
        }
        if (changed) await db.SaveChangesAsync(ct);
    }
}
