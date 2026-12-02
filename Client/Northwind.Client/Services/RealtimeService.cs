// لایهٔ بی‌درنگِ کلاینت — تنها نقطه‌ای که به SignalR وصل می‌شود.
//
// قاعده‌ها (از سندِ معماری):
//   · برایِ هر کلاینت **یک** اتصال؛ هرگز به‌ازایِ هر صفحه یا هر مؤلفه.
//   · اتصال پس از ورود باز می‌شود و با خروج بسته.
//   · اعلانِ شخصی فقط از گروهِ خودِ کاربر می‌آید (سرور تعیین می‌کند).
//   · datachanged داده‌ای ندارد؛ صفحه‌ها فقط خبر می‌گیرند و خودشان از API
//     می‌خوانند.
//   · نبودِ اتصال هیچ چیزی را نمی‌شکند: هیچ عملیاتِ نوشتنی به این کلاس وابسته
//     نیست. اگر اتصال قطع باشد، فقط «تازه‌سازیِ خودکار» نداریم.
//   · پیوندِ دوباره خودکار است؛ سرور در هر اتصالِ تازه گروه‌ها را از نو می‌سازد.
//
// نکتهٔ مهم برایِ Blazor: گرداننده‌ها رویِ ریسهٔ پس‌زمینهٔ SignalR صدا زده
// می‌شوند. هر صفحه‌ای که StateHasChanged لازم دارد باید خودش با InvokeAsync
// کار کند — همان چیزی که در صفحه‌ها انجام شده است.

using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR.Client;

namespace Northwind.Client.Services;

/// <summary>نامِ حوزه‌هایِ داده — آینهٔ سرور (Northwind.Core.Services.Realtime.RealtimeScopes).</summary>
public static class RealtimeScopes
{
    public const string Orders = "orders";
    public const string Tickets = "tickets";
    public const string Installations = "installations";
    public const string Testimonials = "testimonials";
    public const string DemoRequests = "demo-requests";
    public const string Customers = "customers";
    public const string Catalog = "catalog";
    public const string Discounts = "discounts";
    public const string Settings = "settings";
    public const string Notifications = "notifications";
    public const string Reviews = "reviews";
    public const string Articles = "articles";
    public const string Training = "training";
}

/// <summary>اعلانِ فوری — همان شکلی که سرور رویِ متدِ <c>notify</c> می‌فرستد.</summary>
public sealed record RealtimeNotification(
    string Id, string Title, string? Body, string Kind,
    string? Link, DateTime CreatedAt, string? FromName, string? FormName);

public sealed class RealtimeService : IAsyncDisposable
{
    /// <summary>وضعیتِ اتصال برایِ نمایش در رابط (نشانِ کوچک در نوارِ بالا).</summary>
    public enum Status { Idle, Connecting, Connected, Reconnecting, Disconnected }

    private readonly V1.IV1Api _api;
    private readonly ApiEndpoint _endpoint;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private HubConnection? _connection;
    private bool _started;
    private Status _status = Status.Idle;

    /// <summary>گرداننده‌هایِ هر حوزه؛ با Dispose شدنِ اشتراک برداشته می‌شوند.</summary>
    private readonly Dictionary<string, List<Func<Task>>> _handlers = new(StringComparer.OrdinalIgnoreCase);

    public RealtimeService(V1.IV1Api api, ApiEndpoint endpoint)
    {
        _api = api;
        _endpoint = endpoint;
    }

    public event Action<RealtimeNotification>? NotifyReceived;
    public event Action<Status>? StatusChanged;

    public Status State => _status;
    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    /// <summary>آخرین پیامِ خطایِ اتصال — فقط برایِ لاگ/نمایشِ اختیاری.</summary>
    public string? LastError { get; private set; }

    /* ---------------------------- اشتراکِ صفحه‌ها ---------------------------- */

    /// <summary>
    /// صفحه به یک حوزه گوش می‌دهد. خروجی را در Dispose بردارید؛ وگرنه
    /// گردانندهٔ صفحهٔ بسته‌شده هم صدا زده می‌شود.
    /// </summary>
    public IDisposable OnDataChanged(string scope, Func<Task> handler)
    {
        lock (_handlers)
        {
            if (!_handlers.TryGetValue(scope, out var list))
            {
                list = new List<Func<Task>>();
                _handlers[scope] = list;
            }

            list.Add(handler);
        }

        return new Subscription(() => { lock (_handlers) { if (_handlers.TryGetValue(scope, out var l)) l.Remove(handler); } });
    }

    /// <summary>
    /// اشتراکِ چند حوزه با یک گرداننده — صفحه‌ای که به چند چیز وابسته است
    /// (مثلاً «درخواست‌ها» = نصب + دمو) یک بار برایِ همه تازه می‌شود.
    /// </summary>
    public IDisposable OnDataChangedMany(IEnumerable<string> scopes, Func<Task> handler)
    {
        var subscriptions = scopes.Select(s => OnDataChanged(s, handler)).ToList();
        return new Subscription(() =>
        {
            foreach (var subscription in subscriptions) subscription.Dispose();
        });
    }

    private sealed class Subscription : IDisposable
    {
        private Action? _dispose;
        public Subscription(Action dispose) => _dispose = dispose;
        public void Dispose()
        {
            _dispose?.Invoke();
            _dispose = null;
        }
    }

    /* ------------------------------- اتصال ------------------------------- */

    /// <summary>
    /// اتصال را یک‌بار باز می‌کند. اگر باز باشد کاری نمی‌کند (تکرارِ صدا زدن
    /// از چند مؤلفه بی‌خطر است).
    /// </summary>
    public async Task EnsureStartedAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_started) return;

            var token = _api.AccessToken;
            if (string.IsNullOrWhiteSpace(token)) return;   // بدونِ ورود، اتصالی لازم نیست

            _started = true;
            SetStatus(Status.Connecting);

            var baseUrl = await _endpoint.ResolveAsync();
            var url = baseUrl.TrimEnd('/') + "/hubs/notify";

            var connection = new HubConnectionBuilder()
                .WithUrl(url, options =>
                {
                    /* مرورگر برایِ WebSocket هدرِ Authorization نمی‌گذارد؛ توکن
                       به‌صورتِ query می‌رود — سرور فقط برایِ /hubs آن را می‌پذیرد. */
                    options.AccessTokenProvider = () => Task.FromResult<string?>(_api.AccessToken);
                })
                .WithAutomaticReconnect(new[]
                {
                    TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5),
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(30)
                })
                .Build();

            connection.On<RealtimeNotification>("notify", notification =>
            {
                try { NotifyReceived?.Invoke(notification); }
                catch (Exception ex) { Console.WriteLine("[realtime] notify: " + ex.Message); }
            });

            connection.On<DataChangedPayload>("datachanged", payload =>
            {
                _ = DispatchAsync(payload?.Scope);
            });

            connection.Reconnecting += error =>
            {
                SetStatus(Status.Reconnecting);
                LastError = error?.Message;
                return Task.CompletedTask;
            };

            connection.Reconnected += async _ =>
            {
                SetStatus(Status.Connected);
                LastError = null;

                /* پیام‌هایِ دورهٔ قطعی از دست رفته‌اند؛ پس همهٔ صفحه‌ها یک‌بار
                   خودشان را تازه می‌کنند. گروه‌ها را سرور در OnConnectedAsync
                   از نو ساخته است. */
                await RefreshAllAsync();
            };

            connection.Closed += error =>
            {
                SetStatus(Status.Disconnected);
                LastError = error?.Message;
                _started = false;             // اجازهٔ تلاشِ دوباره در ورودِ بعدی
                return Task.CompletedTask;
            };

            _connection = connection;

            try
            {
                await connection.StartAsync();
                SetStatus(Status.Connected);
                LastError = null;
            }
            catch (Exception ex)
            {
                // شکستِ نخستین اتصال نباید جایی را بشکند؛ فقط لاگ.
                LastError = ex.Message;
                _started = false;
                SetStatus(Status.Disconnected);
                Console.WriteLine("[realtime] اتصال برقرار نشد: " + ex.Message);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>بستنِ اتصال — هنگامِ خروج یا پایانِ نشست.</summary>
    public async Task StopAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var connection = _connection;
            _connection = null;
            _started = false;
            SetStatus(Status.Idle);

            if (connection is not null)
            {
                try { await connection.DisposeAsync(); }
                catch (Exception ex) { Console.WriteLine("[realtime] قطعِ اتصال: " + ex.Message); }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /* ------------------------------- پخش ------------------------------- */

    private async Task DispatchAsync(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope)) return;

        Func<Task>[] snapshot;
        lock (_handlers)
        {
            if (!_handlers.TryGetValue(scope, out var list) || list.Count == 0) return;
            snapshot = list.ToArray();
        }

        foreach (var handler in snapshot)
        {
            try { await handler(); }
            catch (Exception ex) { Console.WriteLine($"[realtime] datachanged({scope}): " + ex.Message); }
        }
    }

    /// <summary>همهٔ صفحه‌هایِ باز را تازه می‌کند (پس از پیوندِ دوباره).</summary>
    public async Task RefreshAllAsync()
    {
        Func<Task>[] all;
        lock (_handlers) all = _handlers.Values.SelectMany(l => l).ToArray();

        foreach (var handler in all)
        {
            try { await handler(); }
            catch (Exception ex) { Console.WriteLine("[realtime] refresh: " + ex.Message); }
        }
    }

    private void SetStatus(Status status)
    {
        if (_status == status) return;
        _status = status;
        try { StatusChanged?.Invoke(status); } catch { /* بی‌اهمیت */ }
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    /// <summary>شکلِ پیامِ datachanged — هیچ داده‌ای جز نامِ حوزه ندارد.</summary>
    public sealed class DataChangedPayload
    {
        [JsonPropertyName("scope")] public string? Scope { get; set; }
        [JsonPropertyName("at")] public DateTime At { get; set; }

        /* کلیدها صریح نوشته شده‌اند تا تغییرِ تنظیماتِ سریال‌سازی روزی این
           قرارداد را نشکند. */
    }
}
