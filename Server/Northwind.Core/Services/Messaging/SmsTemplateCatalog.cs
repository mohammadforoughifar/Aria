// کاتالوگِ الگوهایِ پیامک + متن‌هایِ پیش‌فرض (دورِ ۴۱).
//
// این‌جا «قرارداد» است: کلیدِ هر رویداد، متنِ فارسی، جای‌نگهدارها و معنیِ
// توکن‌هایِ کاوه‌نگار (token / token2 / token3). پنلِ مدیریت متن و کدِ الگو را
// عوض می‌کند، ولی کلیدها ثابت‌اند — کدِ سرویس‌ها به همین کلیدها وصل است.

namespace Northwind.Core.Services.Messaging;

/// <summary>یک تعریفِ الگو — سیدر از این‌ها ردیف می‌سازد.</summary>
public sealed record SmsTemplateDefinition(
    string Key, string Title, string Audience, string Body, string TokenHint, int SortOrder);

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

    public static readonly IReadOnlyList<SmsTemplateDefinition> All = new[]
    {
        new SmsTemplateDefinition(
            OrderCustomer,
            "ثبتِ سفارش — پیامکِ مشتری",
            "customer",
            "{نام} عزیز، سفارشِ {شماره} به مبلغِ {مبلغ} تومان ثبت شد. فاکتور در پنلِ شما آماده است. {فروشگاه}",
            "token = نام · token2 = شمارهٔ سفارش · token3 = مبلغ (تومان)",
            1),

        new SmsTemplateDefinition(
            OrderAdmin,
            "ثبتِ سفارش — پیامکِ مدیر",
            "admin",
            "سفارشِ تازه {شماره} به مبلغِ {مبلغ} تومان از {نام} ثبت شد. {فروشگاه}",
            "token = شمارهٔ سفارش · token2 = مبلغ (تومان) · token3 = نامِ مشتری",
            2),

        new SmsTemplateDefinition(
            ConsultCustomer,
            "درخواستِ مشاوره — پیامکِ مشتری",
            "customer",
            "{نام} عزیز، درخواستِ مشاورهٔ شما با موضوعِ «{موضوع}» ثبت شد؛ کارشناسانِ ما در ساعتِ کاری تماس می‌گیرند. {فروشگاه}",
            "token = نام · token2 = موضوع",
            3),

        new SmsTemplateDefinition(
            ConsultAdmin,
            "درخواستِ مشاوره — پیامکِ مدیر",
            "admin",
            "درخواستِ مشاورهٔ تازه: {نام} — {موبایل} — موضوع: {موضوع}",
            "token = نام · token2 = موبایل · token3 = موضوع",
            4),

        new SmsTemplateDefinition(
            DemoCustomer,
            "درخواستِ دمو — پیامکِ مشتری",
            "customer",
            "{نام} عزیز، درخواستِ دمویِ شما «{موضوع}» ثبت شد؛ برایِ هماهنگیِ زمان تماس می‌گیریم. {فروشگاه}",
            "token = نام · token2 = موضوع",
            5),

        new SmsTemplateDefinition(
            DemoAdmin,
            "درخواستِ دمو — پیامکِ مدیر",
            "admin",
            "درخواستِ دمویِ تازه: {نام} — {موبایل} — {موضوع}",
            "token = نام · token2 = موبایل · token3 = موضوع",
            6)
    };

    public static SmsTemplateDefinition? Find(string key) =>
        All.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>عنوانِ فارسیِ کلید — برایِ گزارشِ ارسال‌ها.</summary>
    public static string TitleOf(string key) =>
        Find(key)?.Title ?? (key == "test" ? "ارسالِ آزمایشی" : key);
}
