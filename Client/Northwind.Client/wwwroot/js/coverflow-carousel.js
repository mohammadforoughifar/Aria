/* ============================================================================
   کاروسل مشترک سه‌بعدی (Swiper EffectCoverflow · RTL · شیشه‌ای)
   ----------------------------------------------------------------------------
   · مشترک برای دو بخش «پرطرفدارترین ماژول‌ها» و «تجربهٔ مشتریان»
   · کارت مرکزی بزرگ و واضح؛ کارت‌های کناری چرخیده، کوچک‌تر، روی‌هم‌افتاده،
     کم‌نورتر و کمی تار (برگرفته از سبک Cover Flow در ویدیوی مرجع)
   · کلیک روی کارت کناری آن را به مرکز می‌آورد؛ فلش راست/چپ، swipe و لوپ
   · احترام به prefers-reduced-motion: خاموشی افکت سه‌بعدی و حرکت خودکار
   ============================================================================ */

let svgCloneUid = 0;

function uniquifySvgIds(root) {
  const withIds = root.querySelectorAll('[id]');
  if (!withIds.length) return;

  const map = new Map();
  withIds.forEach((el) => {
    const oldId = el.getAttribute('id');
    if (!oldId) return;
    const newId = `${oldId}__cf${++svgCloneUid}`;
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

function makeSlideFromSeed(seedCard) {
  const slide = document.createElement('div');
  slide.className = 'swiper-slide cf-slide';
  const clone = seedCard.cloneNode(true);
  clone.removeAttribute('data-cf-seed');
  uniquifySvgIds(clone);
  slide.appendChild(clone);
  return slide;
}

export function create(shellEl, swiperEl, wrapperEl, seedEl, dotNetRef, options = {}) {
  if (!shellEl || !swiperEl || !wrapperEl || !seedEl) return null;

  const SwiperCtor = typeof window !== 'undefined' ? window.Swiper : null;
  if (!SwiperCtor) {
    console.warn('[coverflow-carousel] Swiper library is not loaded.');
    return null;
  }

  const seedCards = Array.from(seedEl.children);
  if (seedCards.length === 0) return null;

  const wantsAutoplay = !!options?.autoplay;
  const autoplayDelay = Math.max(1200, Number(options?.autoplayDelayMs) || 3400);
  const pauseOnHover = options?.pauseOnHover !== false;
  const pauseMediaOnSlideChange = options?.pauseMediaOnSlideChange !== false;

  const reduceQuery = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)');
  let reducedMotion = !!(reduceQuery && reduceQuery.matches);

  let manualPaused = reducedMotion;
  let hoverPaused = false;
  let focusPaused = false;
  let mediaPlaying = 0;
  let docHidden = document.hidden;
  let destroyed = false;
  let swiper = null;

  // ساخت اسلایدها از کارت‌های مبنا؛ برای loop بی‌نقص در Cover Flow
  // با ۵ کارتِ هم‌زمان قابل‌دید، حداقل ۱۰ اسلاید (وقتی >= ۲ کارت داریم) پر می‌کنیم.
  function populateSlides() {
    wrapperEl.textContent = '';
    const frag = document.createDocumentFragment();
    const minLoopSlides = seedCards.length > 1 ? 10 : 1;
    const repeatCount = seedCards.length > 1
      ? Math.max(1, Math.ceil(minLoopSlides / seedCards.length))
      : 1;

    for (let r = 0; r < repeatCount; r++) {
      for (const card of seedCards) {
        frag.appendChild(makeSlideFromSeed(card));
      }
    }
    wrapperEl.appendChild(frag);
    return seedCards.length * repeatCount;
  }

  const totalSlides = populateSlides();
  const canLoop = totalSlides >= 3;

  function applyDepthVars(sw) {
    if (!sw || !sw.slides) return;
    if (reducedMotion) {
      for (const slideEl of sw.slides) {
        slideEl.style.removeProperty('--cf-abs');
        slideEl.style.transform = '';
        slideEl.style.zIndex = '';
      }
      return;
    }

    for (const slideEl of sw.slides) {
      const p = Number.isFinite(slideEl.progress) ? Math.abs(slideEl.progress) : 0;
      const abs = Math.min(2.8, p);
      slideEl.style.setProperty('--cf-abs', abs.toFixed(3));
    }
  }

  function applyTransitionToSlides(sw, duration) {
    if (!sw || !sw.slides) return;
    const durStr = duration ? `${duration}ms` : '';
    for (const slideEl of sw.slides) {
      slideEl.style.transitionDuration = durStr;
      slideEl.style.setProperty('--cf-dur', duration ? `${duration}ms` : '0ms');
    }
  }

  function shouldAutoplayRun() {
    return wantsAutoplay && !reducedMotion && !manualPaused && !hoverPaused && !focusPaused && mediaPlaying <= 0 && !docHidden && !destroyed;
  }

  function syncAutoplayState() {
    if (!swiper || !swiper.autoplay) return;
    if (shouldAutoplayRun()) {
      if (!swiper.autoplay.running) swiper.autoplay.start();
      else if (swiper.autoplay.paused) swiper.autoplay.resume();
    } else {
      if (swiper.autoplay.running) swiper.autoplay.stop();
    }
    notifyShellState();
  }

  function notifyShellState() {
    if (reducedMotion) {
      shellEl.dataset.cfReduced = '1';
    } else {
      delete shellEl.dataset.cfReduced;
    }

    if (!wantsAutoplay) {
      shellEl.dataset.cfState = 'manual';
      return;
    }

    shellEl.dataset.cfState = manualPaused
      ? 'paused'
      : (mediaPlaying > 0 ? 'media' : (hoverPaused || focusPaused ? 'hover' : 'playing'));
  }

  function pauseInactiveMedia(activeSlide) {
    if (!pauseMediaOnSlideChange) return;
    wrapperEl.querySelectorAll('video, audio').forEach((media) => {
      const ownerSlide = media.closest('.cf-slide');
      if (ownerSlide && ownerSlide !== activeSlide && !media.paused) {
        try { media.pause(); } catch { /* نادیده گرفتن */ }
      }
    });
  }

  function recountPlayingMedia() {
    let active = 0;
    wrapperEl.querySelectorAll('video, audio').forEach((media) => {
      if (!media.paused && !media.ended) active++;
    });
    mediaPlaying = active;
  }

  function buildSwiperOptions() {
    return {
      effect: reducedMotion ? 'slide' : 'coverflow',
      coverflowEffect: {
        rotate: 24,
        stretch: 48,
        depth: 165,
        scale: 0.88,
        modifier: 1.08,
        slideShadows: false
      },
      slidesPerView: 'auto',
      centeredSlides: true,
      loop: canLoop,
      loopAdditionalSlides: canLoop ? 2 : 0,
      speed: reducedMotion ? 0 : 620,
      grabCursor: true,
      watchSlidesProgress: true,
      simulateTouch: true,
      touchRatio: 1.05,
      resistanceRatio: 0.65,
      threshold: 6,
      preventClicks: false,
      preventClicksPropagation: false,
      slideToClickedSlide: false,
      keyboard: {
        enabled: true,
        onlyInViewport: true
      },
      autoplay: (wantsAutoplay && !reducedMotion)
        ? {
            delay: autoplayDelay,
            disableOnInteraction: false,
            pauseOnMouseEnter: pauseOnHover
          }
        : false,
      on: {
        afterInit(sw) {
          applyDepthVars(sw);
        },
        setTranslate(sw) {
          applyDepthVars(sw);
        },
        setTransition(sw, duration) {
          applyTransitionToSlides(sw, duration);
        },
        progress(sw) {
          applyDepthVars(sw);
        },
        slideChange(sw) {
          const active = sw.slides?.[sw.activeIndex] || null;
          pauseInactiveMedia(active);
          applyDepthVars(sw);
        },
        slideChangeTransitionEnd(sw) {
          applyDepthVars(sw);
        }
      }
    };
  }

  function mountSwiper() {
    if (destroyed) return;
    if (swiper) {
      try { swiper.destroy(true, true); } catch { /* نادیده گرفتن */ }
      swiper = null;
    }
    notifyShellState();
    swiper = new SwiperCtor(swiperEl, buildSwiperOptions());
    applyDepthVars(swiper);
    syncAutoplayState();
  }

  // تفکیک کلیک از کشیدن لمسی/ماوسی
  let downPt = null;
  const onPointerDown = (e) => {
    downPt = { x: e.clientX, y: e.clientY };
  };

  // کلیک روی کارت کناری آن را به مرکز می‌آورد؛ در کارت مرکزی، لینک‌ها و دکمه‌ها اجرا می‌شوند
  const onWrapperClickCapture = (e) => {
    if (!swiper || destroyed) return;

    if (downPt) {
      const dx = Math.abs(e.clientX - downPt.x);
      const dy = Math.abs(e.clientY - downPt.y);
      downPt = null;
      if (dx > 8 || dy > 8) {
        e.preventDefault();
        e.stopPropagation();
        return;
      }
    }

    const slide = e.target && e.target.closest ? e.target.closest('.cf-slide') : null;
    if (!slide) return;

    const isActive = slide.classList.contains('swiper-slide-active');
    if (!isActive) {
      e.preventDefault();
      e.stopPropagation();

      if (canLoop) {
        const realAttr = slide.getAttribute('data-swiper-slide-index');
        const realIdx = realAttr !== null ? parseInt(realAttr, 10) : NaN;
        if (Number.isFinite(realIdx)) {
          swiper.slideToLoop(realIdx, reducedMotion ? 0 : 620);
          return;
        }
      }
      const idx = swiper.slides ? Array.prototype.indexOf.call(swiper.slides, slide) : -1;
      if (idx >= 0) {
        swiper.slideTo(idx, reducedMotion ? 0 : 620);
      }
      return;
    }

    const actionBtn = e.target && e.target.closest ? e.target.closest('[data-cf-action]') : null;
    if (!actionBtn) return;

    e.preventDefault();
    e.stopPropagation();

    const action = actionBtn.getAttribute('data-cf-action');
    const itemId = actionBtn.getAttribute('data-item-id');
    if (!action || !itemId || !dotNetRef) return;

    if (action === 'buy') {
      actionBtn.classList.add('is-busy');
    }

    dotNetRef.invokeMethodAsync('HandleItemAction', action, itemId).finally(() => {
      actionBtn.classList.remove('is-busy');
    });
  };

  const onPointerEnter = (e) => {
    if (!wantsAutoplay || !pauseOnHover || e.pointerType === 'touch') return;
    hoverPaused = true;
    syncAutoplayState();
  };

  const onPointerLeave = (e) => {
    if (!wantsAutoplay || !pauseOnHover || e.pointerType === 'touch') return;
    hoverPaused = false;
    syncAutoplayState();
  };

  const onFocusIn = () => {
    if (!wantsAutoplay) return;
    focusPaused = true;
    syncAutoplayState();
  };

  const onFocusOut = (e) => {
    if (!wantsAutoplay) return;
    if (e.relatedTarget && swiperEl.contains(e.relatedTarget)) return;
    focusPaused = false;
    syncAutoplayState();
  };

  const onMediaPlay = (e) => {
    const t = e.target;
    if (!t || (t.tagName !== 'VIDEO' && t.tagName !== 'AUDIO')) return;
    wrapperEl.querySelectorAll('video, audio').forEach((m) => {
      if (m !== t && !m.paused) {
        try { m.pause(); } catch { /* نادیده گرفتن */ }
      }
    });
    recountPlayingMedia();
    if (mediaPlaying === 0) mediaPlaying = 1;
    syncAutoplayState();
  };

  const onMediaStop = (e) => {
    const t = e.target;
    if (!t || (t.tagName !== 'VIDEO' && t.tagName !== 'AUDIO')) return;
    recountPlayingMedia();
    syncAutoplayState();
  };

  const onVisibilityChange = () => {
    docHidden = document.hidden;
    if (wantsAutoplay) syncAutoplayState();
  };

  const onReduceChange = (ev) => {
    reducedMotion = !!ev.matches;
    if (reducedMotion) manualPaused = true;
    mountSwiper();
  };

  swiperEl.addEventListener('pointerdown', onPointerDown, { passive: true });
  wrapperEl.addEventListener('click', onWrapperClickCapture, true);
  swiperEl.addEventListener('pointerenter', onPointerEnter);
  swiperEl.addEventListener('pointerleave', onPointerLeave);
  swiperEl.addEventListener('focusin', onFocusIn);
  swiperEl.addEventListener('focusout', onFocusOut);
  wrapperEl.addEventListener('play', onMediaPlay, true);
  wrapperEl.addEventListener('pause', onMediaStop, true);
  wrapperEl.addEventListener('ended', onMediaStop, true);
  document.addEventListener('visibilitychange', onVisibilityChange);

  if (reduceQuery && typeof reduceQuery.addEventListener === 'function') {
    reduceQuery.addEventListener('change', onReduceChange);
  }

  mountSwiper();

  return {
    getInitialPaused() {
      return manualPaused || reducedMotion;
    },
    setPaused(paused) {
      manualPaused = !!paused;
      syncAutoplayState();
      return manualPaused;
    },
    next() {
      if (swiper && !destroyed) swiper.slideNext(reducedMotion ? 0 : 620);
    },
    prev() {
      if (swiper && !destroyed) swiper.slidePrev(reducedMotion ? 0 : 620);
    },
    syncCompare(ids, isFull) {
      if (destroyed) return;
      const activeSet = new Set(Array.isArray(ids) ? ids : []);
      const btns = wrapperEl.querySelectorAll('[data-cf-action="compare"]');
      btns.forEach((btn) => {
        const id = btn.getAttribute('data-item-id') || '';
        const isActive = activeSet.has(id);
        btn.classList.toggle('is-active', isActive);
        btn.setAttribute('aria-pressed', isActive ? 'true' : 'false');
        btn.disabled = !isActive && !!isFull;
        btn.title = isActive ? 'حذف از مقایسه' : 'افزودن به مقایسه';

        const iconSpan = btn.querySelector('[data-cf-compare-icon]');
        if (iconSpan) {
          iconSpan.innerHTML = isActive
            ? '<svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 6 9 17l-5-5"/></svg>'
            : '<svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 5v14"/><path d="M5 12h14"/></svg>';
        }
      });
    },
    destroy() {
      destroyed = true;
      wrapperEl.querySelectorAll('video, audio').forEach((m) => {
        try { if (!m.paused) m.pause(); } catch { /* نادیده گرفتن */ }
      });
      swiperEl.removeEventListener('pointerdown', onPointerDown);
      wrapperEl.removeEventListener('click', onWrapperClickCapture, true);
      swiperEl.removeEventListener('pointerenter', onPointerEnter);
      swiperEl.removeEventListener('pointerleave', onPointerLeave);
      swiperEl.removeEventListener('focusin', onFocusIn);
      swiperEl.removeEventListener('focusout', onFocusOut);
      wrapperEl.removeEventListener('play', onMediaPlay, true);
      wrapperEl.removeEventListener('pause', onMediaStop, true);
      wrapperEl.removeEventListener('ended', onMediaStop, true);
      document.removeEventListener('visibilitychange', onVisibilityChange);
      if (reduceQuery && typeof reduceQuery.removeEventListener === 'function') {
        reduceQuery.removeEventListener('change', onReduceChange);
      }
      if (swiper) {
        try { swiper.destroy(true, true); } catch { /* نادیده گرفتن */ }
        swiper = null;
      }
      wrapperEl.textContent = '';
    }
  };
}
