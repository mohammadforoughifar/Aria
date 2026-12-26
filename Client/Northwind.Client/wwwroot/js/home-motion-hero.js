// Silent playback with a static poster fallback; respect the device's reduced-motion setting.
const mounted = new WeakSet();

export function mount(video) {
  if (!video || mounted.has(video)) return;
  mounted.add(video);
  video.muted = true;
  video.playsInline = true;
  video.controls = false;
  const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  if (!reduced && !video.error) {
    const result = video.play();
    if (result && typeof result.catch === 'function') result.catch(() => {});
  }
}

export function unmount(video) {
  if (!video || !mounted.has(video)) return;
  video.pause();
  mounted.delete(video);
}
