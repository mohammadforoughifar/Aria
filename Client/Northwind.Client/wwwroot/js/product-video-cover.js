/* کاور ویدیویی پس‌زمینه برای معرفی محصولات (بدون Three.js، بدون GSAP، سبک و دسترس‌پذیر)
   امکانات:
     - پخش خودکار لوپِ بی‌صدا از ویدیوی آماده (.webm سپس .mp4) با پوستر و fallback گرادیان آبی تیره
     - رعایت navigator.connection.saveData و prefers-reduced-motion (فقط poster ایستا بدون پخش ویدیو)
     - توقف هنگام خروج از دید (IntersectionObserver) یا پنهان‌شدن تب (visibilitychange)
     - هاورِ بزرگ‌نمایی ملایم (scale ~1.02) و پارالاکس ظریف با ماوس
     - شروع تک‌کلیکیِ ویدیوی محصول در فاز capture و آزادسازی کامل منابع ویدیوی کاور */

const instances = new WeakMap();

const DEFAULT_COVER_PATHS = {
  webmPath: 'media/product-cover.webm',
  mp4Path: 'media/product-cover.mp4',
  posterPath: 'media/product-cover-poster.jpg',
  gifFallbackPath: 'media/product-cover.gif'
};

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

function canUseHoverParallax() {
  try {
    return !!(typeof window !== 'undefined'
      && window.matchMedia
      && window.matchMedia('(hover: hover) and (pointer: fine)').matches);
  } catch {
    return false;
  }
}

function resolveStage(el) {
  if (!el) return null;
  if (el.classList && el.classList.contains('pvc-stage')) return el;
  return el.closest ? el.closest('.pvc-stage') : null;
}

function releaseBgVideo(bgVideo) {
  if (!bgVideo) return;
  try { bgVideo.pause(); } catch { }
  try { bgVideo.removeAttribute('autoplay'); } catch { }
  try { bgVideo.removeAttribute('src'); } catch { }
  try {
    const sources = bgVideo.querySelectorAll ? bgVideo.querySelectorAll('source') : [];
    for (const s of sources) {
      if (s.remove) s.remove();
      else if (s.parentNode) s.parentNode.removeChild(s);
    }
  } catch { }
  try {
    if (typeof bgVideo.load === 'function') bgVideo.load();
  } catch { }
  try {
    if (bgVideo.classList) bgVideo.classList.remove('is-ready');
  } catch { }
}

function releaseGifFallback(inst) {
  if (!inst || !inst.gifEl) return;
  try { inst.gifEl.removeAttribute('src'); } catch { }
  try {
    if (inst.gifEl.remove) inst.gifEl.remove();
    else if (inst.gifEl.parentNode) inst.gifEl.parentNode.removeChild(inst.gifEl);
  } catch { }
  inst.gifEl = null;
}

function activateGifFallback(inst) {
  if (!inst || inst.disposed || inst.clicked || inst.staticOnly || inst.hasPlayed || inst.gifEl) return;
  const gifPath = (inst.options && inst.options.gifFallbackPath) || DEFAULT_COVER_PATHS.gifFallbackPath;
  if (!gifPath || !inst.mediaLayer || typeof document === 'undefined' || typeof document.createElement !== 'function') return;
  try {
    const img = document.createElement('img');
    img.className = 'pvc-bg-gif';
    img.alt = '';
    img.setAttribute('aria-hidden', 'true');
    img.onerror = () => { try { img.style.display = 'none'; } catch { } };
    img.src = gifPath;
    inst.mediaLayer.appendChild(img);
    inst.gifEl = img;
  } catch { }
}

function setupBgVideo(inst) {
  const { stageEl, bgVideo, mediaLayer } = inst;
  if (!bgVideo) return;

  const isStaticOnly = () => isSaveDataEnabled() || prefersReducedMotion();

  const applyStaticMode = () => {
    inst.staticOnly = true;
    try { stageEl.classList.add('is-static-only'); } catch { }
    releaseBgVideo(bgVideo);
    releaseGifFallback(inst);
  };

  if (isStaticOnly()) {
    applyStaticMode();
    return;
  }

  const onPlaying = () => {
    if (inst.disposed || inst.clicked || inst.staticOnly) return;
    inst.hasPlayed = true;
    releaseGifFallback(inst);
    try { bgVideo.classList.add('is-ready'); } catch { }
  };

  const onSourceError = () => {
    if (inst.disposed) return;
    // اگر منبع‌ها موجود نباشند یا مرورگر کدک را نپذیرد، به انیمیشن GIF پشتیبان یا پوستر سوئیچ می‌کنیم
    if (bgVideo.networkState === 3 || !inst.hasPlayed) {
      try { bgVideo.classList.remove('is-ready'); } catch { }
      activateGifFallback(inst);
    }
  };

  bgVideo.addEventListener('playing', onPlaying);
  bgVideo.addEventListener('error', onSourceError);

  const sources = bgVideo.querySelectorAll ? Array.from(bgVideo.querySelectorAll('source')) : [];
  const lastSource = sources.length ? sources[sources.length - 1] : null;
  if (lastSource) {
    lastSource.addEventListener('error', onSourceError);
  }

  inst.tryPlay = () => {
    if (inst.disposed || inst.clicked || inst.paused || !inst.inView || inst.tabHidden) return;
    if (isStaticOnly()) {
      applyStaticMode();
      return;
    }
    try {
      bgVideo.muted = true;
      bgVideo.defaultMuted = true;
      if (typeof bgVideo.play === 'function') {
        const res = bgVideo.play();
        if (res && typeof res.then === 'function') {
          res.then(() => {
            if (!inst.disposed && !inst.clicked && !bgVideo.paused) {
              inst.hasPlayed = true;
              try { bgVideo.classList.add('is-ready'); } catch { }
            }
          }).catch(() => {
            // مسدود شدن autoplay توسط مرورگر: پوستر به‌صورت پیش‌فرض بدون خطا نمایش داده می‌شود
          });
        }
      }
    } catch { }
  };

  inst.pauseBg = () => {
    try {
      if (typeof bgVideo.pause === 'function') bgVideo.pause();
    } catch { }
  };

  // اگر فایل ویدیو پیش از init شروع به پخش کرده باشد، فوراً نمایش داده شود
  if (!bgVideo.paused && bgVideo.readyState >= 2) {
    onPlaying();
  } else {
    inst.tryPlay();
  }

  // گوش دادن به تغییر تنظیمات سیستم برای reduced-motion
  let mql = null;
  const onMotionChange = (e) => {
    if (e && e.matches) {
      applyStaticMode();
      if (mediaLayer) {
        mediaLayer.style.removeProperty('--pvc-px');
        mediaLayer.style.removeProperty('--pvc-py');
      }
    }
  };
  try {
    if (typeof window !== 'undefined' && window.matchMedia) {
      mql = window.matchMedia('(prefers-reduced-motion: reduce)');
      if (typeof mql.addEventListener === 'function') {
        mql.addEventListener('change', onMotionChange);
      }
    }
  } catch { }

  inst.cleanups.push(() => {
    bgVideo.removeEventListener('playing', onPlaying);
    bgVideo.removeEventListener('error', onSourceError);
    if (lastSource) lastSource.removeEventListener('error', onSourceError);
    if (mql && typeof mql.removeEventListener === 'function') {
      mql.removeEventListener('change', onMotionChange);
    }
  });
}

function setupHoverParallax(inst) {
  const { stageEl, mediaLayer } = inst;
  if (!stageEl || !mediaLayer) return;
  if (inst.staticOnly || prefersReducedMotion() || isSaveDataEnabled() || !canUseHoverParallax()) return;

  const MAX_OFFSET_PX = 7;
  let targetX = 0;
  let targetY = 0;
  let curX = 0;
  let curY = 0;
  let rafId = 0;

  const tick = () => {
    rafId = 0;
    if (inst.disposed || inst.clicked) return;

    curX += (targetX - curX) * 0.14;
    curY += (targetY - curY) * 0.14;

    const doneX = Math.abs(targetX - curX) <= 0.02;
    const doneY = Math.abs(targetY - curY) <= 0.02;
    if (doneX) curX = targetX;
    if (doneY) curY = targetY;

    mediaLayer.style.setProperty('--pvc-px', `${curX.toFixed(2)}px`);
    mediaLayer.style.setProperty('--pvc-py', `${curY.toFixed(2)}px`);

    if (!doneX || !doneY) {
      rafId = requestAnimationFrame(tick);
    }
  };

  const schedule = () => {
    if (!rafId && typeof requestAnimationFrame === 'function') {
      rafId = requestAnimationFrame(tick);
    }
  };

  const onPointerMove = (e) => {
    if (inst.disposed || inst.clicked || inst.paused) return;
    if (e.pointerType && e.pointerType !== 'mouse') return;
    const rect = stageEl.getBoundingClientRect();
    if (!rect || rect.width <= 0 || rect.height <= 0) return;

    const nx = ((e.clientX - rect.left) / rect.width - 0.5) * 2;
    const ny = ((e.clientY - rect.top) / rect.height - 0.5) * 2;
    targetX = Math.max(-1, Math.min(1, nx)) * -MAX_OFFSET_PX;
    targetY = Math.max(-1, Math.min(1, ny)) * -MAX_OFFSET_PX;
    schedule();
  };

  const onPointerLeave = () => {
    targetX = 0;
    targetY = 0;
    schedule();
  };

  stageEl.addEventListener('pointermove', onPointerMove, { passive: true });
  stageEl.addEventListener('pointerleave', onPointerLeave, { passive: true });

  inst.cleanups.push(() => {
    if (rafId && typeof cancelAnimationFrame === 'function') {
      cancelAnimationFrame(rafId);
      rafId = 0;
    }
    stageEl.removeEventListener('pointermove', onPointerMove);
    stageEl.removeEventListener('pointerleave', onPointerLeave);
    try {
      mediaLayer.style.removeProperty('--pvc-px');
      mediaLayer.style.removeProperty('--pvc-py');
    } catch { }
  });
}

function setupLifecycleObservers(inst) {
  const { stageEl } = inst;
  inst.inView = true;
  inst.tabHidden = typeof document !== 'undefined' ? !!document.hidden : false;

  const syncPlayback = () => {
    if (inst.disposed || inst.clicked || inst.staticOnly) return;
    if (inst.inView && !inst.tabHidden && !inst.paused) {
      if (inst.tryPlay) inst.tryPlay();
    } else {
      if (inst.pauseBg) inst.pauseBg();
    }
  };

  let io = null;
  if (typeof IntersectionObserver !== 'undefined') {
    io = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (entry.target !== stageEl) continue;
        inst.inView = entry.isIntersecting;
        syncPlayback();
      }
    }, { threshold: 0.08 });
    io.observe(stageEl);
  }

  const onVisibility = () => {
    inst.tabHidden = typeof document !== 'undefined' ? !!document.hidden : false;
    syncPlayback();
  };

  if (typeof document !== 'undefined' && typeof document.addEventListener === 'function') {
    document.addEventListener('visibilitychange', onVisibility);
  }

  inst.cleanups.push(() => {
    if (io) io.disconnect();
    if (typeof document !== 'undefined' && typeof document.removeEventListener === 'function') {
      document.removeEventListener('visibilitychange', onVisibility);
    }
  });
}

function setupSingleClickPlayback(inst) {
  const { stageEl, bgVideo } = inst;
  const frameEl = stageEl && stageEl.closest ? stageEl.closest('.pvc-frame') : null;

  const startPlayerVideoSynchronously = () => {
    if (!frameEl) return;
    frameEl.classList.add('is-playing');
    const playerVideo = frameEl.querySelector('video.pvc-video');
    if (playerVideo && playerVideo !== bgVideo && playerVideo.paused && typeof playerVideo.play === 'function') {
      try {
        const res = playerVideo.play();
        if (res && typeof res.catch === 'function') res.catch(() => { });
      } catch { }
    }
  };

  const onCaptureClick = () => {
    if (inst.disposed || inst.clicked) return;
    inst.clicked = true;
    startPlayerVideoSynchronously();
    releaseBgVideo(bgVideo);
    releaseGifFallback(inst);
  };

  stageEl.addEventListener('click', onCaptureClick, { capture: true });

  inst.triggerClick = () => {
    if (inst.disposed) return;
    inst.clicked = true;
    startPlayerVideoSynchronously();
    releaseBgVideo(bgVideo);
    releaseGifFallback(inst);
  };

  inst.cleanups.push(() => {
    stageEl.removeEventListener('click', onCaptureClick, { capture: true });
  });
}

export function init(el, options = {}) {
  const stageEl = resolveStage(el);
  if (!stageEl) return false;
  dispose(stageEl);

  const mediaLayer = stageEl.querySelector ? stageEl.querySelector('.pvc-media-layer') : null;
  const bgVideo = stageEl.querySelector ? stageEl.querySelector('video.pvc-bg-video') : null;

  // اعمال مسیرهای پیکربندی‌شده در صورت ارسال از کانفیگ
  if (bgVideo && options) {
    const posterPath = options.posterPath || DEFAULT_COVER_PATHS.posterPath;
    if (posterPath && bgVideo.getAttribute && !bgVideo.getAttribute('poster')) {
      bgVideo.setAttribute('poster', posterPath);
    }
  }

  const inst = {
    stageEl,
    mediaLayer,
    bgVideo,
    options,
    disposed: false,
    clicked: false,
    paused: false,
    staticOnly: false,
    hasPlayed: false,
    inView: true,
    tabHidden: false,
    cleanups: []
  };
  instances.set(stageEl, inst);
  if (el !== stageEl) instances.set(el, inst);

  setupBgVideo(inst);
  setupHoverParallax(inst);
  setupLifecycleObservers(inst);
  setupSingleClickPlayback(inst);

  return true;
}

export function pause(el) {
  const stageEl = resolveStage(el);
  const inst = instances.get(el) || (stageEl ? instances.get(stageEl) : null);
  if (!inst || inst.disposed) return;
  inst.paused = true;
  if (inst.pauseBg) inst.pauseBg();
}

export function resume(el) {
  const stageEl = resolveStage(el);
  const inst = instances.get(el) || (stageEl ? instances.get(stageEl) : null);
  if (!inst || inst.disposed || inst.clicked || inst.staticOnly) return;
  inst.paused = false;
  if (inst.inView && !inst.tabHidden && inst.tryPlay) {
    inst.tryPlay();
  }
}

export function triggerClick(el) {
  const stageEl = resolveStage(el);
  const inst = instances.get(el) || (stageEl ? instances.get(stageEl) : null);
  if (!inst || inst.disposed) return;
  if (inst.triggerClick) inst.triggerClick();
}

export function dispose(el) {
  const stageEl = resolveStage(el);
  const inst = instances.get(el) || (stageEl ? instances.get(stageEl) : null);
  if (!inst) return;
  inst.disposed = true;
  for (const fn of inst.cleanups) {
    try { fn(); } catch { }
  }
  inst.cleanups = [];
  releaseBgVideo(inst.bgVideo);
  releaseGifFallback(inst);
  instances.delete(inst.stageEl);
  instances.delete(el);
}
