using System.Text.RegularExpressions;

namespace Northwind.Client.Services;

/// <summary>
/// وضعیت پخش خودکار موشن اینترو در عمرِ بارگذاریِ فعلیِ مرورگر (درون‌حافظه‌ای).
/// با هر بارگذاری اولیه یا رفرش مرورگر (F5) از نو ساخته می‌شود و تنها اگر کاربر
/// همان ابتدا روی صفحهٔ اصلی باشد، یک بار اجازهٔ پخش خودکار می‌دهد.
/// با جابه‌جایی به صفحات دیگر و بازگشت به صفحهٔ اصلی، دیگر به‌طور خودکار پخش نمی‌شود.
/// </summary>
public sealed class IntroPlaybackState
{
    private static readonly Regex ReplayQueryRegex =
        new(@"(?:^|[?&])intro=replay(?:&|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SkipQueryRegex =
        new(@"(?:^|[?&])intro=(?:0|skip|off)(?:&|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private string? _initialPath;
    private bool _consumed;

    /// <summary>مسیر اولین بارگذاریِ برنامه در مرورگر را ثبت می‌کند.</summary>
    public void Initialize(string uri)
    {
        if (_initialPath is not null) return;
        _initialPath = ExtractPath(uri);
        if (!IsHomePath(_initialPath))
        {
            _consumed = true;
        }
    }

    /// <summary>با خروج از صفحهٔ اصلی، پخش خودکار برای بازگشت‌های بعدی غیرفعال می‌شود.</summary>
    public void NotifyNavigated(string uri)
    {
        var path = ExtractPath(uri);
        if (!IsHomePath(path))
        {
            _consumed = true;
        }
    }

    /// <summary>
    /// فقط در بارگذاریِ اولیه یا رفرش روی صفحهٔ اصلی (یا با ?intro=replay) true برمی‌گرداند
    /// و برای جابه‌جایی‌های بعدیِ همین بارگذاری مصرف می‌شود.
    /// </summary>
    public bool TryConsumeInitialPlay(string uri)
    {
        if (HasReplayQuery(uri))
        {
            _consumed = true;
            return true;
        }

        if (HasSkipQuery(uri))
        {
            _consumed = true;
            return false;
        }

        if (_consumed) return false;

        var current = ExtractPath(uri);
        _initialPath ??= current;

        if (!IsHomePath(_initialPath) || !IsHomePath(current))
        {
            _consumed = true;
            return false;
        }

        _consumed = true;
        return true;
    }

    public static bool IsHomePath(string? path)
    {
        var clean = (path ?? "").Trim('/');
        return clean.Length == 0 || clean.Equals("index.html", StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractPath(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return "/";
        if (Uri.TryCreate(uri, UriKind.Absolute, out var abs))
            return abs.AbsolutePath;
        var q = uri.IndexOfAny(['?', '#']);
        return q >= 0 ? uri[..q] : uri;
    }

    private static bool HasReplayQuery(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return false;
        var qIdx = uri.IndexOf('?');
        if (qIdx < 0) return false;
        var hIdx = uri.IndexOf('#', qIdx);
        var query = hIdx > qIdx ? uri[qIdx..hIdx] : uri[qIdx..];
        return ReplayQueryRegex.IsMatch(query);
    }

    private static bool HasSkipQuery(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return false;
        var qIdx = uri.IndexOf('?');
        if (qIdx < 0) return false;
        var hIdx = uri.IndexOf('#', qIdx);
        var query = hIdx > qIdx ? uri[qIdx..hIdx] : uri[qIdx..];
        return SkipQueryRegex.IsMatch(query);
    }
}
