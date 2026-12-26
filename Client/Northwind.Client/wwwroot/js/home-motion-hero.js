// Keep browser controls as a fallback until the enhanced controls are ready.
const mounted = new WeakMap();

export function mount(video, tools, toggle, fullscreen) {
  if (!video || !tools || !toggle || !fullscreen || mounted.has(video)) return;
  const sync = () => {
    toggle.textContent = video.paused ? 'پخش ویدیو' : 'توقف پخش';
    toggle.setAttribute('aria-pressed', String(video.paused));
  };
  const onToggle = () => {
    if (video.paused) {
      const result = video.play();
      if (result && typeof result.catch === 'function') result.catch(sync);
    } else video.pause();
  };
  const onFullscreen = () => {
    if (video.requestFullscreen) {
      const result = video.requestFullscreen();
      if (result && typeof result.catch === 'function') result.catch(() => {});
    } else if (video.webkitEnterFullscreen) video.webkitEnterFullscreen();
  };
  const onError = () => {
    // Keep the poster visible if the browser does not support WebM.
    tools.hidden = true;
    video.controls = false;
  };
  video.addEventListener('play', sync);
  video.addEventListener('pause', sync);
  video.addEventListener('error', onError);
  toggle.addEventListener('click', onToggle);
  fullscreen.addEventListener('click', onFullscreen);
  fullscreen.hidden = !(video.requestFullscreen || video.webkitEnterFullscreen);
  // Set the live properties too; some browsers do not apply dynamically-added
  // muted/playsinline attributes to an already-created media element.
  video.muted = true;
  video.playsInline = true;
  video.controls = false;
  tools.hidden = false;
  mounted.set(video, {sync, onToggle, onFullscreen, onError, toggle, fullscreen});
  sync();
  if (video.error) onError();
  const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  if (!reduced && !video.error) {
    const result = video.play();
    if (result && typeof result.catch === 'function') result.catch(sync);
  }
}

export function unmount(video) {
  const state = mounted.get(video);
  if (!state) return;
  video.removeEventListener('play', state.sync);
  video.removeEventListener('pause', state.sync);
  video.removeEventListener('error', state.onError);
  state.toggle.removeEventListener('click', state.onToggle);
  state.fullscreen.removeEventListener('click', state.onFullscreen);
  video.pause();
  mounted.delete(video);
}
