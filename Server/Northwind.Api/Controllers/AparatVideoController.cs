using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace Northwind.Api.Controllers;

/* ==================== استریم مستقیم ویدیوی آپارات برای پخش با یک کلیک ====================
   مشکلِ iframe استاندارد آپارات در برخی مرورگرها و سیاست‌های autoplay این است که
   حتی با ?autoplay=true هم هنگام mount پس از کلیک، پلیر داخلی آپارات برای شروع پخش
   یا عبور از تبلیغ، کلیکِ دومی از کاربر می‌طلبد.

   این کنترلر نشانی MP4 اصلی ویدیو را از API عمومی آپارات در حافظهٔ سرور نگه می‌دارد
   و با پشتیبانی کامل از هدر Range (206 Partial Content)، آن را هم‌مبدأ روی همین دامنه
   به تگ <video> می‌رساند تا در لحظهٔ کلیک روی کاور موشن، پخش با صدا بی‌درنگ آغاز شود.
   اگر سرور به اینترنت/آپارات دسترسی نداشته باشد یا ویدیو محدود باشد، کلاینت به‌طور خودکار
   به iframe استاندارد آپارات بازمی‌گردد.                                             */

[ApiController]
[Route("api/v1/aparat")]
[Tags("ویدیوی آپارات")]
public sealed partial class AparatVideoController : ControllerBase
{
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private static readonly TimeSpan MetaTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(20);

    private static readonly SocketsHttpHandler SharedHandler = new()
    {
        AllowAutoRedirect = true,
        MaxAutomaticRedirections = 5,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    };

    private static readonly HttpClient StreamHttp = new(SharedHandler)
    {
        Timeout = TimeSpan.FromMinutes(15)
    };

    private readonly IMemoryCache _cache;
    private readonly ILogger<AparatVideoController> _logger;

    public AparatVideoController(IMemoryCache cache, ILogger<AparatVideoController> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    [GeneratedRegex(@"^[A-Za-z0-9_-]{3,32}$")]
    private static partial Regex HashRegex();

    /// <summary>پیش‌آماده‌سازی کش لینک MP4 در پس‌زمینه (بدون دانلود فایل ویدیو).</summary>
    [HttpGet("{hash}/resolve")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Resolve(string hash, CancellationToken ct)
    {
        if (!HashRegex().IsMatch(hash))
            return BadRequest(new { ready = false });

        var mp4Url = await GetOrResolveMp4UrlAsync(hash, forceRefresh: false, ct);
        if (mp4Url is null)
            return Ok(new { ready = false });

        return Ok(new
        {
            ready = true,
            streamUrl = $"/api/v1/aparat/{Uri.EscapeDataString(hash)}/stream"
        });
    }

    /// <summary>استریم مستقیم فایل MP4 با پشتیبانی کامل از Range / 206 و HEAD.</summary>
    [HttpGet("{hash}/stream")]
    [HttpHead("{hash}/stream")]
    [AllowAnonymous]
    public async Task<IActionResult> Stream(string hash, CancellationToken ct)
    {
        if (!HashRegex().IsMatch(hash))
            return NotFound();

        var isHead = HttpMethods.IsHead(Request.Method);
        var mp4Url = await GetOrResolveMp4UrlAsync(hash, forceRefresh: false, ct);
        if (mp4Url is null)
            return NotFound();

        HttpResponseMessage? upstream = null;
        try
        {
            upstream = await SendUpstreamAsync(mp4Url, isHead, ct);

            // اگر توکن signed لینک منقضی شده یا سرور CDN تغییر کرده، یک‌بار کش را تازه کن
            if (upstream.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.Gone or HttpStatusCode.NotFound)
            {
                upstream.Dispose();
                upstream = null;

                mp4Url = await GetOrResolveMp4UrlAsync(hash, forceRefresh: true, ct);
                if (mp4Url is null)
                    return NotFound();

                upstream = await SendUpstreamAsync(mp4Url, isHead, ct);
            }

            if ((int)upstream.StatusCode >= 400 && upstream.StatusCode != HttpStatusCode.RequestedRangeNotSatisfiable)
            {
                _logger.LogDebug("پاسخ ناموفق CDN آپارات برای {Hash}: {Status}", hash, (int)upstream.StatusCode);
                return NotFound();
            }

            HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

            Response.StatusCode = (int)upstream.StatusCode;
            Response.Headers.AcceptRanges = "bytes";
            Response.Headers.CacheControl = "public, max-age=300";

            var rawContentType = upstream.Content.Headers.ContentType?.MediaType;
            Response.ContentType = string.IsNullOrWhiteSpace(rawContentType)
                || string.Equals(rawContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase)
                ? "video/mp4"
                : upstream.Content.Headers.ContentType!.ToString();

            if (upstream.Content.Headers.ContentLength.HasValue)
                Response.ContentLength = upstream.Content.Headers.ContentLength.Value;

            if (upstream.Content.Headers.ContentRange is not null)
                Response.Headers.ContentRange = upstream.Content.Headers.ContentRange.ToString();

            if (upstream.Headers.ETag is not null)
                Response.Headers.ETag = upstream.Headers.ETag.ToString();

            if (isHead || upstream.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
                return new EmptyResult();

            await using var remoteStream = await upstream.Content.ReadAsStreamAsync(ct);
            await remoteStream.CopyToAsync(Response.Body, 65536, ct);
            return new EmptyResult();
        }
        catch (OperationCanceledException)
        {
            // قطع طبیعی ارتباط هنگام seek مرورگر یا خروج کاربر از صفحه
            return new EmptyResult();
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            _logger.LogDebug(ex, "خطا در استریم ویدیوی آپارات {Hash}", hash);
            return Response.HasStarted ? new EmptyResult() : NotFound();
        }
        finally
        {
            upstream?.Dispose();
        }
    }

    private Task<HttpResponseMessage> SendUpstreamAsync(string mp4Url, bool isHead, CancellationToken ct)
    {
        var req = new HttpRequestMessage(isHead ? HttpMethod.Head : HttpMethod.Get, mp4Url);
        req.Headers.UserAgent.ParseAdd(BrowserUserAgent);
        req.Headers.Referrer = new Uri("https://www.aparat.com/");

        if (Request.Headers.TryGetValue("Range", out var rangeValues) && !string.IsNullOrWhiteSpace(rangeValues))
            req.Headers.TryAddWithoutValidation("Range", rangeValues.ToArray());

        if (Request.Headers.TryGetValue("If-Range", out var ifRangeValues) && !string.IsNullOrWhiteSpace(ifRangeValues))
            req.Headers.TryAddWithoutValidation("If-Range", ifRangeValues.ToArray());

        return StreamHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
    }

    private async Task<string?> GetOrResolveMp4UrlAsync(string hash, bool forceRefresh, CancellationToken ct)
    {
        var cacheKey = $"aparat:mp4:v1:{hash}";
        if (forceRefresh)
            _cache.Remove(cacheKey);
        else if (_cache.TryGetValue(cacheKey, out string? cached))
            return cached;

        var resolved = await FetchMp4FromAparatApiAsync(hash, ct);
        if (resolved is not null)
        {
            _cache.Set(cacheKey, resolved, CacheDuration);
        }

        return resolved;
    }

    private async Task<string?> FetchMp4FromAparatApiAsync(string hash, CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(MetaTimeout);
        var linkedCt = timeoutCts.Token;

        var endpoints = new[]
        {
            $"https://www.aparat.com/api/fa/v1/video/video/show/videohash/{Uri.EscapeDataString(hash)}",
            $"https://www.aparat.com/etc/api/video/videohash/{Uri.EscapeDataString(hash)}"
        };

        foreach (var endpoint in endpoints)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, endpoint);
                req.Headers.UserAgent.ParseAdd(BrowserUserAgent);
                req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                using var res = await StreamHttp.SendAsync(req, HttpCompletionOption.ResponseContentRead, linkedCt);
                if (!res.IsSuccessStatusCode) continue;

                await using var stream = await res.Content.ReadAsStreamAsync(linkedCt);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: linkedCt);

                var best = ExtractBestMp4Url(doc.RootElement);
                if (best is not null) return best;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "واکشی لینک آپارات از {Endpoint} موفق نشد", endpoint);
            }
        }

        return null;
    }

    private static string? ExtractBestMp4Url(JsonElement root)
    {
        var candidates = new List<(int Score, string Url)>();

        if (root.TryGetProperty("data", out var data) && data.TryGetProperty("attributes", out var attrs))
            CollectFromContainer(attrs, candidates);

        if (root.TryGetProperty("video", out var video))
            CollectFromContainer(video, candidates);

        CollectFromContainer(root, candidates);

        return candidates
            .OrderBy(c => c.Score)
            .Select(c => c.Url)
            .FirstOrDefault();
    }

    private static void CollectFromContainer(JsonElement container, List<(int Score, string Url)> candidates)
    {
        if (container.ValueKind != JsonValueKind.Object) return;

        if (container.TryGetProperty("file_link_all", out var all) && all.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in all.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var profile = item.TryGetProperty("profile", out var p) && p.ValueKind == JsonValueKind.String
                    ? p.GetString()
                    : null;

                if (item.TryGetProperty("urls", out var urls) && urls.ValueKind == JsonValueKind.Array)
                {
                    foreach (var u in urls.EnumerateArray())
                    {
                        if (u.ValueKind == JsonValueKind.String)
                            TryAddCandidate(u.GetString(), profile, candidates);
                    }
                }
                else if (item.TryGetProperty("url", out var singleUrl) && singleUrl.ValueKind == JsonValueKind.String)
                {
                    TryAddCandidate(singleUrl.GetString(), profile, candidates);
                }
            }
        }

        if (container.TryGetProperty("file_link", out var fallbackLink) && fallbackLink.ValueKind == JsonValueKind.String)
        {
            TryAddCandidate(fallbackLink.GetString(), "fallback", candidates);
        }
    }

    private static void TryAddCandidate(string? rawUrl, string? profile, List<(int Score, string Url)> candidates)
    {
        if (!IsSafeExternalVideoUrl(rawUrl, out var normalized)) return;

        var path = new Uri(normalized).AbsolutePath;
        var isApt = path.EndsWith(".apt", StringComparison.OrdinalIgnoreCase);

        var qualityRank = profile?.ToLowerInvariant() switch
        {
            "720p" => 10,
            "480p" => 20,
            "1080p" => 30,
            "360p" => 40,
            "240p" => 50,
            "144p" => 60,
            _ => 70
        };

        // لینک‌های MP4 واقعی اولویت بالاتری نسبت به .apt دارند
        var score = qualityRank + (isApt ? 100 : 0);
        candidates.Add((score, normalized));
    }

    private static bool IsSafeExternalVideoUrl(string? raw, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(raw)) return false;
        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) return false;
        if (uri.IsLoopback) return false;

        var host = uri.Host;
        if (IPAddress.TryParse(host, out var ip))
        {
            if (IPAddress.IsLoopback(ip) || ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast) return false;
            var bytes = ip.GetAddressBytes();
            if (bytes.Length == 4 && (bytes[0] == 10 || bytes[0] == 127 || bytes[0] == 0 || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) || (bytes[0] == 192 && bytes[1] == 168) || (bytes[0] == 169 && bytes[1] == 254)))
                return false;
            if (bytes.Length == 16 && (bytes[0] & 0xFE) == 0xFC) // IPv6 Unique Local fc00::/7
                return false;
        }

        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
            return false;

        normalized = uri.ToString();
        return true;
    }
}
