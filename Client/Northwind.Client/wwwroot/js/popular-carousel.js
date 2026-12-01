/* ============================================================================
   کاروسل بی‌نهایت محصولات پرطرفدار (RTL · requestAnimationFrame + translateX)
   ----------------------------------------------------------------------------
   · متغیر SPEED قابل تنظیم (پیش‌فرض: 0.1 پیکسل در میلی‌ثانیه ≈ ۱۰۰ px/s)
   · حرکت راست‌به‌چپ در ساختار dir="rtl": کارت‌ها از راست به چپ چیده می‌شوند؛
     با پیشروی offset، اولین کارت (firstElementChild) از لبه عبور کرده، به انتها
     منتقل می‌شود (appendChild) و offset به اندازهٔ عرض+فاصلهٔ همان کارت ریست
     می‌شود تا حرکت کاملاً یکپارچه و بدون پرش بماند.
   · کلون هوشمند با یکتاسازی شناسه‌های SVG (clipPath / linearGradient) برای
     جلوگیری از تداخل گرافیکی آیکون‌های تکراری.
   · توقف با هاور، فوکوس و دکمهٔ Pause/Play، و اسلاید نرم با فلش‌های چپ/راست.
   ============================================================================ */

export const SPEED = 0.1;

let svgCloneUid = 0;

function uniquifySvgIds(root) {
  const withIds = root.querySelectorAll('[id]');
  if (!withIds.length) return;

  const map = new Map();
  withIds.forEach((el) => {
    const oldId = el.getAttribute('id');
    if (!oldId) return;
    const newId = `${oldId}__pc${++svgCloneUid}`;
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
  clone.removeAttribute('data-pc-seed');
  uniquifySvgIds(clone);
  return clone;
}

export function create(shellEl, viewportEl, trackEl, seedEl, dotNetRef, options = {}) {
  if (!shellEl || !viewportEl || !trackEl || !seedEl) return null;

  const rawSpeed = Number(options?.speed);
  let speed = Number.isFinite(rawSpeed) && rawSpeed >= 0 ? rawSpeed : SPEED;

  const reduceQuery = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)');
  const reducedMotion = !!(reduceQuery && reduceQuery.matches);

  let manualPaused = reducedMotion;
  let hoverPaused = false;
  let focusPaused = false;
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

    // حداقل یک دسته و سپس کلون تا پوشش کامل عرض دید + حاشیهٔ امن برای ریست نرم
    appendBatch();
    refreshCachedStep();

    const vpWidth = viewportEl.clientWidth || window.innerWidth || 1200;
    const minNeeded = vpWidth + Math.max(cachedFirstStep, 320) * 2.5;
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
    const minNeeded = vpWidth + Math.max(cachedFirstStep, 320) * 2.5;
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
    // حرکت رو به جلو: با عبور کارت اول (firstElementChild) از لبهٔ راست، به انتها (چپ) منتقل و offset ریست می‌شود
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

    // حرکت رو به عقب (فلش محصول قبلی / لمس): آخرین کارت به ابتدا منتقل می‌شود تا خلاء ایجاد نشود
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
    } else if (!manualPaused && !hoverPaused && !focusPaused && !docHidden && inViewport) {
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

  function shouldRunLoop() {
    if (destroyed || docHidden || !inViewport) return false;
    if (slideAnim) return true;
    return !manualPaused && !hoverPaused && !focusPaused;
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
    shellEl.dataset.pcState = manualPaused ? 'paused' : (hoverPaused || focusPaused ? 'hover' : 'playing');
  }

  function slideBy(direction) {
    refreshCachedStep();
    const cardStep = cachedFirstStep > 0 ? cachedFirstStep : 340;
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

  // تعامل‌های هاور و فوکوس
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

  // ناوبری لمسی نرم در موبایل
  let touchDrag = null;
  const onPointerDown = (e) => {
    if (e.pointerType !== 'touch' && e.pointerType !== 'pen') return;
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

  // نمایندگی رویداد روی تمام کارت‌ها (اصلی و کلون‌ها)
  const onTrackClick = async (e) => {
    const actionBtn = e.target && e.target.closest ? e.target.closest('[data-pc-action]') : null;
    if (!actionBtn || !dotNetRef) return;
    e.preventDefault();
    const action = actionBtn.getAttribute('data-pc-action');
    const productId = actionBtn.getAttribute('data-product-id');
    if (!productId) return;

    if (action === 'buy') {
      if (actionBtn.disabled) return;
      actionBtn.disabled = true;
      actionBtn.classList.add('is-busy');
      try {
        await dotNetRef.invokeMethodAsync('OnBuyClicked', productId);
      } catch { /* نادیده گرفتن */ }
      finally {
        actionBtn.disabled = false;
        actionBtn.classList.remove('is-busy');
      }
    } else if (action === 'compare') {
      try {
        await dotNetRef.invokeMethodAsync('OnCompareClicked', productId);
      } catch { /* نادیده گرفتن */ }
    }
  };

  // میانبر صفحه‌کلید هنگام تمرکز روی کاروسل
  const onShellKeyDown = (e) => {
    if (e.target && /^(INPUT|TEXTAREA|SELECT)$/.test(e.target.tagName)) return;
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
  trackEl.addEventListener('click', onTrackClick);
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
    syncCompare(comparedIds, isFull) {
      const set = new Set(Array.isArray(comparedIds) ? comparedIds : []);
      const btns = trackEl.querySelectorAll('[data-pc-action="compare"]');
      btns.forEach((btn) => {
        const id = btn.getAttribute('data-product-id') || '';
        const active = set.has(id);
        btn.classList.toggle('is-active', active);
        btn.setAttribute('aria-pressed', active ? 'true' : 'false');
        btn.title = active ? 'حذف از مقایسه' : 'افزودن به مقایسه';
        btn.disabled = !active && !!isFull;
        const iconSpan = btn.querySelector('[data-pc-compare-icon]');
        if (iconSpan) {
          iconSpan.innerHTML = active
            ? '<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.1" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polyline points="20 6 9 17 4 12" /></svg>'
            : '<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.1" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><line x1="12" y1="5" x2="12" y2="19" /><line x1="5" y1="12" x2="19" y2="12" /></svg>';
        }
      });
    },
    destroy() {
      destroyed = true;
      if (rafId !== null) cancelAnimationFrame(rafId);
      rafId = null;
      viewportEl.removeEventListener('pointerenter', onPointerEnter);
      viewportEl.removeEventListener('pointerleave', onPointerLeave);
      viewportEl.removeEventListener('focusin', onFocusIn);
      viewportEl.removeEventListener('focusout', onFocusOut);
      viewportEl.removeEventListener('pointerdown', onPointerDown);
      viewportEl.removeEventListener('pointermove', onPointerMove);
      viewportEl.removeEventListener('pointerup', onPointerUpOrCancel);
      viewportEl.removeEventListener('pointercancel', onPointerUpOrCancel);
      trackEl.removeEventListener('click', onTrackClick);
      shellEl.removeEventListener('keydown', onShellKeyDown);
      document.removeEventListener('visibilitychange', onVisibilityChange);
      if (io) io.disconnect();
      if (ro) ro.disconnect();
      trackEl.innerHTML = '';
    }
  };
}
