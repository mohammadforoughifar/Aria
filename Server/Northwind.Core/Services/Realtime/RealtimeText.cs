// متن‌هایِ فارسیِ اعلان‌ها.
//
// چرا سرور؟ چون اعلان در پایگاه‌داده ذخیره می‌شود و باید بعداً — حتی وقتی
// کلاینت اصلاً باز نیست — خوانا باشد. متنِ وضعیت را کلاینت نمی‌سازد؛ سرور
// همان چیزی را می‌نویسد که در اعلان می‌مانَد.

using Northwind.Data.Enums;

namespace Northwind.Core.Services.Realtime;

public static class RealtimeText
{
    public static string Order(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "در انتظارِ پرداخت",
        OrderStatus.Paid => "پرداخت‌شده",
        OrderStatus.Processing => "در حالِ آماده‌سازی",
        OrderStatus.Completed => "تکمیل‌شده",
        OrderStatus.Refunded => "بازپرداخت‌شده",
        OrderStatus.Cancelled => "لغوشده",
        _ => "به‌روزشده"
    };

    public static string Ticket(TicketStatus status) => status switch
    {
        TicketStatus.Open => "باز",
        TicketStatus.InProgress => "در حالِ بررسی",
        TicketStatus.WaitingCustomer => "در انتظارِ پاسخِ شما",
        TicketStatus.Resolved => "حل‌شده",
        TicketStatus.Closed => "بسته",
        _ => "به‌روزشده"
    };

    public static string Installation(InstallationStatus status) => status switch
    {
        InstallationStatus.Pending => "در انتظارِ هماهنگی",
        InstallationStatus.Scheduled => "زمان‌بندی‌شده",
        InstallationStatus.InProgress => "در حالِ نصب",
        InstallationStatus.Completed => "انجام‌شده",
        InstallationStatus.Canceled => "لغوشده",
        _ => "به‌روزشده"
    };

    public static string Testimonial(TestimonialStatus status) => status switch
    {
        TestimonialStatus.Pending => "در انتظارِ بررسی",
        TestimonialStatus.Approved => "تأییدشده",
        TestimonialStatus.Rejected => "ردشده",
        _ => "به‌روزشده"
    };

    public static string Method(InstallationMethod method) => method switch
    {
        InstallationMethod.InPerson => "نصبِ حضوری",
        InstallationMethod.Online => "نصبِ آنلاین",
        _ => "درخواستِ نصب"
    };

    /// <summary>رنگِ اعلان بر پایهٔ وضعیت — همان چهار مقدارِ مجازِ ستونِ Kind.</summary>
    public static string Tone(OrderStatus status) => status switch
    {
        OrderStatus.Completed => "success",
        OrderStatus.Cancelled or OrderStatus.Refunded => "warning",
        _ => "info"
    };

    public static string Tone(TicketStatus status) => status switch
    {
        TicketStatus.Resolved or TicketStatus.Closed => "success",
        TicketStatus.WaitingCustomer => "warning",
        _ => "info"
    };

    public static string Tone(InstallationStatus status) => status switch
    {
        InstallationStatus.Completed => "success",
        InstallationStatus.Canceled => "danger",
        _ => "info"
    };

    public static string Tone(TestimonialStatus status) => status switch
    {
        TestimonialStatus.Approved => "success",
        TestimonialStatus.Rejected => "danger",
        _ => "info"
    };

    /* ------------------------- آموزش (دورِ ۶۴) ------------------------- */

    public static string Training(TrainingStatus status) => status switch
    {
        TrainingStatus.New => "در انتظارِ تماس",
        TrainingStatus.Contacted => "تماس گرفته شد",
        TrainingStatus.Scheduled => "زمان‌بندی‌شده",
        TrainingStatus.Completed => "برگزار شد",
        TrainingStatus.Canceled => "لغوشده",
        _ => "به‌روزشده"
    };

    public static string Tone(TrainingStatus status) => status switch
    {
        TrainingStatus.Completed => "success",
        TrainingStatus.Canceled => "danger",
        TrainingStatus.Scheduled => "success",
        _ => "info"
    };

    public static string Mode(TrainingMode mode) => mode switch
    {
        TrainingMode.Online => "آنلاینِ زنده",
        TrainingMode.InPerson => "حضوری در محل",
        TrainingMode.Recorded => "ویدیویِ ضبط‌شده",
        _ => "دوره"
    };

    public static string Level(TrainingLevel level) => level switch
    {
        TrainingLevel.Beginner => "مبتدی",
        TrainingLevel.Intermediate => "متوسط",
        TrainingLevel.Advanced => "پیشرفته",
        TrainingLevel.Manager => "مدیریتی",
        _ => "عمومی"
    };

    public static string Slot(TrainingTimeSlot slot) => slot switch
    {
        TrainingTimeSlot.Morning => "صبح (۹ تا ۱۲)",
        TrainingTimeSlot.Afternoon => "بعدازظهر (۱۳ تا ۱۶)",
        TrainingTimeSlot.Evening => "عصر (۱۷ تا ۲۰)",
        _ => "هر ساعت"
    };

    /// <summary>تاریخِ شمسی برایِ متنِ اعلان (بدونِ وابستگی به لایهٔ کلاینت).</summary>
    public static string Date(DateTime utc, string format = "yyyy/MM/dd")
    {
        var local = utc.Kind == DateTimeKind.Utc ? utc : DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        var pc = new System.Globalization.PersianCalendar();
        var t = local.AddMinutes(210); // Iran (+03:30)
        return $"{pc.GetYear(t):0000}/{pc.GetMonth(t):00}/{pc.GetDayOfMonth(t):00}";
    }
}
