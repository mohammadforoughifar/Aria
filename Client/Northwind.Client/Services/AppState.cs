// وضعیتِ سراسریِ سمت کلاینت: احراز هویت، سبد خرید، مقایسه و اعلان‌ها.

using Northwind.Client.Models;

using Northwind.Client.Contracts;

namespace Northwind.Client.Services;

/* ------------------------------- Toasts -------------------------------- */

public enum ToastTone { Ok, Info, Warn, Bad }

public sealed record ToastItem(string Id, string Title, string? Message, ToastTone Tone);

public sealed class ToastService
{
    public event Action? OnChange;
    public IReadOnlyList<ToastItem> Items => _items;
    private readonly List<ToastItem> _items = new();

    public void Push(string title, string? message = null, ToastTone tone = ToastTone.Ok)
    {
        var item = new ToastItem(Guid.NewGuid().ToString("N"), title, message, tone);
        _items.Add(item);
        OnChange?.Invoke();
        _ = DismissLater(item.Id);
    }

    private async Task DismissLater(string id)
    {
        await Task.Delay(4200);
        Dismiss(id);
    }

    public void Dismiss(string id)
    {
        var item = _items.FirstOrDefault(i => i.Id == id);
        if (item is null) return;
        _items.Remove(item);
        OnChange?.Invoke();
    }
}

/* ------------------------------- Auth ---------------------------------- */

/// <summary>
/// نشستِ کاربر رویِ API نسخهٔ ۱.
///
/// چرا عوض شد؟ پیش‌تر کاربر با هدرِ <c>X-User-Id</c> به پشتهٔ قدیمی معرفی می‌شد
/// و هیچ توکنی وجود نداشت. نسخهٔ ۱ با JWT کار می‌کند، پس:
///   · توکن پس از ورود/ثبت‌نام در **sessionStorage** ذخیره می‌شود (نه
///     localStorage): با بستنِ مرورگر/تب پاک می‌شود و کاربر برایِ ورود به
///     پنل باید دوباره لاگین کند؛ ولی تازه‌سازیِ همین صفحه نشست را نمی‌شکند؛
///   · اگر سرور ۴۰۱ بدهد یا بگوید کاربر پیدا نشد، نشست همان‌جا پاک می‌شود؛
///   · در همان لحظه رویِ <see cref="V1.IV1Api"/> ست می‌شود تا همهٔ درخواست‌هایِ
///     بعدی خودکار با «Bearer» بروند؛
///   · با باز شدنِ دوبارهٔ برنامه، توکن بازیابی و با <c>GET /account/me</c> بررسی
///     می‌شود (توکنِ منقضی پاک می‌شود، نه اینکه صفحه‌ها را بشکند).
///
/// نشستِ قدیمی (کلیدِ <c>nw.user</c>) یک‌بار پاک می‌شود: شناسهٔ آن در نسخهٔ ۱
/// وجود ندارد و نگه‌داشتنش یعنی صفحه‌هایِ خالی.
/// </summary>
public sealed class AuthState
{
    private const string TokenKey = "nw.v1.token";
    private const string LegacyKey = "nw.user";

    private readonly V1.IV1Api _api;
    private readonly JsInterop _js;

    public event Action? OnChange;

    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public UserDto? User { get; private set; }
    public bool IsReady { get; private set; }

    /// <summary>
    /// تا وقتی وضعیتِ نشست از حافظهٔ مرورگر خوانده نشده، صفحه‌هایی که کارشان به
    /// «کاربر وارد شده است؟» بند است باید منتظرِ این تسک بمانند؛ وگرنه یک بار
    /// با نشستِ خالی اجرا می‌شوند و همان‌طور خالی می‌مانند.
    /// </summary>
    public Task Ready => _ready.Task;
    public bool IsAuthenticated => User is not null;
    public bool IsAdmin => User?.Role == Role.Admin;

    /// <summary>پیامِ آخرین خطا — همان چیزی که سرور گفته («ایمیل یا رمزِ عبور درست نیست»).</summary>
    public string? LastError { get; private set; }

    /// <summary>کدِ ماشینی آخرین خطا (مثلِ <c>too_many_login_attempts</c>).</summary>
    public string? LastErrorCode { get; private set; }

    /// <summary>ثانیه‌هایِ انتظار در خطایِ ۴۲۹ (قفلِ موقت).</summary>
    public int? LastRetryAfterSeconds { get; private set; }

    public AuthState(V1.IV1Api api, JsInterop js)
    {
        _api = api;
        _js = js;

        // سرور هر وقت نشست را نامعتبر دید (۴۰۱ / کاربرِ ناموجود) خبر می‌دهد؛
        // اینجا فقط پاک‌سازی می‌کنیم — چیدمانِ داشبورد خودش به /login می‌برد.
        _api.SessionExpired += OnSessionExpired;
    }

    private void OnSessionExpired()
    {
        User = null;
        _api.AccessToken = null;
        LastError = null;
        LastErrorCode = null;
        LastRetryAfterSeconds = null;
        _ = ClearTokenAsync();          // حافظهٔ مرورگر هم پاک شود
        OnChange?.Invoke();
    }

    public async Task InitializeAsync()
    {
        // نشستِ بسیار قدیمی (nw.user) دیگر معتبر نیست و پاک می‌شود.
        try
        {
            if (!string.IsNullOrWhiteSpace(await _js.Get(LegacyKey))) await _js.Remove(LegacyKey);
        }
        catch { /* localStorage در دسترس نیست — بی‌اهمیت */ }

        // بسته به انتخابِ «مرا به خاطر بسپار»، توکن یا در sessionStorage است یا در localStorage.
        var token = await SafeSessionGet(TokenKey);
        if (string.IsNullOrWhiteSpace(token))
            token = await SafeLocalGet(TokenKey);

        if (!string.IsNullOrWhiteSpace(token))
        {
            _api.AccessToken = token;
            _api.MarkSessionResolved(); // دروازه باز می‌شود تا بررسیِ توکن خودش هم رد شود
            var me = await _api.GetAsync<V1.V1User>("api/v1/account/me");
            if (me is null)
            {
                // توکن منقضی یا نامعتبر است → دور ریخته می‌شود
                await ClearTokenAsync();
            }
            else
            {
                User = ToDto(me);
            }
        }

        IsReady = true;
        _ready.TrySetResult();
        _api.MarkSessionResolved();

        // آیکونِ تبِ مرورگر از لوگویِ فروشگاه می‌آید (نه از فایلِ ثابت).
        await ApplyFaviconAsync();

        OnChange?.Invoke();
    }

    /// <summary>
    /// لوگویِ بارگذاری‌شده در تنظیماتِ فروشگاه را فاوآیکون می‌کند. اگر سرور
    /// در دسترس نباشد یا لوگویی نباشد، آیکونِ پیش‌فرضِ سایت می‌مانَد.
    /// </summary>
    public async Task ApplyFaviconAsync()
    {
        try
        {
            var settings = await _api.GetAsync<V1.V1Settings>("api/v1/settings");
            await _js.SetFaviconAsync(settings?.LogoUrl);
        }
        catch { /* بی‌اهمیت — آیکونِ پیش‌فرض کافی است */ }
    }

    /// <summary>ورود با ایمیل یا شمارهٔ موبایل — هر دو یک فیلدِ «شناسه» هستند.</summary>
    public async Task<bool> LoginAsync(string identifier, string password, bool rememberMe = true)
    {
        LastError = null;
        LastErrorCode = null;
        LastRetryAfterSeconds = null;
        try
        {
            var result = await _api.SendAsync<V1.V1AuthResult>("POST", "api/v1/auth/login",
                new { email = identifier, identifier, password });
            await ApplyAsync(result, rememberMe);
            return true;
        }
        catch (V1.V1ApiException ex)
        {
            LastError = ex.Message;
            LastErrorCode = ex.Code;
            LastRetryAfterSeconds = ex.RetryAfterSeconds;
            return false;
        }
        catch (Exception ex)
        {
            LastError = "ارتباط با سرور برقرار نشد؛ دوباره تلاش کنید.";
            Console.WriteLine("[auth] " + ex.Message);
            return false;
        }
    }

    /// <summary>وضعیت ساخت اولین ادمین؛ سرور نرسد null برمی‌گردد و صفحه در حالت ورود عادی می‌ماند.</summary>
    public async Task<V1.V1SetupStatus?> GetSetupStatusAsync()
    {
        try { return await _api.GetAsync<V1.V1SetupStatus>("api/v1/auth/setup-status"); }
        catch { return null; }
    }

    /// <summary>ساخت اولین حساب مدیر وقتی هنوز هیچ ادمینی در پایگاه‌داده نیست (فاز ۶).</summary>
    public async Task<bool> SetupFirstAdminAsync(string fullName, string email, string password, string? setupToken, bool rememberMe = true)
    {
        LastError = null;
        LastErrorCode = null;
        LastRetryAfterSeconds = null;
        try
        {
            var result = await _api.SendAsync<V1.V1AuthResult>("POST", "api/v1/auth/setup-first-admin",
                new { fullName, email, password, setupToken });
            await ApplyAsync(result, rememberMe);
            return true;
        }
        catch (V1.V1ApiException ex)
        {
            LastError = ex.Message;
            LastErrorCode = ex.Code;
            LastRetryAfterSeconds = ex.RetryAfterSeconds;
            return false;
        }
        catch (Exception ex)
        {
            LastError = "ارتباط با سرور برقرار نشد؛ دوباره تلاش کنید.";
            Console.WriteLine("[auth] " + ex.Message);
            return false;
        }
    }

    public async Task<bool> RegisterAsync(string fullName, string email, string password,
        string? company, string? country, string? phone = null, bool rememberMe = true)
    {
        LastError = null;
        LastErrorCode = null;
        LastRetryAfterSeconds = null;
        try
        {
            var result = await _api.SendAsync<V1.V1AuthResult>("POST", "api/v1/auth/register",
                new { fullName, email, password, phone, company, country });
            await ApplyAsync(result, rememberMe);
            return true;
        }
        catch (V1.V1ApiException ex)
        {
            LastError = ex.Message;
            LastErrorCode = ex.Code;
            LastRetryAfterSeconds = ex.RetryAfterSeconds;
            return false;
        }
        catch (Exception ex)
        {
            LastError = "ارتباط با سرور برقرار نشد؛ دوباره تلاش کنید.";
            Console.WriteLine("[auth] " + ex.Message);
            return false;
        }
    }

    public async Task<(bool Ok, V1.V1MobileCodeRequestResult? Result, string? Error)> RequestMobileCodeAsync(string phone)
    {
        try
        {
            var result = await _api.SendAsync<V1.V1MobileCodeRequestResult>("POST", "api/v1/auth/mobile/request", new { phone });
            return (true, result, null);
        }
        catch (V1.V1ApiException ex) { return (false, null, ex.Message); }
        catch { return (false, null, "ارتباط با سرور برقرار نشد؛ دوباره تلاش کنید."); }
    }

    public async Task<(bool Ok, string? Error)> VerifyMobileCodeAsync(string phone, string code)
    {
        try
        {
            var result = await _api.SendAsync<V1.V1AuthResult>("POST", "api/v1/auth/mobile/verify", new { phone, code });
            await ApplyAsync(result, true);
            return (true, null);
        }
        catch (V1.V1ApiException ex) { return (false, ex.Message); }
        catch { return (false, "ارتباط با سرور برقرار نشد؛ دوباره تلاش کنید."); }
    }

    public async Task<(bool Ok, V1.V1ForgotPasswordRequestResult? Result, string? Error, int? RetryAfterSeconds)>
        RequestPasswordResetAsync(string identifier)
    {
        LastError = null;
        LastErrorCode = null;
        LastRetryAfterSeconds = null;
        try
        {
            var result = await _api.SendAsync<V1.V1ForgotPasswordRequestResult>(
                "POST", "api/v1/auth/forgot-password/request", new { identifier });
            return (true, result, null, null);
        }
        catch (V1.V1ApiException ex)
        {
            LastError = ex.Message;
            LastErrorCode = ex.Code;
            LastRetryAfterSeconds = ex.RetryAfterSeconds;
            return (false, null, ex.Message, ex.RetryAfterSeconds);
        }
        catch (Exception ex)
        {
            const string msg = "ارتباط با سرور برقرار نشد؛ دوباره تلاش کنید.";
            LastError = msg;
            Console.WriteLine("[auth] " + ex.Message);
            return (false, null, msg, null);
        }
    }

    public async Task<(bool Ok, string? Message, string? Error, int? RetryAfterSeconds)>
        ResetPasswordAsync(string identifier, string code, string newPassword)
    {
        LastError = null;
        LastErrorCode = null;
        LastRetryAfterSeconds = null;
        try
        {
            var result = await _api.SendAsync<V1.V1ResetPasswordResult>(
                "POST", "api/v1/auth/forgot-password/reset", new { identifier, code, newPassword });
            return (true, result.Message, null, null);
        }
        catch (V1.V1ApiException ex)
        {
            LastError = ex.Message;
            LastErrorCode = ex.Code;
            LastRetryAfterSeconds = ex.RetryAfterSeconds;
            return (false, null, ex.Message, ex.RetryAfterSeconds);
        }
        catch (Exception ex)
        {
            const string msg = "ارتباط با سرور برقرار نشد؛ دوباره تلاش کنید.";
            LastError = msg;
            Console.WriteLine("[auth] " + ex.Message);
            return (false, null, msg, null);
        }
    }

    /// <summary>به‌روزرسانیِ کاربر در حافظه (پس از ذخیرهٔ پروفایل یا تغییرِ رمز).</summary>
    public async Task UpdateAsync(UserDto user)
    {
        User = user;
        OnChange?.Invoke();
        await Task.CompletedTask;
    }

    public async Task LogoutAsync()
    {
        User = null;
        LastError = null;
        LastErrorCode = null;
        LastRetryAfterSeconds = null;
        await ClearTokenAsync();
        OnChange?.Invoke();
    }

    /// <summary>ورودِ سریع با حساب‌هایِ نمایشی.</summary>
    public Task<bool> LoginAsDemoAsync(string email) => LoginAsync(email, "Password123!");

    /* ------------------------------ داخلی ------------------------------ */

    private async Task ApplyAsync(V1.V1AuthResult result, bool rememberMe)
    {
        _api.AccessToken = result.Token;
        User = ToDto(result.User);

        if (rememberMe)
        {
            try { await _js.Set(TokenKey, result.Token); } catch { /* بی‌اهمیت */ }
            try { await _js.SessionRemove(TokenKey); } catch { /* بی‌اهمیت */ }
        }
        else
        {
            try { await _js.SessionSet(TokenKey, result.Token); } catch { /* بی‌اهمیت */ }
            try { await _js.Remove(TokenKey); } catch { /* بی‌اهمیت */ }
        }

        OnChange?.Invoke();
    }

    private async Task ClearTokenAsync()
    {
        _api.AccessToken = null;
        try { await _js.SessionRemove(TokenKey); } catch { /* بی‌اهمیت */ }
        try { await _js.Remove(TokenKey); } catch { /* بی‌اهمیت */ }
    }

    private async Task<string?> SafeSessionGet(string key)
    {
        try { return await _js.SessionGet(key); } catch { return null; }
    }

    private async Task<string?> SafeLocalGet(string key)
    {
        try { return await _js.Get(key); } catch { return null; }
    }

    private static UserDto ToDto(V1.V1User u) => new(
        u.Id.ToString(), u.Email, u.FullName, u.Role,
        u.Company, u.Phone, u.Country, u.CreatedAt, u.LastLoginAt, u.AvatarUrl, u.PhoneVerified);
}

/* -------------------------------- Cart --------------------------------- */

public sealed class CartState
{
    public event Action? OnChange;
    private readonly IStoreApi _api;
    private readonly JsInterop _js;
    private readonly AuthState _auth;

    /// <summary>آخرین کاربرِ واردشده‌ای که سبد دیده — برایِ تشخیصِ «عوض شدنِ حساب».</summary>
    private string? _lastUserId;
    private bool _initialized;

    /// <summary>
    /// کلیدِ سبدِ همین مرورگر. برایِ مهمان، شناسهٔ تصادفیِ خودِ همین دستگاه است
    /// (ذخیره‌شده در <c>localStorage</c>)؛ یعنی سبدِ هر بازدیدکننده از دیگری جدا
    /// است. برایِ کاربرِ واردشده، سرور خودش کلید را از رویِ توکن می‌سازد و این
    /// کلید فقط سبدِ مهمانِ *همین* دستگاه را به حساب اضافه می‌کند.
    /// </summary>
    public string SessionKey { get; private set; } = "guest-" + Guid.NewGuid().ToString("N");
    public CartDto? Cart { get; private set; }
    public int Count => Cart?.ItemCount ?? 0;
    public bool IsBusy { get; private set; }

    public CartState(IStoreApi api, JsInterop js, AuthState auth)
    {
        _api = api;
        _js = js;
        _auth = auth;

        // حساب که عوض شود (خروج یا ورودِ کاربرِ دیگر در همین مرورگر) سبدِ قبلی
        // نباید به نفرِ بعدی برسد — از جمله به مدیر. کلیدِ مهمانِ تازه ساخته
        // می‌شود و سبد از نو خوانده می‌شود؛ سبدِ حساب‌ها رویِ سرور می‌ماند و
        // با ورودِ دوبارهٔ همان کاربر برمی‌گردد.
        _auth.OnChange += OnAuthChanged;
    }

    private void OnAuthChanged()
    {
        var current = _auth.User?.Id;

        // «مهمان ← اولین ورود» عمداً دست‌نخورده می‌ماند تا سبدِ پیش از ثبت‌نام از
        // دست نرود؛ فقط عوض شدنِ حساب (یا خروج) کلید را تازه می‌کند.
        var switched = _lastUserId is not null && _lastUserId != current;
        var loggedIn = _lastUserId is null && current is not null;
        _lastUserId = current;

        if (!_initialized) return;
        if (switched) _ = ResetAsync();
        else if (loggedIn) _ = RefreshAsync();
    }

    /// <summary>کلیدِ سبدِ تازه برایِ این مرورگر و خواندنِ دوبارهٔ سبد.</summary>
    private async Task ResetAsync()
    {
        try
        {
            SessionKey = "guest-" + Guid.NewGuid().ToString("N");
            await _js.Set("nw.cart", SessionKey);
            await RefreshAsync();
        }
        catch (Exception ex) { Console.WriteLine("[cart] " + ex.Message); }
    }

    public async Task InitializeAsync()
    {
        try
        {
            var key = (await _js.Get("nw.cart"))?.Trim();

            // «demo» مقدارِ نسخه‌هایِ قدیمی بود و میانِ همه مشترک می‌شد؛ دور ریخته می‌شود.
            var usable = !string.IsNullOrWhiteSpace(key) && key!.Length >= 8 && key != "demo";

            SessionKey = usable ? key! : "guest-" + Guid.NewGuid().ToString("N");

            if (!usable) await _js.Set("nw.cart", SessionKey);

            _lastUserId = _auth.User?.Id;
            _initialized = true;
            await RefreshAsync();
        }
        catch (Exception ex) { Console.WriteLine("[cart] " + ex.Message); }
    }

    /// <summary>
    /// آخرین پیامِ خطایِ سبد — همان چیزی که سرور گفته («این کدِ تخفیف منقضی شده
    /// است»). صفحهٔ سبد همین را زیرِ فرم نشان می‌دهد تا کاربر بداند چه شد.
    /// </summary>
    public string? Error { get; private set; }

    public async Task RefreshAsync(string? discount = null)
    {
        try
        {
            Cart = await _api.GetCartAsync(SessionKey, discount);
            Error = null;
        }
        catch (V1.V1ApiException ex) { Error = ex.Message; }
        catch (Exception ex) { Error = "سبد بارگیری نشد."; Console.WriteLine("[cart] " + ex.Message); }
        OnChange?.Invoke();
    }

    /// <summary>اجرایِ یک تغییر رویِ سبد، با نگه‌داشتنِ پیامِ خطا برایِ نمایش.</summary>
    private async Task<bool> Run(Func<Task<CartDto>> action)
    {
        IsBusy = true;
        Error = null;
        OnChange?.Invoke();
        try
        {
            Cart = await action();
            return true;
        }
        catch (V1.V1ApiException ex) { Error = ex.Message; return false; }
        catch (Exception ex)
        {
            Error = "ارتباط با سرور برقرار نشد؛ دوباره تلاش کنید.";
            Console.WriteLine("[cart] " + ex.Message);
            return false;
        }
        finally { IsBusy = false; OnChange?.Invoke(); }
    }

    public void ClearError() { Error = null; OnChange?.Invoke(); }

    /// <summary>افزودنِ ماژولِ پیکربندی‌شده (کاربر، شرکتِ اضافه، نسخهٔ موبایل).</summary>
    public Task<bool> AddConfiguredAsync(ModuleSelectionDto selection, int quantity = 1)
        => Run(() => _api.AddConfiguredToCartAsync(SessionKey, selection, quantity));

    public Task<bool> SetQuantityAsync(string itemId, int quantity)
        => Run(() => _api.UpdateCartItemAsync(SessionKey, itemId, quantity));

    /// <summary>
    /// ویرایشِ پیکربندیِ یک ردیف از داخلِ سبد — همان سه انتخابِ صفحهٔ
    /// نرم‌افزارها. قیمت را سرور دوباره حساب می‌کند و سبدِ تازه می‌آید.
    /// </summary>
    public Task<bool> UpdateConfigurationAsync(string itemId, ModuleSelectionDto selection)
        => Run(() => _api.UpdateCartItemConfigurationAsync(SessionKey, itemId, selection));

    public Task<bool> RemoveAsync(string itemId)
        => Run(() => _api.RemoveCartItemAsync(SessionKey, itemId));

    public Task<bool> ApplyDiscountAsync(string code)
        => Run(() => _api.ApplyDiscountAsync(SessionKey, code));

    public async Task ClearLocalAsync()
    {
        Cart = null;
        OnChange?.Invoke();
        await Task.CompletedTask;
    }
}

/* ------------------------------- Compare -------------------------------- */

public sealed class CompareState
{
    public event Action? OnChange;
    private readonly JsInterop _js;
    private readonly HashSet<string> _ids = new();
    private const int Max = 4;

    public IReadOnlyCollection<string> Ids => _ids;
    public int Count => _ids.Count;
    public bool IsFull => _ids.Count >= Max;

    public CompareState(JsInterop js) => _js = js;

    public async Task InitializeAsync()
    {
        var saved = await _js.Get("nw.compare");
        if (!string.IsNullOrWhiteSpace(saved))
            foreach (var id in saved.Split(',', StringSplitOptions.RemoveEmptyEntries)) _ids.Add(id);
        OnChange?.Invoke();
    }

    public bool Contains(string id) => _ids.Contains(id);

    public bool Toggle(string id)
    {
        if (!_ids.Add(id)) { _ids.Remove(id); Persist(); return true; }
        Persist();
        return false;
    }

    public void Remove(string id) { _ids.Remove(id); Persist(); }

    public void Clear() { _ids.Clear(); Persist(); }

    private void Persist()
    {
        _ = _js.Set("nw.compare", string.Join(",", _ids));
        OnChange?.Invoke();
    }
}
