// تعامل‌های سبکِ بخشِ احراز هویت (بدون وابستگی خارجی):
// 1) تغییر ارتفاع نرمِ کانتینر بین تغییر صفحه‌های /login ، /register و /forgot-password
// 2) جلوگیری از پوشانده شدن فیلد توسط کیبورد مجازی موبایل هنگام فوکوس

const activeCleanups = new WeakMap();

export function mount(outerEl, innerEl) {
  if (!outerEl || !innerEl) return;
  unmount(outerEl);

  const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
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
}

export function unmount(outerEl) {
  if (!outerEl) return;
  const cleanup = activeCleanups.get(outerEl);
  if (cleanup) {
    cleanup();
    activeCleanups.delete(outerEl);
  }
}
