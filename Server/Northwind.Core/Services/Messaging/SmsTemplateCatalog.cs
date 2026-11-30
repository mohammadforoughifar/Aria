// کاتالوگِ الگوهایِ پیامک + متن‌هایِ پیش‌فرض (دورِ ۴۱).
//
// این‌جا «قرارداد» است: کلیدِ هر رویداد، متنِ فارسی، جای‌نگهدارها و معنیِ
// توکن‌هایِ کاوه‌نگار (token / token2 / token3). پنلِ مدیریت متن و کدِ الگو را
// عوض می‌کند، ولی کلیدها ثابت‌اند — کدِ سرویس‌ها به همین کلیدها وصل است.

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
    /// ۲ = <c>token3</c>. تغییرِ ترتیب یا حذفِ یک متغیر = ویرایشِ همین آرایه.
    /// </summary>
    string[] TokenOrder,
    int SortOrder)
{
    /// <summary>راهنمایِ خوانا برایِ پنل: «token = نام · token2 = موضوع».</summary>
    public string TokenHint
    {
        get
        {
            var names = new[] { "token", "token2", "token3" };
            var labels = TokenOrder.Select(LabelOf).ToArray();
            return string.Join(" · ", labels.Select((l, i) => $"{names[i]} = {l}"));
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

public static class SmsTemplateCatalog
{
    /* ---- کلیدها (ثابت؛ در کد استفاده می‌شوند) ---- */
    public const string OrderCustomer = "order-customer";
    public const string OrderAdmin = "order-admin";
    public const string ConsultCustomer = "consult-customer";
    public const string ConsultAdmin = "consult-admin";
    public const string DemoCustomer = "demo-customer";
    public const string DemoAdmin = "demo-admin";

    /// <summary>
    /// جای‌نگهدارهایِ مشترک — در متن به شکلِ <c>{نام}</c> و مانندِ آن می‌آیند و
    /// هم برایِ ارسالِ متنی (جای‌گذاری) و هم برایِ توکن‌هایِ الگو استفاده می‌شوند.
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
        public const string OrderCustomer = "order-created";
        public const string OrderAdmin = "order-admin";
        public const string ConsultCustomer = "consult-received";
        public const string ConsultAdmin = "consult-admin";
        public const string DemoCustomer = "demo-received";
        public const string DemoAdmin = "demo-admin";
    }

    public static readonly IReadOnlyList<SmsTemplateDefinition> All = new[]
    {
        new SmsTemplateDefinition(
            OrderCustomer,
            "ثبتِ سفارش — پیامکِ مشتری",
            "customer",
            PatternNames.OrderCustomer,
            "{نام} عزیز، سفارشِ {شماره} به مبلغِ {مبلغ} تومان ثبت شد. فاکتور در پنلِ شما آماده است. {فروشگاه}",
            new[] { Tokens.Name, Tokens.Reference, Tokens.Amount },
            1),

        new SmsTemplateDefinition(
            OrderAdmin,
            "ثبتِ سفارش — پیامکِ مدیر",
            "admin",
            PatternNames.OrderAdmin,
            "سفارشِ تازه {شماره} به مبلغِ {مبلغ} تومان از {نام} ثبت شد. {فروشگاه}",
            new[] { Tokens.Reference, Tokens.Amount, Tokens.Name },
            2),

        new SmsTemplateDefinition(
            ConsultCustomer,
            "درخواستِ مشاوره — پیامکِ مشتری",
            "customer",
            PatternNames.ConsultCustomer,
            "{نام} عزیز، درخواستِ مشاورهٔ شما با موضوعِ «{موضوع}» ثبت شد؛ کارشناسانِ ما در ساعتِ کاری تماس می‌گیرند. {فروشگاه}",
            new[] { Tokens.Name, Tokens.Topic },
            3),

        new SmsTemplateDefinition(
            ConsultAdmin,
            "درخواستِ مشاوره — پیامکِ مدیر",
            "admin",
            PatternNames.ConsultAdmin,
            "درخواستِ مشاورهٔ تازه: {نام} — {موبایل} — موضوع: {موضوع}",
            new[] { Tokens.Name, Tokens.Phone, Tokens.Topic },
            4),

        new SmsTemplateDefinition(
            DemoCustomer,
            "درخواستِ دمو — پیامکِ مشتری",
            "customer",
            PatternNames.DemoCustomer,
            "{نام} عزیز، درخواستِ دمویِ شما «{موضوع}» ثبت شد؛ برایِ هماهنگیِ زمان تماس می‌گیریم. {فروشگاه}",
            new[] { Tokens.Name, Tokens.Topic },
            5),

        new SmsTemplateDefinition(
            DemoAdmin,
            "درخواستِ دمو — پیامکِ مدیر",
            "admin",
            PatternNames.DemoAdmin,
            "درخواستِ دمویِ تازه: {نام} — {موبایل} — {موضوع}",
            new[] { Tokens.Name, Tokens.Phone, Tokens.Topic },
            6)
    };

    public static SmsTemplateDefinition? Find(string key) =>
        All.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>عنوانِ فارسیِ کلید — برایِ گزارشِ ارسال‌ها.</summary>
    public static string TitleOf(string key) =>
        Find(key)?.Title ?? (key == "test" ? "ارسالِ آزمایشی" : key);
}
