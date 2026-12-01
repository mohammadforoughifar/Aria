// تقویمِ شمسی (جلالی) — تبدیل، تحلیلِ ورودی و کمک‌هایِ نمایش.
//
// چرا فایلِ جدا و بدونِ وابستگی به Blazor؟ تا در آزمون‌هایِ کنسولی هم همان
// کدی اجرا شود که در مرورگر اجرا می‌شود (هیچ نسخهٔ دوم و دستی‌ای وجود ندارد).
//
// مبنا: System.Globalization.PersianCalendar — همان تقویمِ رسمیِ .NET؛ سالِ
// کبیسه و طولِ ماه‌ها را خودش می‌داند، پس هیچ الگوریتمِ دستیِ خطاپذیر لازم نیست.
// مستقل از CultureInfo است، پس با InvariantGlobalization هم درست کار می‌کند.

using System.Globalization;

namespace Northwind.Client.Helpers;

public static class Jalali
{
    private static readonly PersianCalendar Pc = new();

    private static readonly string[] MonthNames =
    {
        "", "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
        "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
    };

    /// <summary>نامِ روزهایِ هفته به ترتیبِ تقویمِ ایرانی — شنبه ستونِ اول است.</summary>
    private static readonly string[] WeekDayShort = { "ش", "ی", "د", "س", "چ", "پ", "ج" };

    public static string MonthName(int month) => month is >= 1 and <= 12 ? MonthNames[month] : "";

    public static IReadOnlyList<string> WeekDays => WeekDayShort;

    /* ------------------------------ تبدیل ------------------------------ */

    public static (int Year, int Month, int Day) ToJalali(DateTime value)
        => (Pc.GetYear(value), Pc.GetMonth(value), Pc.GetDayOfMonth(value));

    public static (int Hour, int Minute) TimeOf(DateTime value) => (value.Hour, value.Minute);

    /// <summary>تاریخِ شمسی ← میلادی. ساعت و دقیقه اختیاری‌اند و پیش‌فرض صفر است.</summary>
    public static DateTime ToGregorian(int year, int month, int day, int hour = 0, int minute = 0)
    {
        if (year is < 1200 or > 1700) throw new ArgumentOutOfRangeException(nameof(year));
        if (month is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(month));

        var maxDay = DaysInMonth(year, month);
        if (day < 1 || day > maxDay) day = maxDay;

        var dt = Pc.ToDateTime(year, month, day,
            Math.Clamp(hour, 0, 23), Math.Clamp(minute, 0, 59), 0, 0);

        return DateTime.SpecifyKind(dt, DateTimeKind.Unspecified);
    }

    public static int DaysInMonth(int year, int month)
        => month is >= 1 and <= 12 ? Pc.GetDaysInMonth(year, month) : 0;

    public static int DaysInMonth(DateTime value)
        => Pc.GetDaysInMonth(Pc.GetYear(value), Pc.GetMonth(value));

    /// <summary>روزِ نخستِ ماه در ستون‌بندیِ ایرانی (شنبه = ۰ … جمعه = ۶).</summary>
    public static int FirstWeekdayOffset(int year, int month)
        => ((int)ToGregorian(year, month, 1).DayOfWeek + 1) % 7;

    /// <summary>جمعه؟ (برایِ رنگِ تعطیلی در تقویم)</summary>
    public static bool IsFriday(DateTime value) => value.DayOfWeek == DayOfWeek.Friday;

    /* ------------------------------ نمایش ------------------------------ */

    /// <summary>«۱۴۰۴/۰۹/۱۰» — کوتاه و قابلِ ویرایش.</summary>
    public static string Format(DateTime? value)
    {
        if (value is null) return "";
        var (y, m, d) = ToJalali(value.Value);
        return Fa.DigitsOf($"{y:0000}/{m:00}/{d:00}");
    }

    /// <summary>«۱۰ آذر ۱۴۰۴»</summary>
    public static string FormatLong(DateTime? value)
    {
        if (value is null) return "—";
        var (y, m, d) = ToJalali(value.Value);
        return $"{Fa.Num(d)} {MonthName(m)} {Fa.DigitsOf(y.ToString(CultureInfo.InvariantCulture))}";
    }

    /// <summary>«۱۰ آذر ۱۴۰۴، ساعت ۱۸:۳۰»</summary>
    public static string FormatLongWithTime(DateTime? value)
    {
        if (value is null) return "—";
        var text = FormatLong(value);
        var (h, min) = TimeOf(value.Value);
        return $"{text}، ساعت {Fa.DigitsOf($"{h:00}:{min:00}")}";
    }

    /* ------------------------------ تحلیل ------------------------------ */

    /// <summary>
    /// ورودیِ کاربر ← تاریخ. ارقامِ فارسی/عربی/لاتین و جداکننده‌هایِ «/»، «-»، «.»،
    /// فاصله و `,` پذیرفته می‌شوند: «۱۴۰۴/۹/۱۰»، «1404-09-10»، «1404 09 10».
    /// اگر ساعت هم آمده باشد («۱۴۰۴/۰۹/۱۰ ۱۸:۳۰») همان هم خوانده می‌شود.
    /// </summary>
    public static bool TryParse(string? text, out DateTime result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var normalized = NormalizeDigits(text).Trim();
        var hour = 0;
        var minute = 0;

        /* ساعت را فقط وقتی جدا می‌کنیم که «:» در متن باشد؛ وگرنه «۱۴۰۴ ۹ ۱۰»
           (با فاصله) اشتباهاً ساعت تلقی می‌شد. */
        var colon = normalized.IndexOf(':');
        if (colon > 0)
        {
            var head = normalized[..colon];
            var cut = head.LastIndexOfAny(new[] { ' ', 'T', '،', ',' });
            if (cut <= 0) return false;                       // «۱۸:۳۰» بدونِ تاریخ

            var timePart = normalized[(cut + 1)..].Trim();
            normalized = normalized[..cut].Trim();

            var pieces = timePart.Split(':', StringSplitOptions.RemoveEmptyEntries);
            if (pieces.Length >= 1 && int.TryParse(pieces[0].Trim(), out var h)) hour = h;
            if (pieces.Length >= 2 && int.TryParse(pieces[1].Trim(), out var mi)) minute = mi;
        }
        else if (normalized.Contains('س'))
        {
            // «۱۴۰۴/۰۹/۱۰ ساعت» — واژه را بردار و همان تاریخ را بخوان.
            normalized = normalized.Replace("ساعت", "", StringComparison.Ordinal).Trim();
        }

        var parts = normalized.Split(new[] { '/', '-', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3) return false;

        if (!int.TryParse(parts[0], out var year) ||
            !int.TryParse(parts[1], out var month) ||
            !int.TryParse(parts[2], out var day))
            return false;

        // دو رقمی‌نویسیِ سال: «۰۴/۰۹/۱۰» ← ۱۴۰۴
        if (year is > 0 and < 100) year += 1400;

        if (year is < 1200 or > 1700) return false;
        if (month is < 1 or > 12) return false;
        if (day < 1 || day > DaysInMonth(year, month)) return false;

        result = ToGregorian(year, month, day, hour, minute);
        return true;
    }

    /// <summary>ارقامِ فارسی/عربی ← لاتین. برایِ تحلیلِ ورودی.</summary>
    public static string NormalizeDigits(string input)
    {
        var chars = input.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                >= '۰' and <= '۹' => (char)('0' + (chars[i] - '۰')),
                >= '٠' and <= '٩' => (char)('0' + (chars[i] - '٠')),
                _ => chars[i]
            };
        }
        return new string(chars);
    }

    /// <summary>«امروز» به وقتِ محلیِ کاربر.</summary>
    public static DateTime Today => DateTime.Now.Date;
}
