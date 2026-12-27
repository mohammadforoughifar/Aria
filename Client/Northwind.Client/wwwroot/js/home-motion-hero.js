// Play only after the intro and while the hero is actually visible.
const mounted = new WeakMap();

export function mount(video, blocked = false) {
  if (!video || mounted.has(video)) return;
  const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  const state = { blocked, visible: false, observer: null, onScroll: null, onVisibility: null };
  mounted.set(video, state);
  video.muted = true;
  video.playsInline = true;
  video.controls = false;

  const update = () => {
    const canPlay = !state.blocked && state.visible && !reduced && !video.error && !document.hidden;
    if (canPlay) {
      const result = video.play();
      if (result && typeof result.catch === 'function') result.catch(() => {});
    } else {
      video.pause();
    }
  };
  state.update = update;
  state.onVisibility = update;
  document.addEventListener('visibilitychange', update);

  const header = document.querySelector('.site-header');
  const headerHeight = header ? Math.ceil(header.getBoundingClientRect().height) + 2 : 0;
  if ('IntersectionObserver' in window) {
    state.observer = new IntersectionObserver(entries => {
      state.visible = entries.some(entry => entry.target === video && entry.isIntersecting && entry.intersectionRatio > 0);
      update();
    }, { rootMargin: `-${headerHeight}px 0px 0px 0px`, threshold: [0, 0.01] });
    state.observer.observe(video);
  } else {
    state.onScroll = () => {
      const rect = video.getBoundingClientRect();
      state.visible = rect.bottom > headerHeight && rect.top < window.innerHeight && rect.right > 0 && rect.left < window.innerWidth;
      update();
    };
    window.addEventListener('scroll', state.onScroll, { passive: true });
    window.addEventListener('resize', state.onScroll, { passive: true });
    state.onScroll();
  }
}

export function setBlocked(video, blocked) {
  const state = mounted.get(video);
  if (!state || state.blocked === blocked) return;
  state.blocked = blocked;
  state.update();
}

export function unmount(video) {
  const state = mounted.get(video);
  if (!state) return;
  if (state.observer) state.observer.disconnect();
  if (state.onScroll) {
    window.removeEventListener('scroll', state.onScroll);
    window.removeEventListener('resize', state.onScroll);
  }
  document.removeEventListener('visibilitychange', state.onVisibility);
  video.pause();
  mounted.delete(video);
}
