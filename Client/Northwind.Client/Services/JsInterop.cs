// دسترسیِ کم‌حجم به localStorage و چند تعاملِ مرورگری.
// همهٔ تعامل‌ها اختیاری‌اند: اگر JS در دسترس نباشد (پیش‌رندر)، برنامه همچنان کار می‌کند.

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using Northwind.Client.Contracts;

namespace Northwind.Client.Services;

public sealed class JsInterop
{
    private readonly IJSRuntime _js;

    public JsInterop(IJSRuntime js) => _js = js;

    public async Task<string?> Get(string key)
    {
        try { return await _js.InvokeAsync<string?>("nw.get", key); }
        catch { return null; }
    }

    public async Task Set(string key, string value)
    {
        try { await _js.InvokeVoidAsync("nw.set", key, value); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task Remove(string key)
    {
        try { await _js.InvokeVoidAsync("nw.remove", key); }
        catch { /* نادیده گرفتن */ }
    }

    /* ------- حافظهٔ نشست (sessionStorage) — با بستنِ مرورگر پاک می‌شود ------- */

    public async Task<string?> SessionGet(string key)
    {
        try { return await _js.InvokeAsync<string?>("nw.sget", key); }
        catch { return null; }
    }

    public async Task SessionSet(string key, string value)
    {
        try { await _js.InvokeVoidAsync("nw.sset", key, value); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task SessionRemove(string key)
    {
        try { await _js.InvokeVoidAsync("nw.sremove", key); }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>
    /// فاوآیکونِ تبِ مرورگر را رویِ لوگویِ فروشگاه می‌گذارد؛ تهی = آیکونِ
    /// پیش‌فرضِ سایت.
    /// </summary>
    public async Task SetFaviconAsync(string? url)
    {
        try { await _js.InvokeVoidAsync("nw.setFavicon", url); }
        catch { /* پیش‌رندر یا نبودِ JS — بی‌اهمیت */ }
    }

    /// <summary>خواندنِ تمِ ذخیره‌شده (light/dark).</summary>
    public async Task<bool> GetThemeAsync()
    {
        try { return await _js.InvokeAsync<bool>("nw.isDark"); }
        catch { return false; }
    }

    /// <summary>تنظیم و ذخیرهٔ تم.</summary>
    public async Task SetThemeAsync(string theme)
    {
        try { await _js.InvokeVoidAsync("nw.setTheme", theme); }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>جایگزینیِ مقدارِ یک ورودی از سمتِ کد (برایِ قالب‌بندیِ مبلغ).</summary>
    public async Task SetInputValue(string id, string value)
    {
        try { await _js.InvokeVoidAsync("nw.setInputValue", id, value); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task<bool> Copy(string text)
    {
        try { return await _js.InvokeAsync<bool>("nw.copy", text); }
        catch { return false; }
    }

    /// <summary>اسکرولِ نرم به یک بخشِ صفحه (با فاصله از بالایِ دید).</summary>
    public async Task ScrollTo(string selector, double offset)
    {
        try { await _js.InvokeVoidAsync("nw.scrollTo", selector, offset); }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>
    /// اگر کاربر پایین‌تر از یک بخش باشد، نرم به بالایِ آن برمی‌گردد (وقتی
    /// دستهٔ دیگری انتخاب می‌شود تا نتیجه همان‌جا دیده شود).
    /// </summary>
    public async Task ScrollToIfNeeded(string selector, double offset)
    {
        try { await _js.InvokeVoidAsync("nw.scrollToIfNeeded", selector, offset); }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>وقتی صفحه اسکرول می‌خورد، یک کلاس به هدر اضافه می‌شود.</summary>
    public async Task WatchSticky(string selector, string className)
    {
        try { await _js.InvokeVoidAsync("nw.watchScroll", selector, className); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task ScrollTop()
    {
        try { await _js.InvokeVoidAsync("nw.scrollTop"); }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>
    /// ستونِ محتوایِ پنل را به بالا برمی‌گرداند. پوستهٔ پنل ارتفاعِ ثابت دارد
    /// و اسکرولِ خودش را دارد، پس صفر کردنِ اسکرولِ سند کافی نیست.
    /// </summary>
    public async Task ScrollPanelTop()
    {
        try { await _js.InvokeVoidAsync("nw.scrollPanelTop"); }
        catch { /* نادیده گرفتن */ }
    }

    /* ------------------- دیاگرامِ اکوسیستم ------------------- */

    /// <summary>آیا کاربر ترجیحِ «کاهشِ حرکت» را فعال کرده است؟</summary>
    public async Task<bool> EcoPrefersReducedMotion()
    {
        try { return await _js.InvokeAsync<bool>("nw.reduceMotion"); }
        catch { return false; }
    }

    /* ------------------- گرافیکِ سرصفحهٔ نرم‌افزارها ------------------- */

    private IJSObjectReference? _heroModule;

    private async Task<IJSObjectReference?> HeroModule()
    {
        try
        {
            _heroModule ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/hero-orbit.js?v=20261130-5");
            return _heroModule;
        }
        catch { return null; }
    }

    /// <summary>راه‌اندازیِ موتورِ گرافیک و شمارندهٔ آمار روی سرصفحه.</summary>
    public async Task HeroOrbitMount(ElementReference orb, ElementReference stats)
    {
        var mod = await HeroModule();
        if (mod is null) return;
        try
        {
            await mod.InvokeVoidAsync("init", orb);
            await mod.InvokeVoidAsync("initStats", stats);
        }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>رسیدنِ دادهٔ واقعی: از عددِ کنونی به عددِ تازه می‌رویم.</summary>
    public async Task HeroStatsUpdate(ElementReference stats)
    {
        var mod = await HeroModule();
        if (mod is null) return;
        try { await mod.InvokeVoidAsync("updateStats", stats); }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>توقفِ حلقه و آزادسازیِ دیده‌بان‌ها.</summary>
    public async Task HeroOrbitDispose()
    {
        try
        {
            if (_heroModule is not null) await _heroModule.InvokeVoidAsync("dispose");
        }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>ماژولِ ESِ اکوسیستم (یک‌بار بارگیری و نگه‌داری می‌شود).</summary>
    private IJSObjectReference? _ecoModule;
    // (ماژولِ سرصفحه در بالا تعریف شده)
    private IJSObjectReference? _ecoHandle;   // نمونهٔ زندهٔ دیاگرام

    private async Task<IJSObjectReference?> EcoModule()
    {
        try
        {
            _ecoModule ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/ecosystem.js?v=20261130-5");
            return _ecoModule;
        }
        catch { return null; }
    }

    /// <summary>راه‌اندازیِ دیده‌بان‌ها، هم‌ترازی و هندسهٔ اتصال‌ها.</summary>
    public async Task EcoMount(ElementReference el)
    {
        var mod = await EcoModule();
        if (mod is null) return;
        try
        {
            _ecoHandle?.DisposeAsync();
            _ecoHandle = await mod.InvokeAsync<IJSObjectReference>("create", el);
        }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>اندازه‌گیریِ دوباره — پس از تغییرِ سناریو یا اندازهٔ کارت‌ها.</summary>
    public async Task EcoUpdate()
    {
        if (_ecoHandle is null) return;
        try { await _ecoHandle.InvokeVoidAsync("update"); }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>آزادسازیِ همهٔ دیده‌بان‌ها هنگامِ از بین رفتنِ مؤلفه.</summary>
    public async Task EcoUnmount()
    {
        try
        {
            if (_ecoHandle is not null) { await _ecoHandle.InvokeVoidAsync("destroy"); await _ecoHandle.DisposeAsync(); }
        }
        catch { /* نادیده گرفتن */ }
        _ecoHandle = null;
    }

    /// <summary>تمرکز روی یک المان با شناسه (برای پیمایشِ صفحه‌کلیدیِ تب‌ها).</summary>
    public async Task FocusElementById(string id)
    {
        try { await _js.InvokeVoidAsync("nw.focusById", id); }
        catch { /* نادیده گرفتن */ }
    }

    /// <summary>اسکرول نرم به یک المان صفحه بر اساس شناسه.</summary>
    public async Task ScrollToId(string id)
    {
        try { await _js.InvokeVoidAsync("nw.scrollToId", id); }
        catch { /* نادیده گرفتن */ }
    }

    /* ---------------- کاور ویدیویی پس‌زمینه برای ویدیوی محصول ---------------- */

    private IJSObjectReference? _videoCoverModule;

    private async Task<IJSObjectReference?> ProductVideoCoverModule()
    {
        try
        {
            _videoCoverModule ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/product-video-cover.js?v=20261130-13");
            return _videoCoverModule;
        }
        catch { return null; }
    }

    public async Task ProductVideoCoverMount(ElementReference el, object? options = null)
    {
        var mod = await ProductVideoCoverModule();
        if (mod is null) return;
        try { await mod.InvokeVoidAsync("init", el, options ?? new { }); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task ProductVideoCoverPause(ElementReference el)
    {
        if (_videoCoverModule is null) return;
        try { await _videoCoverModule.InvokeVoidAsync("pause", el); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task ProductVideoCoverResume(ElementReference el)
    {
        if (_videoCoverModule is null) return;
        try { await _videoCoverModule.InvokeVoidAsync("resume", el); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task ProductVideoCoverTriggerClick(ElementReference el)
    {
        if (_videoCoverModule is null) return;
        try { await _videoCoverModule.InvokeVoidAsync("triggerClick", el); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task ProductVideoCoverDispose(ElementReference el)
    {
        if (_videoCoverModule is null) return;
        try { await _videoCoverModule.InvokeVoidAsync("dispose", el); }
        catch { /* نادیده گرفتن */ }
    }

    /* ---------------- پوستهٔ صفحاتِ احراز هویت ---------------- */

    private IJSObjectReference? _authShellModule;

    private async Task<IJSObjectReference?> AuthShellModule()
    {
        try
        {
            _authShellModule ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/auth-shell.js?v=20261201-17");
            return _authShellModule;
        }
        catch { return null; }
    }

    public async Task AuthShellMount(
        ElementReference outerEl,
        ElementReference innerEl,
        ElementReference bgRootEl,
        ElementReference videoEl,
        ElementReference posterEl,
        ElementReference gradeEl,
        string configPath = "intro.config.json")
    {
        var mod = await AuthShellModule();
        if (mod is null) return;
        try { await mod.InvokeVoidAsync("mount", outerEl, innerEl, bgRootEl, videoEl, posterEl, gradeEl, configPath); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task AuthShellUnmount(ElementReference outerEl, ElementReference bgRootEl)
    {
        if (_authShellModule is null) return;
        try { await _authShellModule.InvokeVoidAsync("unmount", outerEl, bgRootEl); }
        catch { /* نادیده گرفتن */ }
    }

    /* ---------------- کاروسل بی‌نهایت محصولات پرطرفدار ---------------- */

    private IJSObjectReference? _popularCarouselModule;

    private async Task<IJSObjectReference?> PopularCarouselModule()
    {
        try
        {
            _popularCarouselModule ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/popular-carousel.js?v=20261201-19");
            return _popularCarouselModule;
        }
        catch { return null; }
    }

    public async Task<IJSObjectReference?> PopularCarouselMount(
        ElementReference shellEl,
        ElementReference viewportEl,
        ElementReference trackEl,
        ElementReference seedEl,
        object dotNetRef,
        double speed = 0.1)
    {
        var mod = await PopularCarouselModule();
        if (mod is null) return null;
        try
        {
            return await mod.InvokeAsync<IJSObjectReference?>(
                "create", shellEl, viewportEl, trackEl, seedEl, dotNetRef, new { speed });
        }
        catch { return null; }
    }

    public async Task<bool> PopularCarouselGetPaused(IJSObjectReference? handle)
    {
        if (handle is null) return false;
        try { return await handle.InvokeAsync<bool>("getInitialPaused"); }
        catch { return false; }
    }

    public async Task<bool> PopularCarouselSetPaused(IJSObjectReference? handle, bool paused)
    {
        if (handle is null) return paused;
        try { return await handle.InvokeAsync<bool>("setPaused", paused); }
        catch { return paused; }
    }

    public async Task PopularCarouselSetSpeed(IJSObjectReference? handle, double speed)
    {
        if (handle is null) return;
        try { await handle.InvokeVoidAsync("setSpeed", speed); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task PopularCarouselNext(IJSObjectReference? handle)
    {
        if (handle is null) return;
        try { await handle.InvokeVoidAsync("next"); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task PopularCarouselPrev(IJSObjectReference? handle)
    {
        if (handle is null) return;
        try { await handle.InvokeVoidAsync("prev"); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task PopularCarouselSyncCompare(IJSObjectReference? handle, IEnumerable<string> ids, bool isFull)
    {
        if (handle is null) return;
        try { await handle.InvokeVoidAsync("syncCompare", ids.ToArray(), isFull); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task PopularCarouselDispose(IJSObjectReference? handle)
    {
        if (handle is null) return;
        try
        {
            await handle.InvokeVoidAsync("destroy");
            await handle.DisposeAsync();
        }
        catch { /* نادیده گرفتن */ }
    }

    /* ---------------- کاروسل بی‌نهایت تجربهٔ مشتریان ---------------- */

    private IJSObjectReference? _storiesCarouselModule;

    private async Task<IJSObjectReference?> StoriesCarouselModule()
    {
        try
        {
            _storiesCarouselModule ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/stories-carousel.js?v=20261201-20");
            return _storiesCarouselModule;
        }
        catch { return null; }
    }

    public async Task<IJSObjectReference?> StoriesCarouselMount(
        ElementReference shellEl,
        ElementReference viewportEl,
        ElementReference trackEl,
        ElementReference seedEl,
        double speed = 0.05)
    {
        var mod = await StoriesCarouselModule();
        if (mod is null) return null;
        try
        {
            return await mod.InvokeAsync<IJSObjectReference?>(
                "create", shellEl, viewportEl, trackEl, seedEl, new { speed });
        }
        catch { return null; }
    }

    public async Task<bool> StoriesCarouselGetPaused(IJSObjectReference? handle)
    {
        if (handle is null) return false;
        try { return await handle.InvokeAsync<bool>("getInitialPaused"); }
        catch { return false; }
    }

    public async Task<bool> StoriesCarouselSetPaused(IJSObjectReference? handle, bool paused)
    {
        if (handle is null) return paused;
        try { return await handle.InvokeAsync<bool>("setPaused", paused); }
        catch { return paused; }
    }

    public async Task StoriesCarouselSetSpeed(IJSObjectReference? handle, double speed)
    {
        if (handle is null) return;
        try { await handle.InvokeVoidAsync("setSpeed", speed); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task StoriesCarouselNext(IJSObjectReference? handle)
    {
        if (handle is null) return;
        try { await handle.InvokeVoidAsync("next"); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task StoriesCarouselPrev(IJSObjectReference? handle)
    {
        if (handle is null) return;
        try { await handle.InvokeVoidAsync("prev"); }
        catch { /* نادیده گرفتن */ }
    }

    public async Task StoriesCarouselDispose(IJSObjectReference? handle)
    {
        if (handle is null) return;
        try
        {
            await handle.InvokeVoidAsync("destroy");
            await handle.DisposeAsync();
        }
        catch { /* نادیده گرفتن */ }
    }
}
