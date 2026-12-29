using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Northwind.Core.Services.Admin;
using Northwind.Core.Services.Chat;
using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Commerce;
using Northwind.Core.Services.Content;
using Northwind.Core.Services.Identity;
using Northwind.Core.Services.Messaging;
using Northwind.Core.Services.Payments;
using Northwind.Core.Services.Security;
using Northwind.Core.Services.Support;

namespace Northwind.Core;

public static class DependencyInjection
{
    /// <summary>
    /// ثبتِ لایهٔ هسته: سرویس‌هایِ کاری و ابزارهایِ امنیت.
    /// هیچ چیزی از ASP.NET MVC اینجا ثبت نمی‌شود؛ کنترلرها کارِ لایهٔ API است.
    /// </summary>
    public static IServiceCollection AddNorthwindCore(this IServiceCollection services, IConfiguration configuration)
    {
        /* ------------------------------ امنیت ------------------------------ */
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        services.AddSingleton(jwt);
        services.AddMemoryCache();
        services.AddSingleton<IAuthSecurityService, AuthSecurityService>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        /* ----------------------------- سرویس‌ها ----------------------------- */
        services.AddScoped<ICategoryService, CategoryService>();
        // قیمت‌گذاریِ ماژول با پیکربندیِ خریدار (کاربر، شرکت، اندروید/iOS)
        services.AddScoped<IModulePricingService, ModulePricingService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IOrderService, OrderService>();
        // درگاهِ زرین‌پال از کانفیگ ساخته می‌شود؛ بدونِ MerchantId تسویه ۵۰۳ می‌ماند.
        services.AddScoped<ZarinpalGatewayFactory>();
        services.AddScoped<ILicenseService, LicenseService>();
        services.AddScoped<IDownloadService, DownloadService>();
        // نصب و راه‌اندازی توسطِ پشتیبانی (جایِ دانلودِ مستقیم برایِ مشتری)
        services.AddScoped<IInstallationService, InstallationService>();
        services.AddScoped<ITrainingService, TrainingService>();
        services.AddScoped<IDiscountService, DiscountService>();
        // کمپین‌هایِ تخفیفِ مناسبتی (محصول / دسته / پک) + موتورِ محاسبهٔ تخفیف
        services.AddScoped<ICampaignService, CampaignService>();
        // ترکیبِ پک‌هایِ سازمانی (ماژول‌هایِ داخلِ پک + حالتِ تخفیف)
        services.AddScoped<ICampaignPricingService, CampaignPricingService>();
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IContentService, ContentService>();
        services.AddScoped<IContactService, ContactService>();

        /* پیامک — سرویس‌دهنده (ISmsSender) در لایهٔ API ثبت می‌شود. */
        services.AddScoped<ISmsService, SmsService>();

        /* چت‌بات — دانشِ داخلی + هوش مصنوعیِ اختیاری؛ کلید از پایگاه‌داده می‌آید. */
        services.AddScoped<IChatbotService, ChatbotService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<MobileRegistrationService>();
        services.AddScoped<AuthOtpDeliveryService>();
        services.AddScoped<IAdminService, AdminService>();

        return services;
    }
}
