using System.Text;

namespace Northwind.Shared;

/// <summary>قالب شمارهٔ ایران؛ اعتبار قالب را می‌سنجد، نه فعال بودن خط یا مالکیت آن.</summary>
public static class IranPhone
{
    public static string? Normalize(string? raw, bool mobileOnly = false)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 64) return null;
        var text = raw.Trim();
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (ch is >= '0' and <= '9') sb.Append(ch);
            else if (ch is >= '۰' and <= '۹') sb.Append((char)('0' + ch - '۰'));
            else if (ch is >= '٠' and <= '٩') sb.Append((char)('0' + ch - '٠'));
            else if (ch == '+' && sb.Length == 0) sb.Append(ch);
            else if (char.IsWhiteSpace(ch) || ch is '-' or '(' or ')' or '.') { }
            else return null;
        }
        var n = sb.ToString();
        if (n.StartsWith("+98", StringComparison.Ordinal)) n = "0" + n[3..];
        else if (n.StartsWith("0098", StringComparison.Ordinal)) n = "0" + n[4..];
        else if (n.StartsWith("98", StringComparison.Ordinal) && n.Length == 12) n = "0" + n[2..];
        else if (n.Length == 10 && n[0] == '9') n = "0" + n;
        if (n.Length != 11 || n[0] != '0' || !n.All(char.IsAsciiDigit)) return null;
        if (n[1] == '9') return n;
        return !mobileOnly && n[1] is >= '1' and <= '8' ? n : null;
    }

    public static bool IsValid(string? raw, bool mobileOnly = false) => Normalize(raw, mobileOnly) is not null;
    public static bool IsValidOptional(string? raw, bool mobileOnly = false)
        => string.IsNullOrWhiteSpace(raw) || IsValid(raw, mobileOnly);
}
