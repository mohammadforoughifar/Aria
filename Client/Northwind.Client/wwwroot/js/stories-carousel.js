/* ============================================================================
   کاروسل بی‌نهایت تجربهٔ مشتریان (RTL · requestAnimationFrame + translateX)
   ----------------------------------------------------------------------------
   · متغیر SPEED قابل تنظیم (پیش‌فرض: 0.05 پیکسل در میلی‌ثانیه ≈ ۵۰ px/s)
   · حرکت خودکار راست‌به‌چپ در ساختار dir="rtl": پس از عبور اولین کارت
     (firstElementChild) از لبهٔ دید، به انتها منتقل (appendChild) و offset
     به اندازهٔ عرض+فاصلهٔ همان کارت ریست می‌شود تا اسکرول بی‌نهایت نرم بماند.
   · توقف با هاور، فوکوس، دکمهٔ Pause/Play و هنگام پخش صدا یا ویدیوی درون کارت.
   · ناوبری نرم به تجربهٔ بعدی/قبلی با فلش‌های چپ/راست، صفحه‌کلید و کشیدن لمسی.
   ============================================================================ */

export const SPEED = 0.05;

let svgCloneUid = 0;

function uniquifySvgIds(root) {
  const withIds = root.querySelectorAll('[id]');
  if (!withIds.length) return;

  const map = new Map();
  withIds.forEach((el) => {
    const oldId = el.getAttribute('id');
    if (!oldId) return;
    const newId = `${oldId}__sc${++svgCloneUid}`;
    map.set(oldId, newId);
    el.setAttribute('id', newId);
  });

  if (!map.size) return;

  const attrs = ['clip-path', 'fill', 'stroke', 'mask', 'filter', 'href', 'xlink:href'];
  const all = root.querySelectorAll('*');
  all.forEach((el) => {
    for (const attr of attrs) {
      const val = el.getAttribute(attr);
      if (!val) continue;
      let next = val;
      if (val.includes('url(#')) {
        next = val.replace(/url\(#([^)]+)\)/g, (m, id) => (map.has(id) ? `url(#${map.get(id)})` : m));
      } else if ((attr === 'href' || attr === 'xlink:href') && val.startsWith('#')) {
        const refId = val.slice(1);
        if (map.has(refId)) next = `#${map.get(refId)}`;
      }
      if (next !== val) el.setAttribute(attr, next);
    }
  });
}

function cloneCard(seedNode) {
  const clone = seedNode.cloneNode(true);
  clone.removeAttribute('data-sc-seed');
  uniquifySvgIds(clone);
  return clone;
}

export function create(shellEl, viewportEl, trackEl, seedEl, options = {}) {
  if (!shellEl || !viewportEl || !trackEl || !seedEl) return null;

  const rawSpeed = Number(options?.speed);
  let speed = Number.isFinite(rawSpeed) && rawSpeed >= 0 ? rawSpeed : SPEED;

  const reduceQuery = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)');
  const reducedMotion = !!(reduceQuery && reduceQuery.matches);

  let manualPaused = reducedMotion;
  let hoverPaused = false;
  let focusPaused = false;
  let mediaPlaying = 0;
  let docHidden = document.hidden;
  let inViewport = true;
  let destroyed = false;

  let offset = 0;
  let gapPx = 20;
  let cachedFirstStep = 0;
  let rafId = null;
  let lastTs = 0;
  let slideAnim = null;

  const seedNodes = Array.from(seedEl.children);
  if (seedNodes.length === 0) return null;

  function readGap() {
    const cs = window.getComputedStyle(trackEl);
    const g = parseFloat(cs.columnGap || cs.gap || '20');
    gapPx = Number.isFinite(g) ? g : 20;
  }

  function measureStep(el) {
    if (!el) return 0;
    const w = el.offsetWidth || el.getBoundingClientRect().width || 0;
    return w > 0 ? w + gapPx : 0;
  }

  function refreshCachedStep() {
    cachedFirstStep = measureStep(trackEl.firstElementChild);
  }

  function fillTrack() {
    trackEl.innerHTML = '';
    readGap();

    const appendBatch = () => {
      const frag = document.createDocumentFragment();
      for (const node of seedNodes) {
        frag.appendChild(cloneCard(node));
      }
      trackEl.appendChild(frag);
    };

    appendBatch();
    refreshCachedStep();

    const vpWidth = viewportEl.clientWidth || window.innerWidth || 1200;
    const minNeeded = vpWidth + Math.max(cachedFirstStep, 340) * 2.5;
    let cycles = 1;
    while ((cycles < 2 || trackEl.scrollWidth < minNeeded) && cycles < 8) {
      appendBatch();
      cycles++;
    }

    offset = 0;
    trackEl.style.transform = 'translate3d(0px, 0, 0)';
    refreshCachedStep();
  }

  function ensureEnoughClones() {
    if (destroyed) return;
    readGap();
    refreshCachedStep();
    const vpWidth = viewportEl.clientWidth || window.innerWidth || 1200;
    const minNeeded = vpWidth + Math.max(cachedFirstStep, 340) * 2.5;
    let guard = 0;
    while (trackEl.scrollWidth < minNeeded && guard++ < 6) {
      const frag = document.createDocumentFragment();
      for (const node of seedNodes) {
        frag.appendChild(cloneCard(node));
      }
      trackEl.appendChild(frag);
    }
  }

  function recycleIfNeeded() {
    // حرکت خودکار به جلو: پس از عبور کامل کارت اول، به انتها منتقل و offset ریست می‌شود
    if (offset >= cachedFirstStep && cachedFirstStep > 0) {
      let guard = 0;
      while (trackEl.firstElementChild && guard++ < 24) {
        const first = trackEl.firstElementChild;
        const step = measureStep(first);
        if (step <= 0 || offset < step) {
          cachedFirstStep = step;
          break;
        }
        trackEl.appendChild(first);
        offset -= step;
      }
      refreshCachedStep();
    }

    // ناوبری به تجربهٔ قبلی: آخرین کارت به ابتدا منتقل می‌شود
    if (offset < 0) {
      let guardBack = 0;
      while (offset < 0 && trackEl.lastElementChild && guardBack++ < 24) {
        const last = trackEl.lastElementChild;
        trackEl.prepend(last);
        const step = measureStep(last);
        if (step <= 0) {
          offset = 0;
          break;
        }
        offset += step;
      }
      refreshCachedStep();
    }
  }

  function applyTransform() {
    trackEl.style.transform = `translate3d(${offset.toFixed(2)}px, 0, 0)`;
  }

  function shouldRunLoop() {
    if (destroyed || docHidden || !inViewport) return false;
    if (slideAnim) return true;
    return !manualPaused && !hoverPaused && !focusPaused && mediaPlaying <= 0;
  }

  function stepFrame(ts) {
    if (destroyed) return;

    const dt = lastTs ? Math.min(48, Math.max(0, ts - lastTs)) : 0;
    lastTs = ts;

    if (slideAnim) {
      const p = Math.min(1, (ts - slideAnim.start) / slideAnim.duration);
      const eased = 1 - Math.pow(1 - p, 3);
      const targetDone = slideAnim.total * eased;
      const delta = targetDone - slideAnim.applied;
      slideAnim.applied = targetDone;
      offset += delta;
      if (p >= 1) slideAnim = null;
    } else if (!manualPaused && !hoverPaused && !focusPaused && mediaPlaying <= 0 && !docHidden && inViewport) {
      offset += speed * dt;
    }

    if (offset < 0 || (cachedFirstStep > 0 && offset >= cachedFirstStep)) {
      recycleIfNeeded();
    }

    applyTransform();

    if (shouldRunLoop()) {
      rafId = requestAnimationFrame(stepFrame);
    } else {
      rafId = null;
      lastTs = 0;
    }
  }

  function ensureLoop() {
    if (destroyed || rafId !== null) return;
    if (shouldRunLoop()) {
      lastTs = 0;
      rafId = requestAnimationFrame(stepFrame);
    }
  }

  function stopLoopIfIdle() {
    if (!shouldRunLoop() && rafId !== null) {
      cancelAnimationFrame(rafId);
      rafId = null;
      lastTs = 0;
    }
  }

  function notifyPlayState() {
    shellEl.dataset.scState = manualPaused
      ? 'paused'
      : (mediaPlaying > 0 ? 'media' : (hoverPaused || focusPaused ? 'hover' : 'playing'));
  }

  function slideBy(direction) {
    refreshCachedStep();
    const cardStep = cachedFirstStep > 0 ? cachedFirstStep : 360;
    const distance = direction * cardStep;
    const now = performance.now();
    if (slideAnim) {
      const remaining = slideAnim.total - slideAnim.applied;
      slideAnim = {
        start: now,
        duration: 420,
        total: remaining + distance,
        applied: 0
      };
    } else {
      slideAnim = {
        start: now,
        duration: 420,
        total: distance,
        applied: 0
      };
    }
    ensureLoop();
  }

  function recountPlayingMedia() {
    let active = 0;
    trackEl.querySelectorAll('video, audio').forEach((m) => {
      if (!m.paused && !m.ended) active++;
    });
    mediaPlaying = active;
  }

  const onMediaPlay = (e) => {
    const t = e.target;
    if (!t || (t.tagName !== 'VIDEO' && t.tagName !== 'AUDIO')) return;
    // مکث سایر رسانه‌های هم‌زمان تا فقط یک صدا/ویدیو پخش شود
    trackEl.querySelectorAll('video, audio').forEach((m) => {
      if (m !== t && !m.paused) {
        try { m.pause(); } catch { /* نادیده گرفتن */ }
      }
    });
    recountPlayingMedia();
    if (mediaPlaying === 0) mediaPlaying = 1;
    notifyPlayState();
    stopLoopIfIdle();
  };

  const onMediaStop = (e) => {
    const t = e.target;
    if (!t || (t.tagName !== 'VIDEO' && t.tagName !== 'AUDIO')) return;
    recountPlayingMedia();
    notifyPlayState();
    ensureLoop();
  };

  const onPointerEnter = (e) => {
    if (e.pointerType === 'touch') return;
    hoverPaused = true;
    notifyPlayState();
    stopLoopIfIdle();
  };

  const onPointerLeave = (e) => {
    if (e.pointerType === 'touch') return;
    hoverPaused = false;
    notifyPlayState();
    ensureLoop();
  };

  const onFocusIn = () => {
    focusPaused = true;
    notifyPlayState();
    stopLoopIfIdle();
  };

  const onFocusOut = (e) => {
    if (e.relatedTarget && viewportEl.contains(e.relatedTarget)) return;
    focusPaused = false;
    notifyPlayState();
    ensureLoop();
  };

  let touchDrag = null;
  const onPointerDown = (e) => {
    if (e.pointerType !== 'touch' && e.pointerType !== 'pen') return;
    if (e.target && e.target.closest && e.target.closest('video, audio, button, a')) return;
    touchDrag = {
      id: e.pointerId,
      startX: e.clientX,
      startY: e.clientY,
      lastX: e.clientX,
      active: false
    };
  };

  const onPointerMove = (e) => {
    if (!touchDrag || e.pointerId !== touchDrag.id) return;
    const dxTotal = e.clientX - touchDrag.startX;
    const dyTotal = e.clientY - touchDrag.startY;
    if (!touchDrag.active) {
      if (Math.abs(dxTotal) < 10 && Math.abs(dyTotal) < 10) return;
      if (Math.abs(dyTotal) > Math.abs(dxTotal)) {
        touchDrag = null;
        return;
      }
      touchDrag.active = true;
      slideAnim = null;
      hoverPaused = true;
    }
    const delta = e.clientX - touchDrag.lastX;
    touchDrag.lastX = e.clientX;
    offset += delta;
    recycleIfNeeded();
    applyTransform();
  };

  const onPointerUpOrCancel = (e) => {
    if (!touchDrag || e.pointerId !== touchDrag.id) return;
    const wasActive = touchDrag.active;
    touchDrag = null;
    if (wasActive) {
      hoverPaused = false;
      notifyPlayState();
      ensureLoop();
    }
  };

  const onShellKeyDown = (e) => {
    if (e.target && /^(INPUT|TEXTAREA|SELECT|VIDEO|AUDIO)$/.test(e.target.tagName)) return;
    if (e.key === 'ArrowLeft') {
      e.preventDefault();
      slideBy(1);
    } else if (e.key === 'ArrowRight') {
      e.preventDefault();
      slideBy(-1);
    }
  };

  const onVisibilityChange = () => {
    docHidden = document.hidden;
    if (docHidden) stopLoopIfIdle();
    else ensureLoop();
  };

  viewportEl.addEventListener('pointerenter', onPointerEnter);
  viewportEl.addEventListener('pointerleave', onPointerLeave);
  viewportEl.addEventListener('focusin', onFocusIn);
  viewportEl.addEventListener('focusout', onFocusOut);
  viewportEl.addEventListener('pointerdown', onPointerDown, { passive: true });
  viewportEl.addEventListener('pointermove', onPointerMove, { passive: true });
  viewportEl.addEventListener('pointerup', onPointerUpOrCancel, { passive: true });
  viewportEl.addEventListener('pointercancel', onPointerUpOrCancel, { passive: true });
  trackEl.addEventListener('play', onMediaPlay, true);
  trackEl.addEventListener('pause', onMediaStop, true);
  trackEl.addEventListener('ended', onMediaStop, true);
  shellEl.addEventListener('keydown', onShellKeyDown);
  document.addEventListener('visibilitychange', onVisibilityChange);

  let io = null;
  if ('IntersectionObserver' in window) {
    io = new IntersectionObserver((entries) => {
      const entry = entries[0];
      inViewport = !!(entry && (entry.isIntersecting || entry.intersectionRatio > 0));
      if (inViewport) ensureLoop();
      else stopLoopIfIdle();
    }, { rootMargin: '120px 0px' });
    io.observe(shellEl);
  }

  let ro = null;
  if ('ResizeObserver' in window) {
    ro = new ResizeObserver(() => {
      ensureEnoughClones();
      recycleIfNeeded();
      applyTransform();
    });
    ro.observe(viewportEl);
  }

  fillTrack();
  notifyPlayState();
  ensureLoop();

  return {
    getInitialPaused() {
      return manualPaused;
    },
    setPaused(paused) {
      manualPaused = !!paused;
      notifyPlayState();
      if (manualPaused) stopLoopIfIdle();
      else ensureLoop();
      return manualPaused;
    },
    setSpeed(nextSpeed) {
      const n = Number(nextSpeed);
      if (Number.isFinite(n) && n >= 0) speed = n;
    },
    next() {
      slideBy(1);
    },
    prev() {
      slideBy(-1);
    },
    destroy() {
      destroyed = true;
      if (rafId !== null) cancelAnimationFrame(rafId);
      rafId = null;
      trackEl.querySelectorAll('video, audio').forEach((m) => {
        try { if (!m.paused) m.pause(); } catch { /* نادیده گرفتن */ }
      });
      viewportEl.removeEventListener('pointerenter', onPointerEnter);
      viewportEl.removeEventListener('pointerleave', onPointerLeave);
      viewportEl.removeEventListener('focusin', onFocusIn);
      viewportEl.removeEventListener('focusout', onFocusOut);
      viewportEl.removeEventListener('pointerdown', onPointerDown);
      viewportEl.removeEventListener('pointermove', onPointerMove);
      viewportEl.removeEventListener('pointerup', onPointerUpOrCancel);
      viewportEl.removeEventListener('pointercancel', onPointerUpOrCancel);
      trackEl.removeEventListener('play', onMediaPlay, true);
      trackEl.removeEventListener('pause', onMediaStop, true);
      trackEl.removeEventListener('ended', onMediaStop, true);
      shellEl.removeEventListener('keydown', onShellKeyDown);
      document.removeEventListener('visibilitychange', onVisibilityChange);
      if (io) io.disconnect();
      if (ro) ro.disconnect();
      trackEl.innerHTML = '';
    }
  };
}
