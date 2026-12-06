// چت‌باتِ پاسخ‌گویِ خودکار (دورِ ۷۲).
//
// سه لایهٔ تصمیم‌گیری، به همین ترتیب:
//   ۱. دانشِ داخلی — پرسش‌های پرتکرار (کلماتِ کلیدی + شباهتِ واژه‌ای)، محصولات
//      و قیمت‌های جاری، مقالاتِ وبلاگ، «دربارهٔ ما»، شماره‌های تماس و ساعتِ
//      پاسخ‌گویی. همه از پایگاه‌داده خوانده می‌شوند؛ هیچ دانشی در کد سخت نشده.
//   ۲. هوش مصنوعی — فقط اگر لایهٔ ۱ جواب نداد و مدیر کلید تنظیم کرده باشد.
//      پرامپت شاملِ همان دانش و تاریخچهٔ کوتاهِ گفت‌وگوست؛ پاسخِ نامعتبر یا
//      خطای شبکه هرگز پیامِ خام به کاربر نشان نمی‌دهد.
//   ۳. پاسخِ پیش‌فرض — با لینکِ تیکت و پیشنویسِ موضوع، تا کاربر دست‌خالی نماند.
//
// همهٔ پرسش‌ها در ChatConversations/ChatMessages ثبت می‌شوند تا صفحهٔ «گفت‌وگوهای
// چت‌بات» در پنلِ مدیر هم رشته را ببیند و هم پرسش‌های بی‌پاسخ را به دانش اضافه کند.

using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Northwind.Core.Models.Chat;
using Northwind.Core.Models.Common;
using Northwind.Core.Services.Common;
using Northwind.Data.Entities.Content;
using Northwind.Data.Entities.Support;
using Northwind.Data.Persistence;

namespace Northwind.Core.Services.Chat;

public interface IChatbotService
{
    /// <summary>پاسخ به یک پرسش؛ گفت‌وگو (اگر نبود) ساخته و هر دو پیام ثبت می‌شود.</summary>
    Task<ChatReplyViewModel> AskAsync(AskChatbotInput input, Guid? userId, string? userName, CancellationToken ct = default);

    Task<ChatbotSettingsViewModel> SettingsAsync(CancellationToken ct = default);
    Task<ChatbotSettingsViewModel> UpdateSettingsAsync(ChatbotSettingsInput input, CancellationToken ct = default);

    Task<PagedViewModel<ChatConversationViewModel>> ConversationsAsync(ListQuery query, bool? unansweredOnly, CancellationToken ct = default);
    Task<ChatConversationDetailViewModel> ConversationAsync(Guid id, CancellationToken ct = default);

    /// <summary>پرسشِ بی‌پاسخ را به پرسشِ پرتکرار تبدیل می‌کند تا دفعهٔ بعد جواب بگیرد.</summary>
    Task PromoteToFaqAsync(Guid messageId, PromoteFaqInput input, CancellationToken ct = default);
}

public sealed class PromoteFaqInput
{
    public string? Question { get; set; }
    public string? Answer { get; set; }
}

/* ========================================================================== */

public sealed class ChatbotService(
    NorthwindDbContext db,
    IHttpClientFactory httpFactory,
    IConfiguration config,
    ILogger<ChatbotService> logger) : IChatbotService
{
    public const string DefaultWelcome =
        "سلام! 👋 من دستیارِ هوشمندِ فروغ آریا پارسیان هستم. دربارهٔ ماژول‌ها، قیمت‌ها، " +
        "دموی رایگان یا خرید بپرسید؛ اگر پاسخی نبود، تیکتِ پشتیبانی برایتان باز می‌کنم.";

    private const string FallbackAnswer =
        "متأسفم، پاسخِ این پرسش را در دانشِ فعلیِ من پیدا نکردم. " +
        "می‌توانید از «مرکز پشتیبانی» یک تیکت باز کنید تا مهندسِ همان ماژول زیر ۴ ساعتِ کاری پاسخ دهد.";

    /* ------------------------- واژه‌هایِ پرسشیِ فارسی ------------------------- */
    // برایِ شباهتِ واژه‌ای جدا می‌شوند تا «قیمتِ فلان ماژول چنده؟» و
    // «فلان ماژول چند است؟» شبیه هم دیده شوند.
    private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "از", "به", "با", "در", "که", "را", "و", "یا", "برای", "این", "آن", "هم", "است", "هست",
        "می", "شود", "کرد", "چه", "چی", "چطور", "چگونه", "کجا", "چرا", "کی", "آیا", "لطفا",
        "لطفاً", "سلام", "ممنون", "مرسی", "ببخشید", "من", "ما", "شما", "تا", "بر", "روی", "کنید",
        "کنم", "کند", "بشود", "باشد", "هستند", "های", "هایی", "ها", "درباره", "مورد", "یک", "دو"
    };

    /// <summary>واژه‌هایی که سؤال را «پیگیری» می‌کنند و به‌تنهایی موضوع ندارند.</summary>
    private static readonly HashSet<string> FollowupWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "قیمت", "قیمتش", "قیمتشان", "هزینه", "چند", "چنده", "تومان", "بیشتر", "کامل", "ادامه",
        "توضیح", "بگو", "بگویید", "بیشترش", "یعنی", "منظور", "دیگه", "همین", "آن", "این", "و",
        "قیمتهای", "قیمت‌ها", "قیمتشان", "کدام", "کدوم", "دارد", "دارد؟", "است", "هست",
        "میدید", "می‌دهید", "دارید", "نصب", "کاربر", "کاربره", "چندکاربره", "تک‌کاربره", "سازمانی"
    };

    /* ================================ پرسش ================================ */

    public async Task<ChatReplyViewModel> AskAsync(AskChatbotInput input, Guid? userId, string? userName, CancellationToken ct = default)
    {
        var settings = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is { ChatbotEnabled: false })
            throw new BusinessRuleException("چت‌بات در حال حاضر غیرفعال است.", "chatbot_disabled");

        var question = input.Message.Trim();
        if (question.Length < 2)
            throw new BadRequestException("پرسش خیلی کوتاه است؛ کمی بیشتر توضیح دهید.", "question_too_short");

        var conversation = await ResolveConversationAsync(input.SessionKey, userId, userName, input.PageUrl, ct);
        var now = DateTime.UtcNow;

        /* تاریخچهٔ کوتاه پیش از ثبتِ پرسشِ تازه — برایِ مدل و برایِ حذفِ سؤالِ تکراری. */
        var history = await db.ChatMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversation.Id)
            .OrderByDescending(m => m.CreatedAt)
            .Take(6)
            .ToListAsync(ct);
        history.Reverse();

        var userMessage = new ChatMessage
        {
            ConversationId = conversation.Id,
            Role = "user",
            Body = input.Message.Trim(),
            CreatedAt = now
        };
        db.ChatMessages.Add(userMessage);
        conversation.UserMessageCount++;
        conversation.LastActivityAt = now;
        if (userId is not null && string.IsNullOrWhiteSpace(conversation.GuestName) && !string.IsNullOrWhiteSpace(userName))
            conversation.GuestName = userName;

        /* ------------------------- لایهٔ ۱: دانشِ داخلی ------------------------- */
        var knowledge = await BuildKnowledgeAsync(ct);
        var match = knowledge.Find(question, history);

        string answer, source;
        bool matched;
        string? linkUrl = null, linkLabel = null;

        if (match is { } found)
        {
            answer = found.Answer;
            source = found.Source;
            matched = true;
            linkUrl = found.LinkUrl;
            linkLabel = found.LinkLabel;
            match = found;
        }
        else if (settings is not null && !string.IsNullOrWhiteSpace(settings.ChatbotApiKey))
        {
            /* --------------------- لایهٔ ۲: هوش مصنوعی --------------------- */
            var recent = history.Where(m => m.Role is "user" or "bot").ToList();
            var ai = await AskAiAsync(settings, knowledge, recent, question, ct);
            if (ai is not null)
            {
                answer = ai;
                source = "ai";
                matched = true;
            }
            else
            {
                (answer, source, matched, linkUrl, linkLabel) = FallbackAnswerFor(question);
            }
        }
        else
        {
            /* --------------------- لایهٔ ۳: پاسخِ پیش‌فرض --------------------- */
            (answer, source, matched, linkUrl, linkLabel) = FallbackAnswerFor(question);
        }

        var botMessage = new ChatMessage
        {
            ConversationId = conversation.Id,
            Role = "bot",
            Body = answer,
            Source = source,
            LinkUrl = linkUrl,
            CreatedAt = DateTime.UtcNow
        };
        db.ChatMessages.Add(botMessage);

        if (!matched) conversation.UnansweredCount++;

        await db.SaveChangesAsync(ct);

        return new ChatReplyViewModel(
            conversation.Id, answer, source, matched, linkUrl, linkLabel,
            matched && match is { } m ? knowledge.SuggestionsFor(m) : FallbackSuggestions);
    }

    private static readonly string[] FallbackSuggestions = { "محصولات و قیمت‌ها", "دموی رایگان", "ثبت تیکت پشتیبانی" };

    /// <summary>وقتی لایهٔ ۱ و ۲ جواب ندارند — پاسخِ صادق + راهِ تیکت با موضوعِ پیش‌پر.</summary>
    private static (string Answer, string Source, bool Matched, string? LinkUrl, string? LinkLabel) FallbackAnswerFor(string question)
    {
        var subject = Uri.EscapeDataString(Truncate(question, 120));
        return (FallbackAnswer, "fallback", false, $"/dashboard/tickets?subject={subject}", "ثبت تیکت با همین موضوع");
    }

    private async Task<ChatConversation> ResolveConversationAsync(
        string? sessionKey, Guid? userId, string? userName, string? pageUrl, CancellationToken ct)
    {
        ChatConversation? conversation = null;

        if (userId is not null)
        {
            /* کاربرِ واردشده: آخرین گفت‌وگویِ او اگر در ۳۰ دقیقهٔ اخیر فعال بوده
               ادامه می‌یابد، وگرنه رشتهٔ تازه باز می‌شود — مثلِ رفتارِ تیکت‌ها. */
            var since = DateTime.UtcNow.AddMinutes(-30);
            conversation = await db.ChatConversations
                .Where(c => c.UserId == userId && c.LastActivityAt >= since)
                .OrderByDescending(c => c.LastActivityAt)
                .FirstOrDefaultAsync(ct);
        }

        if (conversation is null && !string.IsNullOrWhiteSpace(sessionKey))
        {
            var key = CleanSessionKey(sessionKey);
            conversation = await db.ChatConversations
                .Where(c => c.SessionKey == key && c.UserId == null)
                .OrderByDescending(c => c.LastActivityAt)
                .FirstOrDefaultAsync(ct);
        }

        if (conversation is null)
        {
            conversation = new ChatConversation
            {
                SessionKey = CleanSessionKey(sessionKey) ?? ("u-" + Guid.NewGuid().ToString("N")[..12]),
                UserId = userId,
                GuestName = userName,
                PageUrl = Truncate(pageUrl?.Trim(), 400),
                LastActivityAt = DateTime.UtcNow
            };
            db.ChatConversations.Add(conversation);
        }
        else if (conversation.UserId is null && userId is not null)
        {
            /* مهمان وارد شد — گفت‌وگویش را به حسابش وصل می‌کنیم تا در پنل یک‌جا دیده شود. */
            conversation.UserId = userId;
        }

        return conversation;
    }

    private static string? CleanSessionKey(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var clean = new string(raw.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray());
        return clean.Length is >= 8 and <= 64 ? clean : null;
    }

    /* =========================== دانشِ داخلی =========================== */

    private static readonly (string Keyword, string Intent)[] Intents =
    {
        ("تماس", "contact"), ("شماره", "contact"), ("تلفن", "contact"), ("ایمیل", "contact"),
        ("ساعت کاری", "hours"), ("ساعات کاری", "hours"), ("ساعت پاسخ", "hours"), ("پشتیبانی تلفنی", "hours"),
        ("خرید", "buy"), ("سفارش", "buy"), ("سبد", "buy"), ("پرداخت", "buy"), ("فاکتور", "buy"),
        ("دمو", "demo"), ("نسخه آزمایشی", "demo"), ("آزمایشی", "demo"), ("رایگان", "demo"),
        ("قیمت", "price"), ("هزینه", "price"), ("چند", "price"), ("چنده", "price"), ("تعرفه", "price"),
        ("فروش", "price"),
        ("لیسنس", "license"), ("لایسنس", "license"), ("اکتیو", "license"), ("فعالسازی", "license"),
        ("دانلود", "download"), ("نصب", "download"),
        ("آموزش", "training"), ("مدرک", "training"), ("دوره", "training"),
        ("ویژگی", "feature"), ("امکانات", "feature"), ("قابلیت", "feature"),
        ("درباره", "about"), ("شرکت", "about"), ("فروغ", "about"), ("آریا", "about"),
        ("نمایندگی", "agency"), ("شعبه", "agency"),
        ("گارانتی", "license"), ("پشتیبانی", "ticket"), ("تیکت", "ticket")
    };

    private static readonly string[] PriceWords = { "قیمت", "هزینه", "چند", "چنده", "تعرفه", "تومان" };

    private readonly record struct KnowledgeMatch(
        string Source, string Answer, string? LinkUrl, string? LinkLabel, string? ProductName = null);

    /// <summary>دانشِ کاملِ سایت — یک‌بار در هر پرسش از پایگاه‌داده خوانده می‌شود.</summary>
    private sealed class SiteKnowledge
    {
        public List<(string Question, string Answer, string Key)> Faqs { get; } = new();
        public List<(string Name, string Slug, string CategoryName, string Tagline, string Description,
                     decimal BasePrice, IReadOnlyList<(string Plan, decimal Price, int Seats)> Plans,
                     string Platform, int TrialDays, string Version)> Products { get; } = new();
        public List<(string Title, string Slug, string Excerpt)> Articles { get; } = new();
        public List<(string Question, string Answer)> SiteFaqs { get; } = new();
        public Dictionary<string, List<string>> CategoryProducts { get; } = new();

        public string SiteName { get; set; } = "فروغ آریا پارسیان";
        public string SupportPhone { get; set; } = "";
        public string SupportEmail { get; set; } = "";
        public string SalesEmail { get; set; } = "";
        public string OfficeAddress { get; set; } = "";
        public string SupportHours { get; set; } = "";
        public int TrialDays { get; set; } = 14;

        public KnowledgeMatch? Find(string question, IReadOnlyList<ChatMessage> history)
        {
            var tokens = Tokenize(question);
            var intent = DetectIntent(question);

            /* ---- ۰. سؤالِ مبهمِ پیگیری («قیمتش چند است؟») با موضوعِ پیامِ قبلی ----
                    معیار: بعد از حذفِ واژه‌های پرسشی/ضمیر، هیچ «موضوعِ» معناداری
                    نمانده باشد؛ وگرنه «قیمت چندکاربره» نباید به سؤالِ قبلی بچسبد. */
            var meaningful = tokens.Where(t => !FollowupWords.Contains(t)).ToHashSet();
            if (meaningful.Count == 0 && history.Count > 0)
            {
                var previousUser = history.LastOrDefault(m => m.Role == "user");
                if (previousUser is not null)
                {
                    var prevTokens = Tokenize(previousUser.Body);
                    tokens.UnionWith(prevTokens);
                    if (intent is null) intent = DetectIntent(previousUser.Body);
                }
            }

            /* ---- ۱. پرسشِ پرتکرار: بهترین شباهت ---- */
            (string Question, string Answer, double Score)? bestFaq = null;
            foreach (var faq in Faqs)
            {
                var score = Similarity(tokens, Tokenize(faq.Question));
                if (score > (bestFaq?.Score ?? 0)) bestFaq = (faq.Question, faq.Answer, score);
            }
            if (bestFaq is { Score: >= 0.55 })
                return new KnowledgeMatch("faq", bestFaq.Value.Answer, "/support", "مرکز پشتیبانی");

            /* ---- ۲. محصول مشخص (پیش از نیت‌های عمومی تا «قیمتِ فلان ماژول»
                    با پاسخِ عمومیِ «قیمت‌ها» قاطی نشود) ---- */
            var product = FindProduct(tokens);

            /* ---- ۳. نیت‌های سراسریِ سایت (تماس، ساعت کاری، دمو، …) ---- */
            if (product is null)
            {
                var globalIntent = GlobalIntent(intent, tokens);
                if (globalIntent is not null) return globalIntent;
            }

            if (product is not null)
            {
                var (name, slug, categoryName, tagline, description, basePrice, plans, platform, trial, version) = product.Value;

                var planWord = plans.FirstOrDefault(pl => question.Contains(pl.Plan, StringComparison.Ordinal));
                if (!string.IsNullOrEmpty(planWord.Plan) && (PriceWords.Any(w => question.Contains(w, StringComparison.Ordinal)) || question.Contains("کاربر", StringComparison.Ordinal)))
                {
                    return new KnowledgeMatch("product",
                        $"طرحِ «{planWord.Plan}» از «{name}» {Toman.Format(planWord.Price)} تومان است" +
                        (planWord.Seats > 1 ? $" (برایِ {FaDigits.Of(planWord.Seats)} کاربر)" : "") +
                        ". بقیهٔ طرح‌ها و مقایسه در صفحهٔ محصول است.",
                        $"/products/{slug}", "صفحهٔ محصول");
                }

                if (PriceWords.Any(w => question.Contains(w, StringComparison.Ordinal)))
                {
                    var sb = new StringBuilder();
                    sb.Append($"قیمتِ «{name}» از {Toman.Format(basePrice)} تومان شروع می‌شود");
                    if (plans.Count > 0)
                    {
                        sb.Append(". طرح‌ها: ");
                        sb.Append(string.Join("؛ ", plans.Select(p =>
                            $"{p.Plan} {Toman.Format(p.Price)} تومان" + (p.Seats > 1 ? $" ({FaDigits.Of(p.Seats)} کاربر)" : ""))));
                    }
                    sb.Append($". دموی رایگانِ {FaDigits.Of(trial)}‌روزه هم دارد.");
                    return new KnowledgeMatch("product", sb.ToString(), $"/products/{slug}", "صفحهٔ محصول");
                }

                var answer = $"«{name}» — {tagline} {Truncate(description, 220)} " +
                             $"سکو: {platform}؛ نسخهٔ {version}؛ دموی {FaDigits.Of(trial)}‌روزه. " +
                             $"قیمتِ پایه از {Toman.Format(basePrice)} تومان.";
                return new KnowledgeMatch("product", answer, $"/products/{slug}", "مشاهدهٔ صفحهٔ محصول");
            }

            /* ---- ۴. دسته («ماژول‌های حسابداری چه دارند؟») ---- */
            foreach (var (category, items) in CategoryProducts)
            {
                var catTokens = Tokenize(category);
                if (catTokens.Count > 0 && catTokens.All(t => tokens.Contains(t)))
                {
                    return new KnowledgeMatch("product",
                        $"در دستهٔ «{category}» این محصولات هست: {string.Join("، ", items)}. " +
                        "برایِ قیمت یا مقایسه بگویید کدام را می‌خواهید.",
                        "/catalog", "مشاهدهٔ فهرستِ محصولات");
                }
            }

            /* ---- ۵. نیتِ قیمت/خرید بدونِ محصولِ مشخص ---- */
            if (intent is "price" or "buy")
            {
                var cheapest = Products.OrderBy(p => p.BasePrice).FirstOrDefault();
                var answer = "قیمتِ هر ماژول رویِ صفحهٔ خودش و در فهرستِ محصولات روز است" +
                    (cheapest.Name is not null ? $"؛ ارزان‌ترین شروع از {Toman.Format(cheapest.BasePrice)} تومان («{cheapest.Name}»)" : "") +
                    $". مالیات بر ارزش افزوده جداگانه محاسبه می‌شود و دموی رایگانِ {FaDigits.Of(TrialDays)}‌روزه بدونِ کارتِ بانکی است.";
                return new KnowledgeMatch("settings", answer, "/catalog", "فهرست و قیمت‌ها");
            }

            /* ---- ۶. مقالهٔ وبلاگ ---- */
            (string Title, string Slug, string Excerpt, double Score)? bestArticle = null;
            foreach (var article in Articles)
            {
                var score = Similarity(tokens, Tokenize(article.Title + " " + article.Excerpt));
                if (score > (bestArticle?.Score ?? 0)) bestArticle = (article.Title, article.Slug, article.Excerpt, score);
            }
            if (bestArticle is { Score: >= 0.4 })
                return new KnowledgeMatch("article",
                    $"در وبلاگِ ما مقالهٔ «{bestArticle.Value.Title}» به این موضوع می‌پردازد: {Truncate(bestArticle.Value.Excerpt, 200)}",
                    $"/blog/{bestArticle.Value.Slug}", "خواندنِ مقاله");

            /* ---- ۷. نیت‌های کلی («آموزش چی دارید؟») ---- */
            if (intent is "training")
                return new KnowledgeMatch("settings",
                    "آکادمیِ فروغ آریا پارسیان دوره‌هایِ حضوری و آنلاین برایِ راه‌اندازی و استفادهٔ حرفه‌ای از ماژول‌ها برگزار می‌کند؛ ثبتِ درخواست از صفحهٔ آموزش انجام می‌شود.",
                    "/training", "صفحهٔ آموزش");

            if (intent is "about")
            {
                var about = $"ما {SiteName} هستیم؛ مجموعه‌ای از نرم‌افزارهایِ یکپارچهٔ حسابداری، فروش و تولید بر یک هستهٔ دادهٔ مشترک.";
                return new KnowledgeMatch("settings", about, "/about", "دربارهٔ ما");
            }

            if (intent is "ticket")
                return new KnowledgeMatch("settings",
                    "برایِ پشتیبانی می‌توانید تیکت باز کنید؛ پاسخِ اولیه زیر ۴ ساعتِ کاری از مهندسِ همان ماژول می‌آید.",
                    "/support", "مرکز پشتیبانی");

            if (bestFaq is { Score: >= 0.35 })
                return new KnowledgeMatch("faq", bestFaq.Value.Answer, "/support", "مرکز پشتیبانی");

            return null;
        }

        private KnowledgeMatch? GlobalIntent(string? intent, HashSet<string> tokens)
        {
            switch (intent)
            {
                case "contact":
                {
                    var parts = new List<string>();
                    if (!string.IsNullOrWhiteSpace(SupportPhone)) parts.Add($"تلفن: {SupportPhone}");
                    if (!string.IsNullOrWhiteSpace(SupportEmail)) parts.Add($"ایمیلِ پشتیبانی: {SupportEmail}");
                    if (!string.IsNullOrWhiteSpace(SalesEmail)) parts.Add($"ایمیلِ فروش: {SalesEmail}");
                    if (!string.IsNullOrWhiteSpace(OfficeAddress)) parts.Add($"نشانی: {OfficeAddress}");
                    if (parts.Count == 0) return new KnowledgeMatch("settings",
                        "برایِ ارتباط، صفحهٔ تماس با ما در دسترس است.", "/contact", "تماس با ما");
                    return new KnowledgeMatch("settings",
                        string.Join(" — ", parts) + ".", "/contact", "تماس با ما");
                }

                case "hours":
                    return new KnowledgeMatch("settings",
                        "ساعت‌هایِ پاسخ‌گویی: " + (string.IsNullOrWhiteSpace(SupportHours)
                            ? "شنبه تا چهارشنبه ۹ تا ۱۸؛ پنجشنبه ۹ تا ۱۳."
                            : SupportHours.Replace("\n", "؛ ")),
                        "/contact", "تماس با ما");

                case "demo":
                    return new KnowledgeMatch("settings",
                        $"نسخهٔ آزمایشی {FaDigits.Of(TrialDays)} روز است — تمامِ امکانات، بدونِ نیاز به کارتِ بانکی. " +
                        "می‌توانید دموی تلفنی هم درخواست کنید.",
                        "/contact?tab=demo", "درخواستِ دمو");

                case "license" when !tokens.Contains("خرید"):
                    return new KnowledgeMatch("settings",
                        "لایسنس به تعدادِ کاربرانِ طرح است؛ در تک‌کاربره یک سیستم و در چندکاربره پنج سیستم فعال می‌شود. " +
                        "کلیدِ لایسنس و وضعیتِ فعال‌سازی در بخشِ «لایسنس‌ها»یِ پنلِ حساب است.",
                        "/dashboard/licenses", "لایسنس‌هایِ من");

                case "download" when !tokens.Contains("قیمت"):
                    return new KnowledgeMatch("settings",
                        "پس از خرید، نسخهٔ قابلِ نصب از بخشِ «دانلودها»یِ پنلِ حساب در دسترس است. " +
                        "اگر نصب و راه‌اندازیِ میدانی می‌خواهید، تیمِ پشتیبانی با هماهنگی انجام می‌دهد.",
                        "/dashboard/downloads", "دانلودها");

                case "agency":
                    return new KnowledgeMatch("settings",
                        "فهرستِ نمایندگی‌ها با شهر، تلفن و خدماتِ هر دفتر در صفحهٔ «نمایندگی‌ها» است.",
                        "/agencies", "نمایندگی‌ها");

                case "buy" when tokens.Contains("چطور") || tokens.Contains("نحوه"):
                    return new KnowledgeMatch("settings",
                        "خرید سه قدم است: محصول را انتخاب و قابلیت‌ها (کاربر/شرکت/موبایل) را تنظیم کنید، به سبد بیفزایید و در تسویه‌حساب پرداخت کنید. " +
                        "فاکتورِ رسمی هم صادر می‌شود.",
                        "/cart", "سبدِ خرید");

                default:
                    return null;
            }
        }

        private (string Name, string Slug, string CategoryName, string Tagline, string Description,
                 decimal BasePrice, IReadOnlyList<(string Plan, decimal Price, int Seats)> Plans,
                 string Platform, int TrialDays, string Version)? FindProduct(HashSet<string> tokens)
        {
            (string Name, string Slug, string CategoryName, string Tagline, string Description,
             decimal BasePrice, IReadOnlyList<(string Plan, decimal Price, int Seats)> Plans,
             string Platform, int TrialDays, string Version)? best = null;
            var bestScore = 0.0;

            foreach (var product in Products)
            {
                var score = Containment(tokens, Tokenize(product.Name));
                if (score > bestScore)
                {
                    bestScore = score;
                    best = product;
                }
            }

            return bestScore >= 0.5 ? best : null;
        }

        public IReadOnlyList<string> SuggestionsFor(KnowledgeMatch match)
        {
            if (match.ProductName is not null)
                return new[] { "قیمتش چند است؟", "دمو دارد؟", "مشخصاتش چیست؟" };

            return match.Source switch
            {
                "product" => new[] { "ارزان‌ترین ماژول کدام است؟", "دموی رایگان", "نحوهٔ خرید" },
                "faq" => new[] { "قیمت‌ها", "دموی رایگان", "ثبت تیکت پشتیبانی" },
                "article" => new[] { "محصولات و قیمت‌ها", "دموی رایگان", "تماس با ما" },
                _ => Array.Empty<string>()
            };
        }

        /* ------------------------------ پرامپت ------------------------------ */

        /// <summary>خلاصهٔ دانش به‌صورتِ متن — برایِ پرامپتِ مدل، با سقفِ حجم.</summary>
        public string ToPromptContext(int maxChars = 6000)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"نامِ فروشگاه: {SiteName}");
            sb.AppendLine($"تلفنِ پشتیبانی: {SupportPhone} | ایمیلِ پشتیبانی: {SupportEmail} | ایمیلِ فروش: {SalesEmail}");
            sb.AppendLine($"نشانیِ دفتر: {OfficeAddress}");
            sb.AppendLine($"ساعتِ پاسخ‌گویی: {SupportHours.Replace("\n", "؛ ")}");
            sb.AppendLine($"دورهٔ آزمایشی: {TrialDays} روز");

            if (Faqs.Count > 0)
            {
                sb.AppendLine("پرسش‌های پرتکرار:");
                foreach (var f in Faqs.Take(30))
                    sb.AppendLine($"- {f.Question} => {f.Answer}");
            }

            if (Products.Count > 0)
            {
                sb.AppendLine("محصولات:");
                foreach (var p in Products.Take(30))
                {
                    var plans = p.Plans.Count > 0
                        ? "؛ طرح‌ها: " + string.Join("، ", p.Plans.Select(x => $"{x.Plan}={Toman.Format(x.Price)} تومان"))
                        : "";
                    sb.AppendLine($"- {p.Name} (دستهٔ {p.CategoryName}): {p.Tagline}. قیمتِ پایه {Toman.Format(p.BasePrice)} تومان{plans}. سکو: {p.Platform}. لینک: /products/{p.Slug}");
                }
            }

            if (Articles.Count > 0)
            {
                sb.AppendLine("مقالات:");
                foreach (var a in Articles.Take(15))
                    sb.AppendLine($"- {a.Title} (لینک: /blog/{a.Slug}): {Truncate(a.Excerpt, 120)}");
            }

            var text = sb.ToString();
            return text.Length <= maxChars ? text : text[..maxChars];
        }
    }

    private async Task<SiteKnowledge> BuildKnowledgeAsync(CancellationToken ct)
    {
        var k = new SiteKnowledge();

        var settings = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is not null)
        {
            k.SiteName = string.IsNullOrWhiteSpace(settings.SiteName) ? k.SiteName : settings.SiteName;
            k.SupportPhone = settings.SupportPhone;
            k.SupportEmail = settings.SupportEmail;
            k.SalesEmail = settings.SalesEmail;
            k.OfficeAddress = settings.OfficeAddress;
            k.SupportHours = settings.SupportHours;
            k.TrialDays = settings.TrialDays > 0 ? settings.TrialDays : 14;
        }

        k.SiteFaqs.Add(("ساعت پاسخ گویی", k.SupportHours));
        foreach (var faq in await db.Faqs.AsNoTracking().OrderBy(f => f.SortOrder).Take(100).ToListAsync(ct))
            k.Faqs.Add((faq.Question, faq.Answer, Slugify(faq.Question)));

        /* پرسش‌های پرتکرارِ پرکاربردِ ثابتِ سایت (اگر مدیر همین‌ها را ننوشته باشد،
           پاسخ‌هایِ دقیق‌تر از FAQِ خالی می‌دهیم). */
        AddIfMissing(k, "نسخهٔ آزمایشی چقدر است؟", $"نسخهٔ آزمایشی {FaDigits.Of(k.TrialDays)} روز است — تمامِ امکانات، بدونِ نیاز به کارتِ بانکی.");
        AddIfMissing(k, "فاکتور رسمی صادر می‌کنید؟", "بله، با اطلاعاتِ اقتصادی، کدِ ملی و فاکتورِ الکترونیکی.");
        AddIfMissing(k, "امکان نصب روی سرور خودمان هست؟", "در طرحِ سازمانی، استقرار رویِ سرورِ شما یا ابرِ خصوصی انجام می‌شود.");
        AddIfMissing(k, "امکان انتقال داده از اکسل هست؟", "بله. قالبِ ورودی را در اختیارتان می‌گذاریم و انتقال با تیمِ راه‌اندازی انجام می‌شود.");

        var products = await db.Products.AsNoTracking()
            .Where(p => p.IsActive)
            .Include(p => p.Category)
            .Include(p => p.Plans)
            .OrderByDescending(p => p.IsFeatured)
            .ThenBy(p => p.BasePriceToman)
            .Take(60)
            .ToListAsync(ct);

        foreach (var p in products)
        {
            var plans = p.Plans
                .OrderBy(x => x.PriceToman)
                .Select(x => (Plan: PlanName(x.Tier, x.Seats), x.PriceToman, x.Seats))
                .ToList();

            k.Products.Add((p.Name, p.Slug, p.Category?.Name ?? "عمومی", p.Tagline, p.Description,
                p.BasePriceToman, plans, p.Platform, p.TrialDays > 0 ? p.TrialDays : k.TrialDays, p.Version));

            var categoryName = p.Category?.Name ?? "عمومی";
            if (!k.CategoryProducts.TryGetValue(categoryName, out var list))
                k.CategoryProducts[categoryName] = list = new List<string>();
            list.Add(p.Name);
        }

        foreach (var article in await db.Articles.AsNoTracking()
            .Where(a => a.IsPublished).OrderByDescending(a => a.PublishedAt).Take(40).ToListAsync(ct))
            k.Articles.Add((article.Title, article.Slug, article.Excerpt));

        return k;
    }

    private static void AddIfMissing(SiteKnowledge k, string question, string answer)
    {
        var qTokens = Tokenize(question);
        if (k.Faqs.Any(f => Similarity(qTokens, Tokenize(f.Question)) >= 0.6)) return;
        k.Faqs.Add((question, answer, Slugify(question)));
    }

    private static string PlanName(Data.Enums.PlanTier tier, int seats) => tier switch
    {
        Data.Enums.PlanTier.SingleUser => "تک‌کاربره",
        Data.Enums.PlanTier.MultiUser => "چندکاربره",
        Data.Enums.PlanTier.Enterprise => "سازمانی",
        _ => seats > 1 ? $"{FaDigits.Of(seats)} کاربره" : "تک‌کاربره"
    };

    /* ============================ هوش مصنوعی ============================ */

    private async Task<string?> AskAiAsync(SiteSettings settings, SiteKnowledge knowledge,
        IReadOnlyList<ChatMessage> recent, string question, CancellationToken ct)
    {
        try
        {
            var baseUrl = string.IsNullOrWhiteSpace(settings.ChatbotBaseUrl)
                ? "https://api.openai.com/v1"
                : settings.ChatbotBaseUrl.Trim().TrimEnd('/');
            var model = string.IsNullOrWhiteSpace(settings.ChatbotModel) ? "gpt-4o-mini" : settings.ChatbotModel.Trim();

            var systemPrompt =
                "تو دستیارِ پشتیبانیِ فروشگاهِ آنلاینِ نرم‌افزار «" + knowledge.SiteName + "» هستی. " +
                "فقط بر اساسِ دانشِ زیر پاسخ بده و به فارسیِ روان، کوتاه (حداکثر ۴ جمله) و محترمانه بنویس. " +
                "اگر پاسخ در دانش نیست، صادقانه بگو که مطمئن نیستی و پیشنهادِ ثبتِ تیکت بده. " +
                "هرگز قیمت یا شرطی از خودت نساز. اگر لینکِ مرتبط هست، همان مسیر را بنویس.\n\n" +
                knowledge.ToPromptContext();

            var messages = new List<object> { new { role = "system", content = systemPrompt } };
            foreach (var m in recent.TakeLast(6))
                messages.Add(new { role = m.Role == "bot" ? "assistant" : "user", content = m.Body });
            messages.Add(new { role = "user", content = question });

            var request = new { model, messages, temperature = 0.3, max_tokens = 400 };

            var http = httpFactory.CreateClient("chatbot");
            http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", settings.ChatbotApiKey!.Trim());

            using var response = await http.PostAsJsonAsync($"{baseUrl}/chat/completions", request, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("چت‌بات: پاسخِ سرویسِ هوش مصنوعی {Status} بود.", (int)response.StatusCode);
                return null;
            }

            var payload = await response.Content.ReadFromJsonAsync<OpenAiChatResponse>(ct);
            var text = payload?.Choices?.FirstOrDefault()?.Message?.Content?.Trim();
            if (string.IsNullOrWhiteSpace(text)) return null;

            // سقفِ نمایش: پیام‌هایِ چت باید کوتاه بمانند، حتی اگر مدل زیاده‌گویی کرد.
            return text.Length > 1200 ? text[..1200] + "…" : text;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "چت‌بات: فراخوانیِ سرویسِ هوش مصنوعی شکست خورد.");
            return null;
        }
    }

    private sealed record OpenAiChatResponse(
        [property: JsonPropertyName("choices")] List<OpenAiChoice>? Choices);
    private sealed record OpenAiChoice([property: JsonPropertyName("message")] OpenAiMessage? Message);
    private sealed record OpenAiMessage([property: JsonPropertyName("content")] string? Content);

    /* ============================== تنظیمات ============================== */

    public async Task<ChatbotSettingsViewModel> SettingsAsync(CancellationToken ct = default)
    {
        var s = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (s is null)
            return new ChatbotSettingsViewModel(true, false, "", "", "gpt-4o-mini", "", null);

        return new ChatbotSettingsViewModel(
            s.ChatbotEnabled,
            !string.IsNullOrWhiteSpace(s.ChatbotApiKey),
            MaskKey(s.ChatbotApiKey),
            s.ChatbotBaseUrl ?? "",
            string.IsNullOrWhiteSpace(s.ChatbotModel) ? "gpt-4o-mini" : s.ChatbotModel,
            s.ChatbotWelcome ?? "",
            s.UpdatedAt);
    }

    public async Task<ChatbotSettingsViewModel> UpdateSettingsAsync(ChatbotSettingsInput input, CancellationToken ct = default)
    {
        var settings = await db.SiteSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new SiteSettings { Id = SiteSettings.SingletonId };
            db.SiteSettings.Add(settings);
        }

        settings.ChatbotEnabled = input.Enabled;

        // کلیدِ خالی = «دست نزن»؛ همان قاعدهٔ صفحهٔ پیامک. مقدارِ ماسک‌شده هم نمی‌نشیند.
        if (!string.IsNullOrWhiteSpace(input.ApiKey) && !input.ApiKey.Contains('•'))
            settings.ChatbotApiKey = input.ApiKey.Trim();

        settings.ChatbotBaseUrl = string.IsNullOrWhiteSpace(input.BaseUrl) ? null : input.BaseUrl.Trim().TrimEnd('/');
        settings.ChatbotModel = string.IsNullOrWhiteSpace(input.Model) ? "gpt-4o-mini" : input.Model.Trim();
        settings.ChatbotWelcome = string.IsNullOrWhiteSpace(input.Welcome) ? null : input.Welcome.Trim();
        settings.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return await SettingsAsync(ct);
    }

    private static string MaskKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        return key.Length <= 8 ? "••••••••" : $"{key[..4]}••••••••{key[^4..]}";
    }

    /* =========================== گفت‌وگوها (مدیر) =========================== */

    public async Task<PagedViewModel<ChatConversationViewModel>> ConversationsAsync(
        ListQuery query, bool? unansweredOnly, CancellationToken ct = default)
    {
        query.Normalize();
        var q = db.ChatConversations.AsNoTracking().Include(c => c.User).AsQueryable();

        if (unansweredOnly == true) q = q.Where(c => c.UnansweredCount > 0);
        if (query.Search is not null)
        {
            var s = query.Search;
            q = q.Where(c => (c.User != null && (c.User.FullName.Contains(s) || c.User.Email!.Contains(s)))
                          || (c.GuestName != null && c.GuestName.Contains(s)));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(c => c.LastActivityAt)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(c => new ChatConversationViewModel(c.Id, c.User != null ? c.User.FullName : null,
                c.GuestName, c.PageUrl, c.UserMessageCount, c.UnansweredCount, c.LastActivityAt, c.CreatedAt))
            .ToListAsync(ct);

        return new PagedViewModel<ChatConversationViewModel>(items,
            new PagedMetaViewModel(query.Page, query.PageSize, total, Math.Max(1, (int)Math.Ceiling(total / (double)query.PageSize))));
    }

    public async Task<ChatConversationDetailViewModel> ConversationAsync(Guid id, CancellationToken ct = default)
    {
        var c = await db.ChatConversations.AsNoTracking()
            .Include(x => x.User)
            .Include(x => x.Messages)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("گفت‌وگو", id);

        return new ChatConversationDetailViewModel(
            c.Id, c.User?.FullName, c.GuestName, c.PageUrl, c.CreatedAt,
            c.Messages.OrderBy(m => m.CreatedAt)
                .Select(m => new ChatMessageViewModel(m.Id, m.Role, m.Body, m.Source, m.LinkUrl, m.CreatedAt))
                .ToList());
    }

    public async Task PromoteToFaqAsync(Guid messageId, PromoteFaqInput input, CancellationToken ct = default)
    {
        var message = await db.ChatMessages.AsNoTracking().FirstOrDefaultAsync(m => m.Id == messageId, ct)
            ?? throw new NotFoundException("پیام", messageId);

        /* پرسشِ قبلیِ همان گفت‌وگو اگر این پیام بات است، متنِ سؤال همان قبلی است. */
        var question = !string.IsNullOrWhiteSpace(input.Question) ? input.Question.Trim() : null;
        if (question is null)
        {
            if (message.Role == "user") question = message.Body;
            else
            {
                var previous = await db.ChatMessages.AsNoTracking()
                    .Where(m => m.ConversationId == message.ConversationId && m.CreatedAt < message.CreatedAt && m.Role == "user")
                    .OrderByDescending(m => m.CreatedAt).FirstOrDefaultAsync(ct);
                question = previous?.Body ?? "پرسشِ کاربران";
            }
        }

        var answer = string.IsNullOrWhiteSpace(input.Answer) ? "به‌زودی پاسخِ کامل از سویِ پشتیبانی ثبت می‌شود." : input.Answer.Trim();
        var maxOrder = await db.Faqs.AnyAsync(ct) ? await db.Faqs.MaxAsync(f => f.SortOrder, ct) : 0;

        db.Faqs.Add(new Faq { Question = Truncate(question, 400), Answer = Truncate(answer, 4000), SortOrder = maxOrder + 1 });
        await db.SaveChangesAsync(ct);
    }

    /* ============================ ابزارِ متن ============================ */

    private static string? DetectIntent(string question)
    {
        foreach (var (keyword, intent) in Intents)
            if (question.Contains(keyword, StringComparison.Ordinal))
                return intent;
        return null;
    }

    private static HashSet<string> Tokenize(string text)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in Regex.Split(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+"))
        {
            if (raw.Length < 2 || Stopwords.Contains(raw)) continue;
            set.Add(raw);
        }
        return set;
    }

    /// <summary>نسبتِ واژه‌هایِ مشترک به واژه‌هایِ بزرگ‌ترِ دو مجموعه (۰ تا ۱).</summary>
    private static double Similarity(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        var overlap = a.Count(x => b.Contains(x));
        return overlap / (double)Math.Max(a.Count, b.Count);
    }

    /// <summary>چند درصد از واژه‌هایِ سؤالِ کاربر در نامِ محصول هست (نامِ کوتاه‌تر ملاک است).</summary>
    private static double Containment(HashSet<string> question, HashSet<string> name)
    {
        if (question.Count == 0 || name.Count == 0) return 0;
        var overlap = name.Count(x => question.Contains(x));
        return overlap / (double)name.Count;
    }

    private static string Slugify(string text)
    {
        var lowered = text.Trim().ToLowerInvariant();
        var sb = new StringBuilder();
        foreach (var ch in lowered)
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        var slug = sb.ToString().Trim('-');
        return slug.Length <= 120 ? slug : slug[..120].TrimEnd('-');
    }

    private static string Truncate(string? text, int max)
        => string.IsNullOrEmpty(text) ? "" : text.Length <= max ? text : text[..max].TrimEnd() + "…";
}
