/* تعامل‌های سبکِ مرورگری — بدون هیچ وابستگی خارجی */
window.nw = {
  get: (key) => { try { return localStorage.getItem(key); } catch { return null; } },
  set: (key, value) => { try { localStorage.setItem(key, value); } catch { } },
  remove: (key) => { try { localStorage.removeItem(key); } catch { } },

  /* نشست (توکنِ ورود) در sessionStorage می‌نشیند، نه localStorage:
     با بستنِ مرورگر/تب پاک می‌شود و کاربر باید دوباره وارد شود؛
     ولی با تازه‌سازیِ همین صفحه پاک نمی‌شود. */
  sget: (key) => { try { return sessionStorage.getItem(key); } catch { return null; } },
  sset: (key, value) => { try { sessionStorage.setItem(key, value); } catch { } },
  sremove: (key) => { try { sessionStorage.removeItem(key); } catch { } },

  // Only the login identifier is kept by the app. Password storage is delegated
  // to the browser's password manager after a successful, opted-in login.
  loginFields: () => {
    const username = document.getElementById('login-identifier');
    const password = document.getElementById('login-password');
    return username && password ? { identifier: username.value, password: password.value } : null;
  },
  offerPasswordSave: (identifier, password) => {
    try {
      if (!window.isSecureContext || !window.PasswordCredential || !navigator.credentials?.store) return;
      const credential = new PasswordCredential({ id: identifier, password });
      // A browser may decline, prompt asynchronously, or not support this API.
      // Never block the completed login on a password-manager prompt.
      Promise.resolve(navigator.credentials.store(credential)).catch(() => {});
    } catch { /* Normal login still succeeds without password-manager support. */ }
  },

  /* --- فاوآیکونِ داینامیک ---------------------------------------------------
     لوگویی که مدیر در تنظیماتِ فروشگاه بارگذاری می‌کند، همان آیکونِ تبِ
     مرورگر می‌شود. اگر نشانی تهی باشد، فاوآیکونِ پیش‌فرضِ سایت برمی‌گردد.
     نوعِ فایل از پسوند حدس زده می‌شود تا مرورگر آن را درست بخواند.        */
  setFavicon: (url) => {
    try {
      const href = url ? new URL(url, document.baseURI).href : new URL('favicon.png', document.baseURI).href;

      const ext = (href.split('?')[0].split('.').pop() || '').toLowerCase();
      const type = ext === 'svg' ? 'image/svg+xml'
        : ext === 'ico' ? 'image/x-icon'
        : ext === 'webp' ? 'image/webp'
        : ext === 'avif' ? 'image/avif'
        : ext === 'gif' ? 'image/gif'
        : 'image/png';

      // پیوندهایِ آیکونِ قبلی حذف می‌شوند تا مرورگر یکی را قفل نکند.
      document.querySelectorAll('link[rel~="icon"], link[rel="apple-touch-icon"]')
        .forEach(el => el.remove());

      const link = document.createElement('link');
      link.rel = 'icon';
      link.type = type;
      link.href = href;
      document.head.appendChild(link);

      const touch = document.createElement('link');
      touch.rel = 'apple-touch-icon';
      touch.href = href;
      document.head.appendChild(touch);

      return true;
    } catch { return false; }
  },

  copy: async (text) => {
    try {
      if (navigator.clipboard && window.isSecureContext) {
        await navigator.clipboard.writeText(text);
        return true;
      }
      const ta = document.createElement('textarea');
      ta.value = text;
      ta.style.position = 'fixed';
      ta.style.opacity = '0';
      document.body.appendChild(ta);
      ta.select();
      const ok = document.execCommand('copy');
      document.body.removeChild(ta);
      return ok;
    } catch { return false; }
  },

  /* جایگزینیِ مقدارِ ورودی + بردنِ مکان‌نما به آخر (ورودیِ مبلغ) */
  setInputValue: (id, value) => {
    try {
      const el = document.getElementById(id);
      if (!el) return;
      if (el.value === value) return;
      el.value = value;
      if (document.activeElement === el) {
        const end = value.length;
        el.setSelectionRange(end, end);
      }
    } catch (e) { }
  },

  focusById: (id) => {
    try {
      const el = document.getElementById(id);
      if (el) el.focus();
    } catch (e) { }
  },
  scrollToId: (id) => {
    try {
      const el = document.getElementById(id);
      if (el && el.scrollIntoView) el.scrollIntoView({ behavior: 'smooth', block: 'start' });
    } catch (e) { }
  },
  scrollTop: () => { try { window.scrollTo({ top: 0, behavior: 'smooth' }); } catch { } },
  scrollElToEnd: (id) => {
    try {
      const el = document.getElementById(id);
      if (el) el.scrollTo({ top: el.scrollHeight, behavior: 'smooth' });
    } catch { }
  },

  clearIntroBootFlags: () => {
    try {
      document.documentElement.classList.remove('im-boot-pending', 'im-boot-reduced', 'im-lock');
    } catch { }
  },

  /* اسکرولِ نرم به یک بخش */
  scrollTo: (selector, offset) => {
    try {
      const el = document.querySelector(selector);
      if (!el) return;
      const top = el.getBoundingClientRect().top + window.scrollY - (offset || 80);
      window.scrollTo({ top: Math.max(0, top), behavior: 'smooth' });
    } catch (e) { }
  },

  /* اگر کاربر پایین‌تر از یک بخش باشد، نرم به بالایِ آن برمی‌گردد */
  scrollToIfNeeded: (selector, offset) => {
    try {
      const el = document.querySelector(selector);
      if (!el) return;
      const top = el.getBoundingClientRect().top + window.scrollY - (offset || 80);
      if (window.scrollY > top) window.scrollTo({ top: Math.max(0, top), behavior: 'smooth' });
    } catch (e) { }
  },

  /* پوستهٔ پنل خودش اسکرول دارد (.dash__content)؛ مرورگر هنگامِ تغییرِ مسیر
     فقط اسکرولِ سند را صفر می‌کند، پس این یکی را باید خودمان برگردانیم. */
  scrollPanelTop: () => {
    try {
      const el = document.querySelector('.dash__content');
      if (el) el.scrollTop = 0;
    } catch (e) { }
  },

  /* هدرِ چسبان: وقتی صفحه اسکرول می‌خورد، خطِ زیر هدر ظاهر می‌شود */
  watchScroll: (selector, className) => {
    const el = document.querySelector(selector);
    if (!el) return;
    const apply = () => el.classList.toggle(className, window.scrollY > 6);
    apply();
    window.addEventListener('scroll', apply, { passive: true });
  },

  /* بستنِ پاپ‌آپ با کلیک یا انتقالِ فوکوس به بیرون از ظرفِ هدف */
  _outsideSeq: 0,
  _outsideMap: {},
  registerClickOutside: (rootEl, dotNetRef, methodName) => {
    try {
      if (!rootEl || !dotNetRef) return 0;
      const id = ++window.nw._outsideSeq;
      const check = (ev) => {
        try {
          const target = ev && ev.target;
          if (!rootEl || !rootEl.isConnected) return;
          if (target && rootEl.contains(target)) return;
          dotNetRef.invokeMethodAsync(methodName).catch(() => { });
        } catch (e) { }
      };
      document.addEventListener('pointerdown', check, { passive: true });
      document.addEventListener('focusin', check, { passive: true });
      window.nw._outsideMap[id] = check;
      return id;
    } catch (e) { return 0; }
  },
  unregisterClickOutside: (id) => {
    try {
      const fn = window.nw._outsideMap && window.nw._outsideMap[id];
      if (!fn) return;
      document.removeEventListener('pointerdown', fn);
      document.removeEventListener('focusin', fn);
      delete window.nw._outsideMap[id];
    } catch (e) { }
  },

  scrollActiveIntoView: (containerEl, selector) => {
    try {
      if (!containerEl) return;
      const active = containerEl.querySelector(selector || '.is-active');
      if (active && active.scrollIntoView) {
        active.scrollIntoView({ block: 'nearest' });
      }
    } catch (e) { }
  },
};

/* --------------------------------------------------------------------------
   حالتِ تاریک — اعمالِ زودهنگام تا هنگامِ بارگیریِ WASM چشمکِ سفید نزند
   -------------------------------------------------------------------------- */
(function () {
  var KEY = "nw-theme";
  function current() {
    var saved = null;
    try { saved = localStorage.getItem(KEY); } catch (e) { }
    if (saved === "dark" || saved === "light") return saved;
    /* پیش‌فرضِ سایت روشن است (پس‌زمینهٔ سفید)؛ تا وقتی کاربر چیزی انتخاب
       نکرده، تنظیمِ سیستم‌عامل را نادیده می‌گیریم. */
    return "light";
  }
  function apply(t) {
    document.documentElement.setAttribute("data-theme", t);
  }
  apply(current());

  window.nw.isDark = function () { return current() === "dark"; };
  /* ترجیحِ «کاهشِ حرکت» — خودبسنده نوشته شده تا به حوزهٔ دیگری
     وابسته نباشد (بلِیزر خیلی زود و پیش از تعریفِ بقیه صدایش می‌زند). */
  window.nw.reduceMotion = function () {
    return !!(window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches);
  };
  window.nw.setTheme = function (t) {
    try { localStorage.setItem(KEY, t); } catch (e) { }
    apply(t);
  };
  window.nw.toggleTheme = function () {
    var next = current() === "dark" ? "light" : "dark";
    window.nw.setTheme(next);
    return next;
  };
})();

/* =====================================================================
   دیاگرامِ اکوسیستم — سه کارِ کوچک که در CSS انجام‌شدنی نیست:
     ۱) تشخیصِ دیده‌شدن (IntersectionObserver) برای آغازِ انیمیشن و توقفِ حلقه‌ها
     ۲) هم‌ترازیِ عمق با اشاره‌گر (parallax) با نرم‌سازیِ lerp
     ۳) محاسبهٔ مسیرِ اتصال‌ها بر اساسِ مختصاتِ واقعیِ کارت‌ها
   ===================================================================== */
(function () {
  const reduceMotion = () =>
    window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  /* ---------- ۱) دیده‌شدن ---------- */
  function observeVisibility(el) {
    if (!el || !('IntersectionObserver' in window)) { el && el.classList.add('is-visible'); return; }
    const io = new IntersectionObserver((entries) => {
      entries.forEach((e) => {
        el.classList.toggle('is-visible', e.isIntersecting);
        // حلقه‌هایِ بی‌پایان فقط وقتی بخش در دید است اجرا می‌شوند
        el.classList.toggle('is-paused', !e.isIntersecting);
      });
    }, { threshold: 0.15 });
    io.observe(el);
    return io;
  }

  /* ---------- ۲) هم‌ترازی با اشاره‌گر ---------- */
  function initParallax(el, max) {
    if (!el) return () => { };
    if (reduceMotion() || !window.matchMedia('(hover: hover) and (pointer: fine)').matches) {
      el.classList.add('is-autosway');
      return () => { };
    }
    let tx = 0, ty = 0, cx = 0, cy = 0, raf = 0, running = true;

    const onMove = (e) => {
      const r = el.getBoundingClientRect();
      // بازهٔ ‎[-1, 1]‎ از مرکزِ بخش
      tx = ((e.clientX - (r.left + r.width / 2)) / (r.width / 2));
      ty = ((e.clientY - (r.top + r.height / 2)) / (r.height / 2));
      tx = Math.max(-1, Math.min(1, tx));
      ty = Math.max(-1, Math.min(1, ty));
    };
    const tick = () => {
      if (!running) return;
      // نرم‌سازی: هر قدم ۸٪ به مقدارِ هدف نزدیک می‌شویم
      cx += (tx - cx) * 0.08;
      cy += (ty - cy) * 0.08;
      el.style.setProperty('--px', (cx * max).toFixed(2) + 'px');
      el.style.setProperty('--py', (cy * max).toFixed(2) + 'px');
      raf = requestAnimationFrame(tick);
    };
    const onLeave = () => { tx = 0; ty = 0; };

    window.addEventListener('pointermove', onMove, { passive: true });
    window.addEventListener('pointerleave', onLeave, { passive: true });
    raf = requestAnimationFrame(tick);

    return () => {
      running = false;
      cancelAnimationFrame(raf);
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerleave', onLeave);
    };
  }


/* ------------------- سگمنت‌کنترل: تبِ فعال دیده شود -------------------
   در موبایل، سه تب در یک ردیف جا نمی‌شوند و نوارِ .seg افقی می‌لغزد؛ اما
   تبِ فعال ممکن بود بیرون از کادر بمانَد (مثلاً «درخواستِ نمایندگی»). این
   تابع نوار را کمی می‌لغزاند تا تبِ فعال وسطِ کادر بیاید. محاسبه نسبی است،
   پس با RTL و مرورگرهایِ مختلف درست کار می‌کند. */
/* فاصلهٔ کادر تا بالا/پایینِ پنجره — برایِ باز کردنِ تقویم به سمتِ بالا وقتی
   جایِ کافی زیرِ کادر نیست (مثلاً داخلِ modal، دورِ ۶۴). */
window.nw.rect = function (el) {
  if (!el) return null;
  var r = el.getBoundingClientRect();
  // «safeTop» = پایینِ هدرِ چسبان (اگر باشد). تقویم نباید زیرِ هدر باز شود،
  // وگرنه ردیف‌هایِ بالایش پشتِ نوار پنهان می‌مانَد (دورِ ۶۹).
  var head = document.querySelector('.site-header, .dash-head, .topbar, header');
  var safeTop = 0;
  if (head && !el.closest('.backdrop')) {
    var hr = head.getBoundingClientRect();
    if (hr.height > 0 && hr.top <= 1) safeTop = hr.bottom;   // فقط وقتی چسبیده است
  }

  // کادرِ برشیِ نزدیک‌ترین نیا(Nیا)یی که اسکرول/پنهان‌سازی دارد (مثلاً بدنهٔ modal)
  var clipTop = 0, clipBottom = window.innerHeight;
  var n = el.parentElement;
  while (n && n !== document.body && n !== document.documentElement) {
    var cs = getComputedStyle(n);
    if (/(auto|scroll|hidden|clip)/.test(cs.overflowY)) {
      var nr = n.getBoundingClientRect();
      clipTop = Math.max(clipTop, nr.top);
      clipBottom = Math.min(clipBottom, nr.bottom);
    }
    // لایهٔ fixed پنجره از نیاهای پشت آن بریده نمی‌شود.
    if (n.classList.contains('backdrop')) break;
    n = n.parentElement;
  }

  return {
    top: r.top, bottom: r.bottom, height: r.height,
    vh: window.innerHeight, safeTop: safeTop,
    clipTop: clipTop, clipBottom: clipBottom
  };
};

// در modal کوتاه، کادر گاهی وسطِ ناحیهٔ اسکرول است و هیچ سمتِ آن جا ندارد.
// فقط هنگام باز کردن، آن را نزدیک یکی از لبه‌ها می‌بریم تا تقویم قابل استفاده شود.
window.nw.pickerPrepare = function (el) {
  if (!el || !el.closest('.backdrop')) return;
  var body = el.closest('.modal__body');
  if (!body) return;
  var r = window.nw.rect(el);
  var top = Math.max(r.safeTop, r.clipTop) + 6;
  var bottom = Math.min(r.vh, r.clipBottom) - 12;
  if (Math.max(bottom - r.bottom - 7, r.top - top - 7) >= 160) return;
  // اول نزدیکِ لبهٔ بالا و اگر اسکرول ممکن نبود، نزدیکِ لبهٔ پایین.
  body.scrollTop += r.top - top - 2;
  r = window.nw.rect(el);
  if (Math.max(bottom - r.bottom - 7, r.top - top - 7) < 160)
    body.scrollTop += r.bottom - bottom + 2;
};

/* --------------------------------------------------------------------------
   پرکردن/بستنِ تقویمِ شمسی با اسکرول (دورِ ۶۹)
   پیش‌تر تقویم فقط لحظهٔ باز شدن جا می‌گرفت؛ با اسکرول، کادرِ تاریخ جابه‌جا
   می‌شد ولی تقویم رویِ همان تصمیمِ اول می‌ماند و از کادرِ دید بیرون می‌زد.
   حالا هر اسکرول/تغییرِ اندازه (با rAF، یک‌بار در فریم) به کامپوننت خبر
   داده می‌شود تا دوباره اندازه بگیرد یا ببندد.
   -------------------------------------------------------------------------- */
window.nw.pickerWatch = function (dotnet) {
  window.nw._pickerDotnet = dotnet;
  if (window.nw._pickerScroll) return;

  var pending = false;
  window.nw._pickerScroll = function (event) {
    // اسکرولِ محتوای خودِ تقویم جایِ کادر را تغییر نمی‌دهد.
    if (event.type === 'scroll' && event.target instanceof Element && event.target.closest('.jdp__pop')) return;
    if (pending) return;
    pending = true;
    requestAnimationFrame(function () {
      pending = false;
      var d = window.nw._pickerDotnet;
      if (d) { try { d.invokeMethodAsync('OnViewportChanged'); } catch (e) { } }
    });
  };

  // capture: اسکرولِ کادرهایِ داخلی (مثلِ بدنهٔ modal) هم گرفته شود
  window.addEventListener('scroll', window.nw._pickerScroll, { passive: true, capture: true });
  window.addEventListener('resize', window.nw._pickerScroll, { passive: true });
};

window.nw.pickerUnwatch = function () {
  window.nw._pickerDotnet = null;
  if (!window.nw._pickerScroll) return;
  window.removeEventListener('scroll', window.nw._pickerScroll, { capture: true });
  window.removeEventListener('resize', window.nw._pickerScroll);
  window.nw._pickerScroll = null;
};

window.ariaSegIntoView = function () {
  document.querySelectorAll('.seg').forEach(function (seg) {
    var active = seg.querySelector('.seg__btn.is-active');
    if (!active) return;
    var box = seg.getBoundingClientRect();
    var tab = active.getBoundingClientRect();
    if (tab.left >= box.left && tab.right <= box.right) return;   // از قبل دیده می‌شود
    seg.scrollLeft += (tab.left - box.left) - (box.width - tab.width) / 2;
  });
};

})();

/* جست‌وجوی متنِ قابل‌دیدنِ صفحهٔ فعلی؛ مقدارِ فرم‌ها هرگز خوانده یا ارسال نمی‌شود. */
window.nw.pageSearch = (() => {
  let targets = [];
  function norm(s) {
    return (s || '').toLowerCase().replace(/[\u064b-\u065f\u0670\u0640]/g, '')
      .replace(/[يىئ]/g, 'ی').replace(/ك/g, 'ک').replace(/[أإآ]/g, 'ا')
      .replace(/ؤ/g, 'و').replace(/ة/g, 'ه')
      .replace(/[۰-۹]/g, c => String(c.charCodeAt(0) - 1776))
      .replace(/[٠-٩]/g, c => String(c.charCodeAt(0) - 1632))
      .replace(/[\s\u200c\u200d]+/g, ' ').trim();
  }
  return {
    find(query) {
      targets = [];
      const root = document.querySelector('main');
      const q = norm(query);
      if (!root || q.length < 2) return [];
      const words = q.split(' ').filter(Boolean), results = [], seen = new Set();
      const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
      let node, count = 0;
      while ((node = walker.nextNode()) && count++ < 6000 && results.length < 8) {
        const el = node.parentElement;
        if (!el || el.closest('script,style,noscript,textarea,select,option,[hidden],[aria-hidden="true"]')) continue;
        const style = getComputedStyle(el);
        if (style.display === 'none' || style.visibility === 'hidden' || !el.getClientRects().length) continue;
        const ownText = (node.nodeValue || '').replace(/\s+/g, ' ').trim();
        if (!ownText) continue;
        const block = el.closest('h1,h2,h3,h4,p,li,td,th,dt,dd,label');
        const target = block || el;
        // Combine inline spans inside a heading/paragraph so phrases spanning markup also match.
        const text = (block ? block.innerText : ownText).replace(/\s+/g, ' ').trim();
        const normalized = norm(text);
        if (!normalized || !(normalized.includes(q) || words.every(w => normalized.includes(w)))) continue;
        if (seen.has(normalized)) continue;
        seen.add(normalized);
        targets.push(target);
        results.push({ index: targets.length - 1, text: text.length > 180 ? text.slice(0, 180) + '…' : text });
      }
      return results;
    },
    go(index) {
      const el = targets[index];
      if (!el || !el.isConnected) return false;
      el.scrollIntoView({ behavior: 'smooth', block: 'center' });
      return true;
    }
  };
})();
