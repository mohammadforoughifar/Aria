// تعامل‌ها و پس‌زمینهٔ ویدیویی بخشِ احراز هویت (بدون وابستگی خارجی):
// 1) تغییر ارتفاع نرمِ کانتینر بین صفحه‌های /login ، /register و /forgot-password
// 2) جلوگیری از پوشانده شدن فیلد توسط کیبورد مجازی موبایل هنگام فوکوس
// 3) مدیریت کامل پس‌زمینهٔ <video> (منابع دسکتاپ/موبایل، fallback گرادیان نیمه‌شب،
//    vignette و color-grade از کانفیگ، visibilitychange، reduced-motion، saveData،
//    مسدودشدن autoplay و پاک‌سازی کامل هنگام خروج از صفحه‌های احراز هویت)

const activeCleanups = new WeakMap();
const activeBgCleanups = new WeakMap();

const DEFAULT_BG_CONFIG = {
  mode: 'video',
  posterPath: 'media/auth-bg-poster.jpg?v=20261201-17',
  videoWebmPath: 'media/auth-bg.webm?v=20261201-17',
  videoMp4Path: 'media/auth-bg.mp4?v=20261201-17',
  videoMobileMp4Path: 'media/auth-bg-mobile.mp4?v=20261201-17',
  mobileBreakpoint: 768,
  fallbackToDesktopOnMobile: true,
  overlay: {
    intensity: 0.92,
    centerDarkness: 0.72,
    midDarkness: 0.38,
    edgeVignette: 0.48,
    topBottomScrim: 0.30
  },
  colorGrade: {
    enabled: true,
    blendMode: 'color',
    opacity: 0.22,
    primaryColor: '#1E3A8A',
    secondaryColor: '#0284C7',
    accentGoldColor: '#F59E0B',
    goldOpacity: 0.16
  }
};

function clamp(v, min, max) {
  const n = Number(v);
  if (!Number.isFinite(n)) return min;
  return Math.min(max, Math.max(min, n));
}

function prefersReducedMotion() {
  try {
    return !!(typeof window !== 'undefined'
      && window.matchMedia
      && window.matchMedia('(prefers-reduced-motion: reduce)').matches);
  } catch {
    return false;
  }
}

function isSaveDataEnabled() {
  try {
    return !!(typeof navigator !== 'undefined'
      && navigator.connection
      && navigator.connection.saveData === true);
  } catch {
    return false;
  }
}

function normalizeAssetUrl(rawPath) {
  if (!rawPath || typeof rawPath !== 'string') return '';
  let p = rawPath.trim();
  if (!p) return '';
  if (/^https?:\/\//i.test(p)) return p;
  if (p.toLowerCase().startsWith('wwwroot/')) {
    p = p.slice('wwwroot/'.length);
  }
  p = p.replace(/^\/+/, '');
  try {
    return new URL(p, document.baseURI).toString();
  } catch {
    return p;
  }
}

async function probeMediaUrl(url, expectedPrefix, signal) {
  if (!url || typeof fetch !== 'function') return !!url;
  try {
    const res = await fetch(url, { method: 'HEAD', signal, credentials: 'same-origin' });
    if (res.status === 405 || res.status === 501) return true;
    if (!res.ok) return false;
    const ct = (res.headers.get('content-type') || '').toLowerCase();
    if (!ct) return true;
    if (ct.includes('text/html') || ct.includes('application/json') || ct.includes('text/plain')) return false;
    if (expectedPrefix && !ct.startsWith(expectedPrefix) && ct !== 'application/octet-stream' && ct !== 'application/mp4') return false;
    return true;
  } catch {
    return false;
  }
}

function releaseVideoElement(videoEl, clearPoster = false) {
  if (!videoEl) return;
  try { videoEl.pause(); } catch { }
  try { videoEl.removeAttribute('src'); } catch { }
  if (clearPoster) {
    try { videoEl.removeAttribute('poster'); } catch { }
  }
  try {
    const sources = videoEl.querySelectorAll ? videoEl.querySelectorAll('source') : [];
    for (const s of sources) {
      if (s.remove) s.remove();
      else if (s.parentNode) s.parentNode.removeChild(s);
    }
  } catch { }
  try {
    if (typeof videoEl.load === 'function') videoEl.load();
  } catch { }
}

function mergeBgConfig(raw) {
  const src = (raw && typeof raw === 'object') ? raw : {};
  const ovSrc = (src.overlay && typeof src.overlay === 'object') ? src.overlay : {};
  const grSrc = (src.colorGrade && typeof src.colorGrade === 'object') ? src.colorGrade : {};

  return {
    mode: typeof src.mode === 'string' && src.mode.trim() ? src.mode.trim().toLowerCase() : DEFAULT_BG_CONFIG.mode,
    posterPath: typeof src.posterPath === 'string' ? src.posterPath.trim() : DEFAULT_BG_CONFIG.posterPath,
    videoWebmPath: typeof src.videoWebmPath === 'string' ? src.videoWebmPath.trim() : DEFAULT_BG_CONFIG.videoWebmPath,
    videoMp4Path: typeof src.videoMp4Path === 'string' ? src.videoMp4Path.trim() : DEFAULT_BG_CONFIG.videoMp4Path,
    videoMobileMp4Path: typeof src.videoMobileMp4Path === 'string' ? src.videoMobileMp4Path.trim() : DEFAULT_BG_CONFIG.videoMobileMp4Path,
    mobileBreakpoint: clamp(src.mobileBreakpoint ?? DEFAULT_BG_CONFIG.mobileBreakpoint, 320, 1440),
    fallbackToDesktopOnMobile: src.fallbackToDesktopOnMobile !== false,
    overlay: {
      intensity: clamp(ovSrc.intensity ?? DEFAULT_BG_CONFIG.overlay.intensity, 0, 2),
      centerDarkness: clamp(ovSrc.centerDarkness ?? DEFAULT_BG_CONFIG.overlay.centerDarkness, 0, 0.98),
      midDarkness: clamp(ovSrc.midDarkness ?? DEFAULT_BG_CONFIG.overlay.midDarkness, 0, 0.95),
      edgeVignette: clamp(ovSrc.edgeVignette ?? DEFAULT_BG_CONFIG.overlay.edgeVignette, 0, 0.98),
      topBottomScrim: clamp(ovSrc.topBottomScrim ?? DEFAULT_BG_CONFIG.overlay.topBottomScrim, 0, 0.95)
    },
    colorGrade: {
      enabled: grSrc.enabled !== false,
      blendMode: typeof grSrc.blendMode === 'string' && grSrc.blendMode.trim() ? grSrc.blendMode.trim() : DEFAULT_BG_CONFIG.colorGrade.blendMode,
      opacity: clamp(grSrc.opacity ?? DEFAULT_BG_CONFIG.colorGrade.opacity, 0, 1),
      primaryColor: typeof grSrc.primaryColor === 'string' && grSrc.primaryColor.trim() ? grSrc.primaryColor.trim() : DEFAULT_BG_CONFIG.colorGrade.primaryColor,
      secondaryColor: typeof grSrc.secondaryColor === 'string' && grSrc.secondaryColor.trim() ? grSrc.secondaryColor.trim() : DEFAULT_BG_CONFIG.colorGrade.secondaryColor,
      accentGoldColor: typeof grSrc.accentGoldColor === 'string' && grSrc.accentGoldColor.trim() ? grSrc.accentGoldColor.trim() : DEFAULT_BG_CONFIG.colorGrade.accentGoldColor,
      goldOpacity: clamp(grSrc.goldOpacity ?? DEFAULT_BG_CONFIG.colorGrade.goldOpacity, 0, 1)
    }
  };
}

function applyBgVisualConfig(bgRootEl, gradeEl, cfg) {
  if (!bgRootEl || !bgRootEl.style) return;
  const ov = cfg.overlay;
  const mult = ov.intensity;
  bgRootEl.style.setProperty('--auth-overlay-center', clamp(ov.centerDarkness * mult, 0, 0.98).toFixed(3));
  bgRootEl.style.setProperty('--auth-overlay-mid', clamp(ov.midDarkness * mult, 0, 0.95).toFixed(3));
  bgRootEl.style.setProperty('--auth-overlay-edge', clamp(ov.edgeVignette * mult, 0, 0.98).toFixed(3));
  bgRootEl.style.setProperty('--auth-overlay-scrim', clamp(ov.topBottomScrim * mult, 0, 0.95).toFixed(3));

  const gr = cfg.colorGrade;
  bgRootEl.style.setProperty('--auth-grade-opacity', gr.opacity.toFixed(3));
  bgRootEl.style.setProperty('--auth-grade-primary', gr.primaryColor);
  bgRootEl.style.setProperty('--auth-grade-secondary', gr.secondaryColor);
  bgRootEl.style.setProperty('--auth-grade-gold', gr.accentGoldColor);
  bgRootEl.style.setProperty('--auth-grade-gold-opacity', gr.goldOpacity.toFixed(3));

  if (gradeEl) {
    gradeEl.hidden = !gr.enabled || gr.opacity <= 0;
    try { gradeEl.style.mixBlendMode = gr.blendMode; } catch { }
  }
}

function mountBackground(bgRootEl, videoEl, posterEl, gradeEl, configPath) {
  if (!bgRootEl) return;
  unmountBackground(bgRootEl);

  const ac = typeof AbortController !== 'undefined' ? new AbortController() : null;
  const signal = ac ? ac.signal : undefined;

  const state = {
    disposed: false,
    staticLocked: false,
    attachedSrc: '',
    cfg: mergeBgConfig(null),
    mqlMobile: null,
    mqlReduced: null,
    conn: null,
    onMobileChange: null,
    onReducedChange: null,
    onConnChange: null
  };

  const enterStaticMode = () => {
    state.staticLocked = true;
    state.attachedSrc = '';
    try {
      bgRootEl.classList.remove('is-video-ready');
      bgRootEl.classList.add('is-static');
    } catch { }
    releaseVideoElement(videoEl, false);
  };

  const shouldStayStatic = () =>
    state.staticLocked
    || state.cfg.mode === 'static'
    || prefersReducedMotion()
    || isSaveDataEnabled();

  const markVideoReady = () => {
    if (state.disposed || shouldStayStatic() || !state.attachedSrc) return;
    try {
      bgRootEl.classList.remove('is-static');
      bgRootEl.classList.add('is-video-ready');
    } catch { }
  };

  const tryPlayVideo = () => {
    if (state.disposed || !videoEl || !state.attachedSrc || shouldStayStatic() || document.hidden) return;
    try {
      videoEl.muted = true;
      videoEl.defaultMuted = true;
      videoEl.loop = true;
      videoEl.playsInline = true;
      if (typeof videoEl.play === 'function') {
        const res = videoEl.play();
        if (res && typeof res.then === 'function') {
          res.then(() => {
            if (!state.disposed && !shouldStayStatic() && videoEl && !videoEl.paused) {
              markVideoReady();
            }
          }).catch((err) => {
            if (state.disposed || document.hidden) return;
            // اگر مرورگر autoplay را مسدود کرده یا منبع نامعتبر بود، فقط poster/گرادیان ایستا بماند
            const name = err && err.name ? String(err.name) : '';
            if (name === 'AbortError') return;
            enterStaticMode();
          });
        }
      }
    } catch {
      enterStaticMode();
    }
  };

  const onVideoPlaying = () => markVideoReady();
  const onVideoTimeUpdate = () => {
    if (videoEl && !videoEl.paused && videoEl.currentTime > 0) {
      markVideoReady();
    }
  };

  const onVideoError = () => {
    if (state.disposed) return;
    state.attachedSrc = '';
    try { bgRootEl.classList.remove('is-video-ready'); } catch { }
    releaseVideoElement(videoEl, false);
  };

  const onVisibilityChange = () => {
    if (state.disposed || !videoEl) return;
    if (document.hidden) {
      try { videoEl.pause(); } catch { }
    } else if (state.attachedSrc && !shouldStayStatic()) {
      tryPlayVideo();
    }
  };

  if (videoEl) {
    videoEl.addEventListener('playing', onVideoPlaying);
    videoEl.addEventListener('timeupdate', onVideoTimeUpdate);
    videoEl.addEventListener('error', onVideoError);
  }
  document.addEventListener('visibilitychange', onVisibilityChange);

  const selectAndAttachVideo = async () => {
    if (state.disposed || !videoEl) return;
    if (shouldStayStatic()) {
      enterStaticMode();
      return;
    }

    const bp = state.cfg.mobileBreakpoint || 768;
    const isMobile = typeof window !== 'undefined' && window.innerWidth < bp;

    const rawCandidates = isMobile
      ? [
          { path: state.cfg.videoMobileMp4Path, type: 'video/mp4' },
          ...(state.cfg.fallbackToDesktopOnMobile
            ? [
                { path: state.cfg.videoWebmPath, type: 'video/webm' },
                { path: state.cfg.videoMp4Path, type: 'video/mp4' }
              ]
            : [])
        ]
      : [
          { path: state.cfg.videoWebmPath, type: 'video/webm' },
          { path: state.cfg.videoMp4Path, type: 'video/mp4' }
        ];

    const seen = new Set();
    let chosen = null;
    for (const c of rawCandidates) {
      const url = normalizeAssetUrl(c.path);
      if (!url || seen.has(url)) continue;
      seen.add(url);

      if (typeof videoEl.canPlayType === 'function') {
        const support = videoEl.canPlayType(c.type);
        if (!support) continue;
      }

      const ok = await probeMediaUrl(url, 'video/', signal);
      if (state.disposed || shouldStayStatic()) return;
      if (ok) {
        chosen = { url, type: c.type };
        break;
      }
    }

    if (state.disposed || shouldStayStatic()) return;

    if (!chosen) {
      // فایل ویدیو هنوز قرار داده نشده است — بدون خطا در پس‌زمینهٔ گرادیان نیمه‌شب می‌مانیم
      state.attachedSrc = '';
      try { bgRootEl.classList.remove('is-video-ready'); } catch { }
      releaseVideoElement(videoEl, false);
      return;
    }

    if (state.attachedSrc === chosen.url) {
      if (!document.hidden && videoEl.paused) tryPlayVideo();
      return;
    }

    state.attachedSrc = chosen.url;
    try { bgRootEl.classList.remove('is-video-ready', 'is-static'); } catch { }
    releaseVideoElement(videoEl, false);

    try {
      videoEl.muted = true;
      videoEl.defaultMuted = true;
      videoEl.loop = true;
      videoEl.playsInline = true;
      videoEl.setAttribute('muted', '');
      videoEl.setAttribute('playsinline', '');

      const sourceEl = document.createElement('source');
      sourceEl.src = chosen.url;
      sourceEl.type = chosen.type;
      sourceEl.addEventListener('error', onVideoError);
      videoEl.appendChild(sourceEl);
      videoEl.load();
      tryPlayVideo();
    } catch {
      onVideoError();
    }
  };

  const syncPosterFromConfig = async () => {
    if (state.disposed) return;
    const posterPath = state.cfg.posterPath;
    if (!posterPath) {
      if (posterEl) {
        try { posterEl.removeAttribute('src'); posterEl.style.display = 'none'; } catch { }
      }
      if (videoEl) {
        try { videoEl.removeAttribute('poster'); } catch { }
      }
      return;
    }

    const posterUrl = normalizeAssetUrl(posterPath);
    if (posterEl && posterEl.src === posterUrl && posterEl.complete && posterEl.naturalWidth > 0) {
      posterEl.style.display = '';
      if (videoEl && videoEl.poster !== posterUrl) {
        try { videoEl.poster = posterUrl; } catch { }
      }
      return;
    }

    const ok = await probeMediaUrl(posterUrl, 'image/', signal);
    if (state.disposed) return;
    if (ok) {
      if (posterEl) {
        try {
          if (posterEl.src !== posterUrl) posterEl.src = posterUrl;
          posterEl.style.display = '';
        } catch { }
      }
      if (videoEl) {
        try { videoEl.poster = posterUrl; } catch { }
      }
    } else {
      if (posterEl) {
        try { posterEl.style.display = 'none'; } catch { }
      }
      if (videoEl) {
        try { videoEl.removeAttribute('poster'); } catch { }
      }
    }
  };

  (async () => {
    try {
      const cfgUrl = normalizeAssetUrl(configPath || 'intro.config.json');
      if (cfgUrl && typeof fetch === 'function') {
        const res = await fetch(cfgUrl, { signal, credentials: 'same-origin' });
        if (res.ok) {
          const ct = (res.headers.get('content-type') || '').toLowerCase();
          if (!ct.includes('text/html')) {
            const parsed = await res.json();
            if (parsed && parsed.authBackground) {
              state.cfg = mergeBgConfig(parsed.authBackground);
            }
          }
        }
      }
    } catch {
      /* در صورت خطا یا لغو، تنظیمات پیش‌فرض امن اعمال می‌شود */
    }

    if (state.disposed) return;

    applyBgVisualConfig(bgRootEl, gradeEl, state.cfg);

    if (window.matchMedia) {
      const bpQuery = `(max-width: ${Math.max(319, state.cfg.mobileBreakpoint - 0.02)}px)`;
      state.mqlMobile = window.matchMedia(bpQuery);
      state.onMobileChange = () => {
        if (!state.disposed) selectAndAttachVideo();
      };
      if (state.mqlMobile.addEventListener) state.mqlMobile.addEventListener('change', state.onMobileChange);

      state.mqlReduced = window.matchMedia('(prefers-reduced-motion: reduce)');
      state.onReducedChange = () => {
        if (state.disposed) return;
        if (prefersReducedMotion()) enterStaticMode();
        else if (state.cfg.mode !== 'static' && !isSaveDataEnabled()) {
          state.staticLocked = false;
          selectAndAttachVideo();
        }
      };
      if (state.mqlReduced.addEventListener) state.mqlReduced.addEventListener('change', state.onReducedChange);
    }

    if (typeof navigator !== 'undefined' && navigator.connection && navigator.connection.addEventListener) {
      state.conn = navigator.connection;
      state.onConnChange = () => {
        if (state.disposed) return;
        if (isSaveDataEnabled()) enterStaticMode();
      };
      state.conn.addEventListener('change', state.onConnChange);
    }

    await syncPosterFromConfig();
    if (state.disposed) return;
    await selectAndAttachVideo();
  })();

  activeBgCleanups.set(bgRootEl, () => {
    state.disposed = true;
    if (ac) {
      try { ac.abort(); } catch { }
    }
    document.removeEventListener('visibilitychange', onVisibilityChange);
    if (videoEl) {
      videoEl.removeEventListener('playing', onVideoPlaying);
      videoEl.removeEventListener('timeupdate', onVideoTimeUpdate);
      videoEl.removeEventListener('error', onVideoError);
    }
    if (state.mqlMobile && state.onMobileChange && state.mqlMobile.removeEventListener) {
      state.mqlMobile.removeEventListener('change', state.onMobileChange);
    }
    if (state.mqlReduced && state.onReducedChange && state.mqlReduced.removeEventListener) {
      state.mqlReduced.removeEventListener('change', state.onReducedChange);
    }
    if (state.conn && state.onConnChange && state.conn.removeEventListener) {
      state.conn.removeEventListener('change', state.onConnChange);
    }
    releaseVideoElement(videoEl, true);
    try { bgRootEl.classList.remove('is-video-ready', 'is-static'); } catch { }
  });
}

function unmountBackground(bgRootEl) {
  if (!bgRootEl) return;
  const cleanup = activeBgCleanups.get(bgRootEl);
  if (cleanup) {
    cleanup();
    activeBgCleanups.delete(bgRootEl);
  }
}

export function mount(outerEl, innerEl, bgRootEl = null, videoEl = null, posterEl = null, gradeEl = null, configPath = 'intro.config.json') {
  if (!outerEl || !innerEl) return;
  unmount(outerEl, bgRootEl);

  const reduced = prefersReducedMotion();
  let lastHeight = 0;
  let rafId = 0;
  let clearTimer = 0;

  const syncHeight = (animate) => {
    const target = Math.ceil(innerEl.getBoundingClientRect().height);
    if (!target || Math.abs(target - lastHeight) < 1) return;

    if (!animate || reduced || lastHeight === 0) {
      outerEl.style.transition = 'none';
      outerEl.style.height = `${target}px`;
      lastHeight = target;
      requestAnimationFrame(() => {
        outerEl.style.height = '';
        outerEl.style.transition = '';
      });
      return;
    }

    outerEl.style.height = `${lastHeight}px`;
    void outerEl.offsetHeight;
    outerEl.style.transition = 'height 280ms cubic-bezier(0.22, 1, 0.36, 1)';
    outerEl.style.height = `${target}px`;
    lastHeight = target;
  };

  const onTransitionEnd = (e) => {
    if (e.target === outerEl && e.propertyName === 'height') {
      outerEl.style.height = '';
      outerEl.style.transition = '';
    }
  };
  outerEl.addEventListener('transitionend', onTransitionEnd);

  let ro = null;
  if (typeof ResizeObserver !== 'undefined') {
    ro = new ResizeObserver(() => {
      cancelAnimationFrame(rafId);
      rafId = requestAnimationFrame(() => {
        const current = Math.ceil(innerEl.getBoundingClientRect().height);
        if (!current) return;
        if (lastHeight === 0) {
          lastHeight = current;
          return;
        }
        if (Math.abs(current - lastHeight) >= 2) {
          syncHeight(true);
          clearTimeout(clearTimer);
          clearTimer = setTimeout(() => {
            outerEl.style.height = '';
            outerEl.style.transition = '';
          }, 340);
        }
      });
    });
    ro.observe(innerEl);
  }

  let kbTimer = 0;
  const onFocusIn = (e) => {
    const target = e.target;
    if (!target || !(target instanceof HTMLElement)) return;
    if (!target.matches('input, textarea, select')) return;

    const isTouchOrSmall =
      window.innerWidth <= 768 ||
      (window.matchMedia && window.matchMedia('(pointer: coarse)').matches);
    if (!isTouchOrSmall) return;

    clearTimeout(kbTimer);
    kbTimer = setTimeout(() => {
      try {
        target.scrollIntoView({
          behavior: reduced ? 'auto' : 'smooth',
          block: 'center',
          inline: 'nearest'
        });
      } catch { /* نادیده گرفتن */ }
    }, 240);
  };
  outerEl.addEventListener('focusin', onFocusIn, { passive: true });

  activeCleanups.set(outerEl, () => {
    cancelAnimationFrame(rafId);
    clearTimeout(clearTimer);
    clearTimeout(kbTimer);
    if (ro) ro.disconnect();
    outerEl.removeEventListener('transitionend', onTransitionEnd);
    outerEl.removeEventListener('focusin', onFocusIn);
    outerEl.style.height = '';
    outerEl.style.transition = '';
  });

  if (bgRootEl) {
    mountBackground(bgRootEl, videoEl, posterEl, gradeEl, configPath);
  }
}

export function unmount(outerEl, bgRootEl = null) {
  if (bgRootEl) {
    unmountBackground(bgRootEl);
  }
  if (!outerEl) return;
  const cleanup = activeCleanups.get(outerEl);
  if (cleanup) {
    cleanup();
    activeCleanups.delete(outerEl);
  }
}
