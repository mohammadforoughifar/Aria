// کاتالوگِ الگوهایِ پیامک + متن‌هایِ پیش‌فرض (دورِ ۴۱).
//
// این‌جا «قرارداد» است: کلیدِ هر رویداد، نامِ الگو، متنِ فارسی و ترتیبِ متغیرها.
// صفحهٔ «ساختِ الگو» در پنلِ کاوه‌نگار پنج پارامتر می‌دهد (دکمه‌هایِ «افزودن
// پارامتر»): %token%، %token2%، %token3%، %token10%، %token20%. همان پنج نام
// در درخواستِ verify/lookup هم فرستاده می‌شوند، پس ترتیبِ این آرایه باید عیناً
// با ترتیبِ پارامترها در متنِ همان الگو یکی باشد.

namespace Northwind.Core.Services.Messaging;

/// <summary>یک تعریفِ الگو — سیدر از این‌ها ردیف می‌سازد.</summary>
public sealed record SmsTemplateDefinition(
    string Key,
    string Title,
    string Audience,
    /// <summary>نامِ الگو در پنلِ کاوه‌نگار — همین در <c>template=</c> می‌رود.</summary>
    string PatternName,
    string Body,
    /// <summary>
    /// ترتیبِ متغیرها به‌ترتیبِ کاوه‌نگار: خانهٔ ۰ = <c>token</c>، ۱ = <c>token2</c>،
    /// ۲ = <c>token3</c>، ۳ = <c>token10</c>، ۴ = <c>token20</c>.
    /// تغییرِ ترتیب یا کم/زیاد کردنِ متغیر = ویرایشِ همین آرایه.
    /// </summary>
    string[] TokenOrder,
    int SortOrder)
{
    /// <summary>راهنمایِ خوانا برایِ پنل: «token = نام · token2 = موضوع».</summary>
    public string TokenHint
    {
        get
        {
            var labels = TokenOrder.Select(LabelOf).ToArray();
            return string.Join(" · ", labels.Select((l, i) => $"{KavenegarTokens.At(i)} = {l}"));
        }
    }

    private static string LabelOf(string placeholder) => placeholder switch
    {
        SmsTemplateCatalog.Tokens.Name => "نام",
        SmsTemplateCatalog.Tokens.Reference => "شماره (سفارش/درخواست)",
        SmsTemplateCatalog.Tokens.Amount => "مبلغ (تومان)",
        SmsTemplateCatalog.Tokens.Phone => "موبایل",
        SmsTemplateCatalog.Tokens.Topic => "موضوع",
        SmsTemplateCatalog.Tokens.Store => "نامِ فروشگاه",
        _ => placeholder
    };
}

/// <summary>
/// نامِ پارامترهایِ کاوه‌نگار به‌ترتیبِ جایگاه (همان دکمه‌هایِ «افزودن پارامتر» در
/// پنل): token، token2، token3، token10، token20 — و شکلِ درون‌متنی‌شان با
/// درصد: %token%، %token2% … .
/// </summary>
public static class KavenegarTokens
{
    /// <summary>پنج نامِ مجاز، به ترتیبِ جایگاه.</summary>
    public static readonly IReadOnlyList<string> Names = new[] { "token", "token2", "token3", "token10", "token20" };

    /// <summary>همان نام‌ها با شکلِ درون‌متنی: <c>%token%</c>.</summary>
    public static string Placeholder(int index) => "%" + At(index) + "%";

    public static string At(int index) => index >= 0 && index < Names.Count ? Names[index] : Names[^1];

    /// <summary>سقفِ پارامترها در یک الگو (کاوه‌نگار بیشتر از این نمی‌پذیرد).</summary>
    public static int Max => Names.Count;
}

public static class SmsTemplateCatalog
{
    /// <summary>
    /// نامِ برند در انتهایِ هر متن. کاوه‌نگار در بازبینی می‌خواهد «نامِ سرویس/سیستم»
    /// در متنِ الگو **ثابت** ذکر شده باشد (نه به‌شکلِ پارامتر)، پس این‌جا ثابت است.
    /// </summary>
    public const string Brand = "فروغ آریا پارسیان";

    /* ---- کلیدها (ثابت؛ در کد استفاده می‌شوند) ---- */
    public const string OrderCustomer = "order-customer";
    public const string OrderAdmin = "order-admin";
    public const string ConsultCustomer = "consult-customer";
    public const string ConsultAdmin = "consult-admin";
    public const string DemoCustomer = "demo-customer";
    public const string DemoAdmin = "demo-admin";

    /// <summary>
    /// آموزش (دورِ ۶۴) دو الگو دارد: تأییدِ ثبت برایِ مشتری و خبرِ درخواست برایِ
    /// مدیر. نامِ الگو در پنلِ کاوه‌نگار باید کوتاه بماند (سقفِ ۳۰ نویسه).
    /// </summary>
    public const string TrainingCustomer = "training-customer";
    public const string TrainingAdmin = "training-admin";

    /// <summary>
    /// جای‌نگهدارهایِ داخلی — در متنِ ذخیره‌شده به شکلِ <c>{نام}</c> می‌آیند.
    /// اگر متنِ الگو را عیناً از پنلِ کاوه‌نگار کپی کنید، همان <c>%token%</c>ها هم
    /// پذیرفته و جای‌گذاری می‌شوند (برایِ ارسالِ متنی و گزارش).
    /// </summary>
    public static class Tokens
    {
        public const string Name = "{نام}";
        public const string Reference = "{شماره}";
        public const string Amount = "{مبلغ}";
        public const string Phone = "{موبایل}";
        public const string Topic = "{موضوع}";
        public const string Store = "{فروشگاه}";
    }

    /// <summary>
    /// نامِ الگوها همان‌طور که در پنلِ کاوه‌نگار ساخته می‌شوند. این‌جا **منبعِ
    /// حقیقت** است: هنگامِ راه‌اندازی، نام و متنِ هر الگو از همین کاتالوگ در
    /// پایگاه‌داده هم‌گام می‌شود و در <c>template=</c> درخواستِ کاوه‌نگار می‌نشیند.
    /// تغییرِ نام/متن = ویرایشِ همین شش خط (بدونِ دست‌زدن به پنل).
    /// </summary>
    public static class PatternNames
    {
        public const string OrderCustomer = "Order-Created";
        public const string OrderAdmin = "Admin-received";
        public const string ConsultCustomer = "Consult-Received";
        public const string ConsultAdmin = "consult-admin";
        public const string DemoCustomer = "Demo-Received";
        public const string DemoAdmin = "demo-admin";
        public const string TrainingCustomer = "training-received";
        public const string TrainingAdmin = "training-admin";
    }

    public static readonly IReadOnlyList<SmsTemplateDefinition> All = new[]
    {
        new SmsTemplateDefinition(
            OrderCustomer,
            "ثبتِ سفارش — پیامکِ مشتری",
            "customer",
            PatternNames.OrderCustomer,
            "%token% عزیز، سفارش %token2% ثبت شد.\n" + Brand,
            new[] { Tokens.Name, Tokens.Reference },
            1),

        new SmsTemplateDefinition(
            OrderAdmin,
            "ثبتِ سفارش — پیامکِ مدیر",
            "admin",
            PatternNames.OrderAdmin,
            "سفارش تازه %token% از %token2% به مبلغ %token3% تومان.\n" + Brand,
            new[] { Tokens.Reference, Tokens.Name, Tokens.Amount },
            2),

        new SmsTemplateDefinition(
            ConsultCustomer,
            "درخواستِ مشاوره — پیامکِ مشتری",
            "customer",
            PatternNames.ConsultCustomer,
            "%token% عزیز، درخواست مشاوره شما ثبت شد.\n" + Brand,
            new[] { Tokens.Name },
            3),

        new SmsTemplateDefinition(
            ConsultAdmin,
            "درخواستِ مشاوره — پیامکِ مدیر",
            "admin",
            PatternNames.ConsultAdmin,
            "مشاوره تازه: %token% %token2% موضوع %token3%. " + Brand,
            new[] { Tokens.Name, Tokens.Phone, Tokens.Topic },
            4),

        new SmsTemplateDefinition(
            DemoCustomer,
            "درخواستِ دمو — پیامکِ مشتری",
            "customer",
            PatternNames.DemoCustomer,
            "%token% عزیز، درخواست دمو شما ثبت شد.\n" + Brand,
            new[] { Tokens.Name },
            5),

        new SmsTemplateDefinition(
            DemoAdmin,
            "درخواستِ دمو — پیامکِ مدیر",
            "admin",
            PatternNames.DemoAdmin,
            "دموی تازه: %token% %token2% %token3%. " + Brand,
            new[] { Tokens.Name, Tokens.Phone, Tokens.Topic },
            6),

        new SmsTemplateDefinition(
            TrainingCustomer,
            "درخواستِ آموزش — پیامکِ مشتری",
            "customer",
            PatternNames.TrainingCustomer,
            "%token% عزیز، درخواست آموزش %token2% با کد %token3% ثبت شد. " + Brand,
            new[] { Tokens.Name, Tokens.Topic, Tokens.Reference },
            7),

        new SmsTemplateDefinition(
            TrainingAdmin,
            "درخواستِ آموزش — پیامکِ مدیر",
            "admin",
            PatternNames.TrainingAdmin,
            "آموزش تازه %token% از %token2% — موضوع %token3%. " + Brand,
            new[] { Tokens.Reference, Tokens.Name, Tokens.Topic },
            8)
    };

    public static SmsTemplateDefinition? Find(string key) =>
        All.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>عنوانِ فارسیِ کلید — برایِ گزارشِ ارسال‌ها.</summary>
    public static string TitleOf(string key) =>
        Find(key)?.Title ?? (key == "test" ? "ارسالِ آزمایشی" : key);
}
