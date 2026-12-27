// قراردادِ دسترسی به داده.
// این مرحله: پیاده‌سازیِ Mock در حافظه (MockStoreApi).
// مرحلهٔ بعد: HttpStoreApi با همان امضا — فقط یک خط در Program.cs عوض می‌شود.

using Northwind.Client.Models;

using Northwind.Client.Contracts;

namespace Northwind.Client.Services;

public sealed record ProductQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 12;
    public string? Search { get; init; }
    public string? SortBy { get; init; } = "newest";   // newest|oldest|price-asc|price-desc|popular|rating|name
    public string? SortDir { get; init; } = "desc";
    public string? Category { get; init; }
    public string? Type { get; init; }
    public bool? Featured { get; init; }
    public bool IncludeInactive { get; init; }
}

public sealed record CheckoutInput(
    string SessionKey, string? DiscountCode, string PaymentMethod,
    string? CardName, string? CardNumber,
    string BillingName, string? BillingCompany, string BillingEmail, string? BillingCountry,
    string? VatId, string? Notes,
    // فاکتورِ رسمی: خریدِ حقوقی یا حقیقی. پیش‌فرض همان رفتارِ قبلی است.
    Northwind.Client.Contracts.AccountType AccountType = Northwind.Client.Contracts.AccountType.Individual,
    string? EconomicCode = null, string? NationalId = null, string? CompanyName = null, string? BillingMobile = null, decimal? ExpectedTotalToman = null, Guid RequestId = default);

public interface IStoreApi
{
    /// <summary>
    /// پیامِ فارسیِ آخرین خطایِ عملیات (از خودِ سرور). صفحه‌ها همین را نشان
    /// می‌دهند تا «رمز اشتباه است» و «سرور در دسترس نیست» قاطی نشوند.
    /// </summary>
    string? LastError { get; }

    /* ------------------------------ Settings ----------------------------- */
    Task<SiteSettingsDto> GetSettingsAsync();
    Task<SiteSettingsDto> UpdateSettingsAsync(SiteSettingsDto settings);

    /* ------------------------------ Catalog ------------------------------ */
    Task<Paged<ProductListItemDto>> GetProductsAsync(ProductQuery query);
    Task<ProductDetailDto?> GetProductBySlugAsync(string slug);
    Task<ProductDetailDto?> GetProductByIdAsync(string id);
    Task<IReadOnlyList<ProductDetailDto>> GetProductsByIdsAsync(IEnumerable<string> ids);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false);
    Task<CategoryDto> UpsertCategoryAsync(CategoryDto category);
    Task DeleteCategoryAsync(string id);
    /// <summary>
    /// تجربه‌هایِ منتشرشده. <paramref name="productId"/> تهی = تجربه‌هایِ عمومیِ
    /// صفحهٔ اصلی؛ با شناسهٔ محصول = تجربه‌هایِ همان محصول (پایینِ صفحهٔ محصول).
    /// </summary>
    Task<IReadOnlyList<TestimonialDto>> GetTestimonialsAsync(string? productId = null);

    /* تجربهٔ مشتری در پنلِ مدیر (متن، صدا، ویدیو) */
    Task<IReadOnlyList<TestimonialDto>> GetAdminTestimonialsAsync();
    Task<TestimonialDto> UpsertTestimonialAsync(TestimonialInput input);
    Task DeleteTestimonialAsync(string id);

    /// <summary>تأیید یا ردِ تجربهٔ ارسالیِ مشتری.</summary>
    Task<TestimonialDto> SetTestimonialStatusAsync(string id, TestimonialStatus status);

    /// <summary>«این تجربه در سکشنِ صفحهٔ اصلی دیده شود یا نه» — مستقل از تأیید.</summary>
    Task<TestimonialDto> SetTestimonialPublishedAsync(string id, bool isPublished);

    /// <summary>تجربه‌هایِ یک مشتری — در بخشِ «مشتریان و تجربه‌ها».</summary>
    Task<IReadOnlyList<TestimonialDto>> GetCustomerTestimonialsAsync(string customerId);

    /* تجربهٔ خودِ مشتری (پنلِ کاربر) */
    Task<IReadOnlyList<TestimonialDto>> GetMyTestimonialsAsync();
    Task<TestimonialDto> SubmitMyTestimonialAsync(CustomerTestimonialInput input);
    Task<TestimonialDto> UpdateMyTestimonialAsync(string id, CustomerTestimonialInput input);
    Task DeleteMyTestimonialAsync(string id);
    Task<IReadOnlyList<FaqDto>> GetFaqsAsync();

    /* ------------------------------- Cart -------------------------------- */
    Task<CartDto> GetCartAsync(string sessionKey, string? discountCode = null);
    Task<CartDto> AddToCartAsync(string sessionKey, string planId, int quantity = 1);

    /// <summary>قیمتِ انتخاب‌هایِ پیکربندی (تعداد کاربر، شرکتِ اضافه، نسخهٔ موبایل) — از سرور.</summary>
    Task<ModuleQuoteDto?> QuoteModulesAsync(IReadOnlyList<ModuleSelectionDto> items);

    /// <summary>افزودنِ ماژولِ پیکربندی‌شده به سبد.</summary>
    Task<CartDto> AddConfiguredToCartAsync(string sessionKey, ModuleSelectionDto selection, int quantity = 1);
    Task<CartDto> UpdateCartItemAsync(string sessionKey, string itemId, int quantity);

    /// <summary>
    /// ویرایشِ پیکربندیِ یک ردیفِ سبد (کاربر، شرکتِ اضافه، موبایل) — مثلِ
    /// صفحهٔ نرم‌افزارها. قیمت را سرور می‌سازد و سبدِ کامل برمی‌گردد.
    /// </summary>
    Task<CartDto> UpdateCartItemConfigurationAsync(string sessionKey, string itemId, ModuleSelectionDto selection);
    Task<CartDto> RemoveCartItemAsync(string sessionKey, string itemId);
    Task<CartDto> ApplyDiscountAsync(string sessionKey, string code);

    /* ------------------------------ Orders ------------------------------- */
    Task<Paged<OrderDto>> GetOrdersAsync(int page = 1, int pageSize = 10, string? status = null, string? search = null);
    Task<OrderDto?> GetOrderAsync(string id);
    Task<OrderDto> CheckoutAsync(CheckoutInput input);
    Task<OrderDto> UpdateOrderStatusAsync(string id, OrderStatus status);

    /// <summary>ثبتِ سفارشِ دستی از پنلِ مدیر (فروشِ تلفنی/حضوری/حواله).</summary>
    Task<OrderDto> CreateManualOrderAsync(ManualOrderDto input);

    /* ----------------------------- Invoices ------------------------------ */
    Task<Paged<InvoiceDto>> GetInvoicesAsync(int page = 1, int pageSize = 10);
    Task<InvoiceDto?> GetInvoiceAsync(string id);

    /* ----------------------------- Licenses ------------------------------ */
    Task<Paged<LicenseDto>> GetLicensesAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null);
    Task<LicenseDto> LicenseActionAsync(string id, string action, int? days = null, string? machineName = null);

    /* ----------------------------- Downloads ----------------------------- */
    /* ------------------- نصب و راه‌اندازی (به‌جایِ دانلود) ------------------- */

    /// <summary>ماژول‌هایِ خریداری‌شده که می‌توان برایشان درخواستِ نصب داد.</summary>
    Task<IReadOnlyList<InstallableProductDto>> GetInstallableProductsAsync();

    Task<IReadOnlyList<InstallationDto>> GetMyInstallationsAsync();

    Task<InstallationSummaryDto?> GetInstallationSummaryAsync();

    Task<InstallationDto> CreateInstallationAsync(CreateInstallationDto input);

    Task<Paged<CustomerDto>> SearchInstallationCustomersAsync(int page, string? search);
    Task<IReadOnlyList<InstallableProductDto>> GetCustomerInstallableProductsAsync(string customerId);
    Task<InstallationDto> CreateCustomerInstallationAsync(string customerId, CreateInstallationDto input);


    Task<InstallationDto> CancelInstallationAsync(string id);

    Task<Paged<InstallationDto>> GetInstallationsAsync(
        int page = 1, int pageSize = 20, InstallationStatus? status = null, InstallationMethod? method = null);

    Task<InstallationDto> UpdateInstallationAsync(string id, UpdateInstallationDto input);

    /* ------------------------- درخواستِ آموزش (دورِ ۶۴) ------------------------- */

    /// <summary>ثبتِ درخواستِ دوره — مهمان هم می‌تواند (بدونِ ورود).</summary>
    Task<TrainingRequestDto> CreateTrainingRequestAsync(CreateTrainingRequestDto input);

    /// <summary>درخواست‌هایِ آموزشِ خودم (یادداشتِ داخلی در آن‌ها نیست).</summary>
    Task<IReadOnlyList<TrainingRequestDto>> GetMyTrainingRequestsAsync();

    Task<TrainingSummaryDto?> GetTrainingSummaryAsync();

    Task<TrainingRequestDto> CancelTrainingRequestAsync(string id);

    Task<Paged<TrainingRequestDto>> GetTrainingRequestsAsync(
        int page = 1, int pageSize = 20, TrainingStatus? status = null, TrainingMode? mode = null, string? search = null);

    Task<TrainingRequestDto> UpdateTrainingRequestAsync(string id, UpdateTrainingRequestDto input);

    /* ------------------------------ Reviews ------------------------------ */
    Task<Paged<ReviewDto>> GetReviewsAsync(int page = 1, int pageSize = 10, string? productId = null, ReviewStatus? status = null);
    Task<ReviewDto> CreateReviewAsync(NewReviewInput input);
    Task<ReviewDto> ModerateReviewAsync(string id, ReviewStatus status);
    Task DeleteReviewAsync(string id);

    /* ------------------------------ Tickets ------------------------------ */
    Task<Paged<TicketDto>> GetTicketsAsync(int page = 1, int pageSize = 10, string? status = null, string? search = null);
    Task<TicketDetailDto?> GetTicketAsync(string id);
    Task<TicketDto> CreateTicketAsync(NewTicketInput input);
    /// <summary>پاسخ به تیکت؛ با <paramref name="status"/> = <c>Closed</c> همان پاسخ، تیکت را هم می‌بندد.</summary>
    Task<TicketDetailDto> AddTicketMessageAsync(string id, string body, TicketStatus? status = null);

    /// <summary>بستنِ تیکت بدونِ نوشتنِ پاسخ (صاحبِ تیکت یا مدیر).</summary>
    Task<TicketDetailDto> CloseTicketAsync(string id);

    /* ------------------------------- Auth -------------------------------- */
    /// <summary>ورود با ایمیل **یا** شمارهٔ موبایل؛ هر دو در یک فیلد Accepted (دورِ ۷۱).</summary>
    Task<UserDto?> LoginAsync(string identifier, string password);
    Task<UserDto?> RegisterAsync(string fullName, string email, string password, string? company, string? country);
    Task<UserDto> UpdateProfileAsync(string fullName, string? company, string? phone, string? country, string? email = null);
    Task<bool> ChangePasswordAsync(string current, string next);

    /// <summary>گذاشتنِ تصویرِ پروفایل (فایل به سرور می‌رود و نشانی‌اش ذخیره می‌شود).</summary>
    Task<UserDto> UpdateAvatarAsync(Stream content, string fileName, string contentType);

    /// <summary>حذفِ تصویرِ پروفایل؛ از این پس حروفِ اولِ نام نشان داده می‌شود.</summary>
    Task<UserDto> RemoveAvatarAsync();

    /* ----------------------------- Dashboard ----------------------------- */
    Task<AdminOverviewDto> GetAdminOverviewAsync();
    Task<CustomerOverviewDto> GetCustomerOverviewAsync();

    /// <summary>وضعیتِ پایگاه‌دادهٔ سرور (فقط برایِ پنلِ مدیر).</summary>
    Task<DatabaseStatusDto?> GetDatabaseStatusAsync();

    /* -------------------- Admin: فهرست‌هایِ سراسری (موج ۳) ---------------- */
    Task<Paged<OrderDto>> GetAdminOrdersAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null);
    Task<Paged<LicenseDto>> GetAdminLicensesAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null);
    Task<Paged<TicketDto>> GetAdminTicketsAsync(int page = 1, int pageSize = 12, string? status = null, string? search = null);
    Task<TicketDetailDto> UpdateAdminTicketStatusAsync(string id, TicketStatus status, string? reply = null);
    Task<Paged<ReviewDto>> GetAdminReviewsAsync(int page = 1, int pageSize = 10, ReviewStatus? status = null);

    /* -------------------------- Admin: customers ------------------------- */
    /// <summary>فهرستِ کاربران؛ <paramref name="role"/> = فقط مشتری یا فقط مدیر (تهی = همه).</summary>
    Task<Paged<CustomerDto>> GetCustomersAsync(
        int page = 1, int pageSize = 10, string? search = null, Role? role = null);
    /// <summary>جست‌وجوی صفحه‌بندی‌شده برای فرم تجربه؛ خطای دریافت پنهان نمی‌شود.</summary>
    Task<Paged<CustomerDto>> SearchStoryCustomersAsync(int page, string? search);
    Task<Paged<ProductListItemDto>> SearchStoryProductsAsync(int page, string? search);
    Task<CustomerDto> UpdateCustomerAsync(string id, string fullName, string? company, Role role, bool locked, string? phone = null);
    Task<CustomerDto> CreateCustomerAsync(NewCustomerInput input);

    /// <summary>گذاشتن/برداشتنِ تصویرِ پروفایلِ مشتری (مدیر).</summary>
    Task<CustomerDto> SetCustomerAvatarAsync(string id, string? avatarUrl, string? previousUrl = null);

    /* ------------------------ Admin: discounts --------------------------- */
    Task<IReadOnlyList<DiscountCodeDto>> GetDiscountCodesAsync();
    Task<DiscountCodeDto> UpsertDiscountAsync(DiscountCodeDto code);
    Task DeleteDiscountAsync(string id);

    /* ---------------------- Admin: تخفیف‌های مناسبتی ---------------------- */
    Task<IReadOnlyList<CampaignDto>> GetCampaignsAsync();
    Task<CampaignDto?> SaveCampaignAsync(CampaignInputDto input, string? id = null);
    Task DeleteCampaignAsync(string id);
    Task<CampaignDto?> SetCampaignActiveAsync(string id, bool active);

    /// <summary>کمپین‌هایِ فعالِ همین لحظه — برایِ نشان/نوارِ مناسبتی در ویترین.</summary>
    Task<IReadOnlyList<ActiveCampaignDto>> GetActiveCampaignsAsync();

    /// <summary>گزارشِ «هر کمپین چقدر فروخت» (فقط سفارش‌هایِ پرداخت‌شده).</summary>
    Task<CampaignReportDto?> GetCampaignReportAsync();

    /* ----------------------- پک‌هایِ سازمانی (ترکیب) ----------------------- */
    Task<BundleDto?> GetBundleAsync(string productId);
    Task<BundleDto?> SaveBundleAsync(string productId, string mode, IReadOnlyList<BundleModuleDto> items);

    /* --------------------- Admin: catalog mutations ---------------------- */
    Task<ProductDetailDto> UpsertProductAsync(ProductDetailDto product);
    Task FixAnnualPlanDurationAsync(string planId);
    Task DeleteProductAsync(string id);

    /* ------------------------------ پیامک (مدیر) ------------------------------ */
    Task<SmsSettingsDto> GetSmsSettingsAsync();
    Task<SmsSettingsDto> SaveSmsSettingsAsync(SmsSettingsDto settings);
    Task<IReadOnlyList<SmsTemplateDto>> GetSmsTemplatesAsync();
    Task<SmsTemplateDto> SaveSmsTemplateAsync(SmsTemplateDto template);
    Task<Paged<SmsLogDto>> GetSmsLogsAsync(int page = 1, int pageSize = 20, string? search = null);
    Task<SmsTestResultDto> SendTestSmsAsync(string phone, string? templateKey = null);

    /* ----------------------------- Notifications -------------------------- */
    Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync();
    Task MarkNotificationReadAsync(string id);

    /* --------------------------- Content forms --------------------------- */
    // وبلاگ (عمومی + مدیریت)
    Task<Paged<ArticleDto>> GetArticlesAsync(int page = 1, int pageSize = 9, bool publishedOnly = true);
    Task<ArticleDto?> GetArticleBySlugAsync(string slug);
    Task<ArticleDto> UpsertArticleAsync(ArticleInput input);
    Task DeleteArticleAsync(string id);

    // درخواست‌های دمو (مدیریت)
    Task<IReadOnlyList<DemoRequestDto>> GetMyDemoRequestsAsync();
    Task<IReadOnlyList<DemoRequestDto>> GetDemoRequestsAsync(string? status = null);
    Task UpdateDemoRequestStatusAsync(string id, DemoRequestStatus status);

    Task SubmitContactAsync(string name, string email, string? company, string topic, string message,
        string? phone = null);
    Task SubmitDemoRequestAsync(string? productId, string name, string email, string? company, string? companySize, string? message, string? topic = null, string? phone = null);

    /* ------------------------------ چت‌بات (دورِ ۷۲ ------------------------------ */

    /// <summary>پیامِ خوش‌آمدِ ویجت — سبک و بی‌نیاز به ورود.</summary>
    Task<(bool Enabled, string Welcome)> GetChatWelcomeAsync();

    /// <summary>پرسش به چت‌بات؛ <paramref name="sessionKey"/> برایِ مهمان لازم است.</summary>
    Task<ChatReplyDto> AskChatbotAsync(string message, string? sessionKey, string? pageUrl = null);

    Task<ChatbotSettingsDto> GetChatbotSettingsAsync();
    Task<ChatbotSettingsDto> SaveChatbotSettingsAsync(ChatbotSettingsDto settings);
    Task<Paged<ChatConversationDto>> GetChatConversationsAsync(int page = 1, int pageSize = 15, bool? unansweredOnly = null, string? search = null);
    Task<ChatConversationDetailDto?> GetChatConversationAsync(string id);

    /// <summary>پرسشِ بی‌پاسخ را به پرسشِ پرتکرار تبدیل می‌کند (مدیر).</summary>
    Task PromoteChatMessageAsync(string messageId, string? question = null, string? answer = null);
}
