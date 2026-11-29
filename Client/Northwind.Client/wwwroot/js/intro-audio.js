/* ==========================================================================
   intro-audio.js — موتور صدای Web Audio API برای اینترو «فروغ آریا پارسیان»
   - پایبندی کامل به Autoplay Policy: AudioContext فقط پس از تعامل کاربر ساخته/resume می‌شود
   - پشتیبانی از fade-in 0.3s، fade-out 0.8s، قطع با fade-out 200ms در Skip
   - همگام‌سازی دقیق با لحظهٔ جاری تایم‌لاین هنگام فعال‌سازی میانهٔ پخش
   - ذخیرهٔ ترجیح کاربر در localStorage، احترام به موبایل و prefers-reduced-motion
   - متدهای در دسترس برای JS Interop: initAudio(), setMuted(bool), playCue(name), stop()
   ========================================================================== */

const DEFAULT_AUDIO_CONFIG = {
  enabled: true,
  autoStart: true,
  storageKey: 'aria_intro_audio_pref_v1',
  mobileDefaultMuted: false,
  fadeInMs: 140,
  fadeOutMs: 280,
  skipFadeOutMs: 120,
  masterGain: 0.92,
  bed: {
    mp3: 'audio/intro-bed.mp3',
    ogg: 'audio/intro-bed.ogg',
    gain: 0.68
  },
  cueBasePath: 'audio/sfx/',
  cues: {
    pulse: { file: 'pulse.mp3', gain: 0.75 },
    'whoosh-rise': { file: 'whoosh-rise.mp3', gain: 0.78 },
    'soft-impact': { file: 'soft-impact.mp3', gain: 0.80 },
    'word-tick': { file: 'word-tick.mp3', gain: 0.55 },
    'glass-glide': { file: 'glass-glide.mp3', gain: 0.72 },
    'ui-pop': { file: 'ui-pop.mp3', gain: 0.62 },
    'riser-up': { file: 'riser-up.mp3', gain: 0.76 },
    chime: { file: 'chime.mp3', gain: 0.88 },
    'swell-tail': { file: 'swell-tail.mp3', gain: 0.84 },
    'folder-click': { file: 'folder-click.mp3', gain: 0.86 },
    'folder-spill': { file: 'folder-spill.mp3', gain: 0.82 }
  }
};

let audioCfg = structuredClone(DEFAULT_AUDIO_CONFIG);
const rawBuffers = new Map();       // key -> ArrayBuffer
const decodedBuffers = new Map();   // key -> AudioBuffer
const activeSources = new Set();

let ctx = null;
let masterGain = null;
let bedGain = null;
let sfxGain = null;
let bedSource = null;

let muted = true;
let paused = false;
let initialized = false;
let outroActive = false;
let inExplicitControl = false;
let bedStartTimelineSec = -1;
let bedStartWallMs = 0;
let bedPreloadPromise = null;
let preloadPromise = null;
let decodePromise = null;
let stopTimer = 0;
let outroTimer = 0;
let outroSuspendTimer = 0;
let offsetScale = 1.0;

let timelineTimeProvider = null;
let stateChangeListener = null;

function assetUrl(rel) {
  return new URL(String(rel || '').replace(/^\/+/, ''), document.baseURI).href;
}

function mergeAudioConfig(over) {
  if (!over || typeof over !== 'object') return structuredClone(DEFAULT_AUDIO_CONFIG);
  return {
    ...DEFAULT_AUDIO_CONFIG,
    ...over,
    bed: { ...DEFAULT_AUDIO_CONFIG.bed, ...(over.bed || {}) },
    cues: { ...DEFAULT_AUDIO_CONFIG.cues, ...(over.cues || {}) }
  };
}

function pickBedUrls(bedCfg) {
  const urls = [];
  let canOgg = false;
  try {
    if (typeof Audio === 'function') {
      const probe = new Audio();
      canOgg = !!(probe.canPlayType && probe.canPlayType('audio/ogg; codecs="vorbis"'));
    }
  } catch { }
  if (canOgg && bedCfg.ogg) urls.push(bedCfg.ogg);
  if (bedCfg.mp3) urls.push(bedCfg.mp3);
  if (!canOgg && bedCfg.ogg) urls.push(bedCfg.ogg);
  return urls;
}

function notifyState() {
  if (typeof stateChangeListener === 'function') {
    try { stateChangeListener(getState()); } catch { }
  }
}

export function getSavedPreference() {
  try {
    const val = localStorage.getItem(audioCfg.storageKey || 'aria_intro_audio_pref_v1');
    return val === 'on' || val === 'off' ? val : null;
  } catch {
    return null;
  }
}

export function savePreference(isOn) {
  try {
    localStorage.setItem(audioCfg.storageKey || 'aria_intro_audio_pref_v1', isOn ? 'on' : 'off');
  } catch { }
}

export function hasUserGesture() {
  try {
    return !!(window.__ariaUserActivated || (navigator.userActivation && navigator.userActivation.hasBeenActive));
  } catch {
    return false;
  }
}

export function cameFromInternalLink() {
  try {
    if (window.__ariaInternalNav) return true;
    if (typeof sessionStorage !== 'undefined' && sessionStorage.getItem('aria_internal_nav_v1') === '1') {
      return true;
    }
    if (document.referrer) {
      const refUrl = new URL(document.referrer);
      return refUrl.origin === location.origin;
    }
  } catch { }
  return false;
}

export function resolveInitialIntent({ mobile, reducedMotion, config } = {}) {
  if (config) audioCfg = mergeAudioConfig(config);
  if (reducedMotion || !audioCfg.enabled) {
    return { shouldStartNow: false, wantsAudio: false, muted: true };
  }

  const saved = getSavedPreference();
  if (saved === 'off') {
    return { shouldStartNow: false, wantsAudio: false, muted: true };
  }
  if (mobile && audioCfg.mobileDefaultMuted === true && saved !== 'on') {
    return { shouldStartNow: false, wantsAudio: false, muted: true };
  }

  // تلاش فوری برای پخش با صدا در همان بار اول (حتی پیش از کلیک، در صورت اجازه مرورگر)
  return {
    shouldStartNow: audioCfg.autoStart !== false,
    wantsAudio: true,
    muted: false
  };
}

export function setTimelineTimeProvider(fn) {
  timelineTimeProvider = typeof fn === 'function' ? fn : null;
}

export function setStateChangeListener(fn) {
  stateChangeListener = typeof fn === 'function' ? fn : null;
}

export function setOffsetScale(scale) {
  offsetScale = typeof scale === 'number' && scale > 0.1 ? scale : 1.0;
}

export function configure(cfg) {
  if (cfg) audioCfg = mergeAudioConfig(cfg);
}

export function getState() {
  return {
    ready: !!(ctx && initialized),
    muted,
    paused,
    contextState: ctx ? ctx.state : 'uninitialized'
  };
}

async function fetchArrayBuffer(relPath) {
  try {
    const res = await fetch(assetUrl(relPath), { cache: 'force-cache' });
    if (!res.ok) return null;
    return await res.arrayBuffer();
  } catch {
    return null;
  }
}

export async function preload(cfg) {
  if (cfg) audioCfg = mergeAudioConfig(cfg);
  if (!audioCfg.enabled) return false;

  const bedTask = (async () => {
    if (bedPreloadPromise) {
      try { await bedPreloadPromise; } catch { }
    }
    if (!rawBuffers.has('__bed')) {
      const bedUrls = pickBedUrls(audioCfg.bed);
      for (const u of bedUrls) {
        const buf = await fetchArrayBuffer(u);
        if (buf) {
          rawBuffers.set('__bed', buf);
          break;
        }
      }
    }
    return rawBuffers.has('__bed');
  })();
  bedPreloadPromise = bedTask;

  const currentPromise = (async () => {
    if (preloadPromise) {
      try { await preloadPromise; } catch { }
    }
    const tasks = [bedTask];

    // پیش‌بارگذاری تمام افکت‌های SFX
    const base = String(audioCfg.cueBasePath || 'audio/sfx/').replace(/\/+$/, '') + '/';
    const cues = audioCfg.cues || {};
    for (const [name, entry] of Object.entries(cues)) {
      if (rawBuffers.has(name)) continue;
      const rel = typeof entry === 'string' ? entry : entry?.file;
      if (!rel) continue;
      const fullPath = rel.includes('/') ? rel : base + rel;
      tasks.push((async () => {
        const buf = await fetchArrayBuffer(fullPath);
        if (buf) rawBuffers.set(name, buf);
      })());
    }

    if (tasks.length > 0) await Promise.all(tasks);
    return true;
  })();

  preloadPromise = currentPromise;
  return currentPromise;
}

async function decodeKey(key) {
  if (!ctx || decodedBuffers.has(key)) return;
  const ab = rawBuffers.get(key);
  if (!ab) return;
  try {
    // slice(0) تا اگر decodeAudioData بافر را detach کرد، نسخه خام حفظ بماند
    const decoded = await ctx.decodeAudioData(ab.slice(0));
    decodedBuffers.set(key, decoded);
  } catch { }
}

async function ensureDecoded() {
  if (!ctx) return;
  const job = (async () => {
    if (decodePromise) {
      try { await decodePromise; } catch { }
    }
    const allPreload = preload();
    if (bedPreloadPromise) {
      try { await bedPreloadPromise; } catch { }
    }
    await decodeKey('__bed');
    await allPreload;

    const decodeJobs = [];
    for (const [key, ab] of rawBuffers.entries()) {
      if (decodedBuffers.has(key) || !ab) continue;
      decodeJobs.push(decodeKey(key));
    }

    if (decodeJobs.length > 0) await Promise.all(decodeJobs);
  })();
  decodePromise = job;
  return job;
}

function stopBedNode() {
  if (bedSource) {
    try { bedSource.onended = null; bedSource.stop(); } catch { }
    try { bedSource.disconnect(); } catch { }
    bedSource = null;
  }
  bedStartTimelineSec = -1;
  bedStartWallMs = 0;
}

function stopAllSfxNodes() {
  for (const src of activeSources) {
    try { src.onended = null; src.stop(); } catch { }
    try { src.disconnect(); } catch { }
  }
  activeSources.clear();
}

/* --------------------- رابط اصلی و متدهای JS Interop --------------------- */

export async function initAudio(options) {
  if (options && typeof options === 'object') {
    audioCfg = mergeAudioConfig(options);
  }
  if (!audioCfg.enabled) return getState();

  const AudioCtx = window.AudioContext || window.webkitAudioContext;
  if (!AudioCtx) return getState();

  clearTimeout(stopTimer);
  clearTimeout(outroTimer);
  clearTimeout(outroSuspendTimer);

  if (!ctx) {
    ctx = new AudioCtx();
    masterGain = ctx.createGain();
    bedGain = ctx.createGain();
    sfxGain = ctx.createGain();

    masterGain.gain.setValueAtTime(0.0001, ctx.currentTime);
    bedGain.gain.setValueAtTime(audioCfg.bed?.gain ?? 0.68, ctx.currentTime);
    sfxGain.gain.setValueAtTime(1.0, ctx.currentTime);

    bedGain.connect(masterGain);
    sfxGain.connect(masterGain);
    masterGain.connect(ctx.destination);
    initialized = true;
  }

  if (ctx && !ctx.__ariaStateHooked) {
    ctx.__ariaStateHooked = true;
    ctx.onstatechange = () => {
      if (inExplicitControl || outroActive || paused || bedSource) return;
      if (ctx && ctx.state === 'running' && getSavedPreference() !== 'off') {
        muted = false;
        const curSec = typeof timelineTimeProvider === 'function' ? timelineTimeProvider() : 0;
        syncToTime(curSec);
        notifyState();
      }
    };
  }

  if (ctx.state === 'suspended') {
    try {
      await Promise.race([
        ctx.resume(),
        new Promise((resolve) => setTimeout(resolve, 140))
      ]);
    } catch { }
  }

  await ensureDecoded();
  notifyState();
  return getState();
}

export async function tryAutoStart() {
  if (!audioCfg.enabled) {
    muted = true;
    notifyState();
    return { started: false, needsGesture: false, muted: true };
  }

  outroActive = false;
  muted = false;
  inExplicitControl = true;
  try {
    await initAudio();
  } finally {
    inExplicitControl = false;
  }

  if (muted) {
    notifyState();
    return { started: false, needsGesture: false, muted: true };
  }

  if (ctx && ctx.state === 'running') {
    const curSec = typeof timelineTimeProvider === 'function' ? timelineTimeProvider() : 0;
    syncToTime(curSec);
    notifyState();
    return { started: true, needsGesture: false, muted: false };
  }

  // مرورگر پخش خودکار صدادار پیش از تعامل را متوقف کرده؛ به محض اولین تعامل آماده باشد
  muted = true;
  notifyState();
  return { started: false, needsGesture: true, muted: true };
}

export async function setMuted(shouldMute, explicitTimeSec) {
  const nextMuted = !!shouldMute;
  muted = nextMuted;
  savePreference(!nextMuted);

  if (nextMuted) {
    if (ctx && masterGain) {
      const now = ctx.currentTime;
      const fadeSec = (audioCfg.skipFadeOutMs || 120) / 1000;
      masterGain.gain.cancelScheduledValues(now);
      masterGain.gain.setValueAtTime(Math.max(0.0001, masterGain.gain.value), now);
      masterGain.gain.linearRampToValueAtTime(0.0001, now + fadeSec);
      clearTimeout(stopTimer);
      stopTimer = setTimeout(() => {
        if (muted) {
          stopBedNode();
          stopAllSfxNodes();
        }
      }, (audioCfg.skipFadeOutMs || 120) + 25);
    }
    notifyState();
    return getState();
  }

  // فعال‌سازی صدا: ساخت/resume در تعامل کاربر + sync با لحظه جاری تایم‌لاین
  outroActive = false;
  inExplicitControl = true;
  try {
    await initAudio();
  } finally {
    inExplicitControl = false;
  }
  if (muted) return getState(); // در صورت تغییر هم‌زمان

  if (!ctx || ctx.state !== 'running') {
    muted = true;
    notifyState();
    return getState();
  }

  const curSec = typeof explicitTimeSec === 'number'
    ? explicitTimeSec
    : (typeof timelineTimeProvider === 'function' ? timelineTimeProvider() : 0);

  syncToTime(curSec);
  notifyState();
  return getState();
}

export function syncToTime(timelineTimeSec = 0) {
  if (muted || paused || outroActive || !ctx || ctx.state !== 'running') return;
  clearTimeout(stopTimer);
  clearTimeout(outroTimer);
  clearTimeout(outroSuspendTimer);

  const now = ctx.currentTime;
  const fadeInSec = Math.max(0.05, (audioCfg.fadeInMs || 300) / 1000);

  // Fade-in نرم ۰.۳ ثانیه‌ای روی خروجی اصلی
  masterGain.gain.cancelScheduledValues(now);
  masterGain.gain.setValueAtTime(Math.max(0.0001, masterGain.gain.value), now);
  masterGain.gain.linearRampToValueAtTime(audioCfg.masterGain ?? 0.92, now + fadeInSec);

  bedGain.gain.cancelScheduledValues(now);
  bedGain.gain.setValueAtTime(audioCfg.bed?.gain ?? 0.68, now);

  const bedBuf = decodedBuffers.get('__bed');
  if (!bedBuf) return;

  if (bedSource && bedStartTimelineSec >= 0) {
    const elapsedSec = (performance.now() - bedStartWallMs) / 1000;
    const expectedSec = bedStartTimelineSec + elapsedSec;
    if (Math.abs(expectedSec - timelineTimeSec) < 0.25) {
      return;
    }
  }

  const bedOffset = Math.max(0, timelineTimeSec * offsetScale);
  if (bedOffset >= bedBuf.duration - 0.15) {
    stopBedNode();
    return;
  }

  stopBedNode();
  const src = ctx.createBufferSource();
  src.buffer = bedBuf;
  src.connect(bedGain);
  src.onended = () => {
    if (bedSource === src) {
      bedSource = null;
      bedStartTimelineSec = -1;
      bedStartWallMs = 0;
    }
  };
  try {
    src.start(now, bedOffset);
    bedSource = src;
    bedStartTimelineSec = timelineTimeSec;
    bedStartWallMs = performance.now();
  } catch { }
}

export function playCue(name, options) {
  if (muted || paused || outroActive || !ctx || ctx.state !== 'running' || !name) return false;
  const buf = decodedBuffers.get(name);
  if (!buf) {
    if (decodePromise && !options?.__retried) {
      const scheduledAt = performance.now();
      decodePromise.then(() => {
        if (performance.now() - scheduledAt <= 220) {
          playCue(name, { ...(options || {}), __retried: true });
        }
      }).catch(() => { });
    }
    return false;
  }

  const entry = audioCfg.cues?.[name];
  const cfgGain = typeof entry === 'object' && entry !== null ? (entry.gain ?? 0.8) : 0.8;
  const vol = typeof options?.gain === 'number' ? options.gain : cfgGain;

  const src = ctx.createBufferSource();
  src.buffer = buf;
  if (typeof options?.rate === 'number' && options.rate > 0.5 && options.rate < 2.0) {
    src.playbackRate.setValueAtTime(options.rate, ctx.currentTime);
  }
  const g = ctx.createGain();
  g.gain.setValueAtTime(vol, ctx.currentTime);
  src.connect(g);
  g.connect(sfxGain);

  activeSources.add(src);
  src.onended = () => {
    activeSources.delete(src);
    try { src.disconnect(); g.disconnect(); } catch { }
  };

  try {
    src.start(ctx.currentTime);
    return true;
  } catch {
    activeSources.delete(src);
    return false;
  }
}

export function triggerSilenceDuck(durationMs = 100) {
  if (muted || paused || !ctx || !bedGain || ctx.state !== 'running') return;
  const now = ctx.currentTime;
  const dur = Math.max(0.04, durationMs / 1000);
  const targetGain = audioCfg.bed?.gain ?? 0.68;

  bedGain.gain.cancelScheduledValues(now);
  bedGain.gain.setValueAtTime(Math.max(0.001, bedGain.gain.value), now);
  bedGain.gain.linearRampToValueAtTime(0.008, now + 0.015);
  bedGain.gain.setValueAtTime(0.008, now + dur);
  bedGain.gain.linearRampToValueAtTime(targetGain, now + dur + 0.14);
}

export function fadeOutOutro(fadeMs) {
  outroActive = true;
  if (!ctx || !bedGain || muted) return;
  const durMs = typeof fadeMs === 'number' ? fadeMs : (audioCfg.fadeOutMs || 800);
  const now = ctx.currentTime;
  const fadeSec = Math.max(0.1, durMs / 1000);

  // موسیقی زمینه با fade-out 0.8s محو می‌شود؛ دُم ریورب swell-tail طبیعی روی Hero ادامه یافته و بعد قطع می‌شود
  bedGain.gain.cancelScheduledValues(now);
  bedGain.gain.setValueAtTime(Math.max(0.0001, bedGain.gain.value), now);
  bedGain.gain.linearRampToValueAtTime(0.0001, now + fadeSec);

  clearTimeout(outroTimer);
  clearTimeout(outroSuspendTimer);
  outroTimer = setTimeout(() => {
    stopBedNode();
    // پس از اتمام دم ریوربِ Hero، موتور صوتی به‌آرامی بسته می‌شود
    if (ctx && masterGain) {
      const t = ctx.currentTime;
      masterGain.gain.cancelScheduledValues(t);
      masterGain.gain.setValueAtTime(Math.max(0.0001, masterGain.gain.value), t);
      masterGain.gain.linearRampToValueAtTime(0.0001, t + 0.25);
    }
    outroSuspendTimer = setTimeout(() => {
      stopAllSfxNodes();
      if (ctx && ctx.state === 'running') {
        try { ctx.suspend(); } catch { }
      }
      notifyState();
    }, 180);
  }, durMs + 380);
}

export function stop(fadeMs = 200) {
  outroActive = true;
  clearTimeout(stopTimer);
  clearTimeout(outroTimer);
  clearTimeout(outroSuspendTimer);
  if (!ctx || !masterGain) return;

  const ms = Math.max(20, typeof fadeMs === 'number' ? fadeMs : (audioCfg.skipFadeOutMs || 200));
  const now = ctx.currentTime;
  masterGain.gain.cancelScheduledValues(now);
  masterGain.gain.setValueAtTime(Math.max(0.0001, masterGain.gain.value), now);
  masterGain.gain.linearRampToValueAtTime(0.0001, now + ms / 1000);

  stopTimer = setTimeout(() => {
    stopBedNode();
    stopAllSfxNodes();
    if (ctx && ctx.state === 'running') {
      try { ctx.suspend(); } catch { }
    }
    notifyState();
  }, ms + 30);
}

export function pause() {
  if (paused) return;
  paused = true;
  if (ctx && ctx.state === 'running') {
    stopBedNode();
    try { ctx.suspend(); } catch { }
  }
  notifyState();
}

export async function resume(currentTimeSec = 0) {
  if (!paused) return;
  paused = false;
  if (muted || outroActive || !ctx) {
    notifyState();
    return;
  }
  if (ctx.state === 'suspended') {
    inExplicitControl = true;
    try { await ctx.resume(); } catch { }
    finally { inExplicitControl = false; }
  }
  syncToTime(currentTimeSec);
  notifyState();
}

export function dispose() {
  clearTimeout(stopTimer);
  clearTimeout(outroTimer);
  clearTimeout(outroSuspendTimer);
  timelineTimeProvider = null;
  stateChangeListener = null;
  stopBedNode();
  stopAllSfxNodes();
  paused = false;
  outroActive = false;
  inExplicitControl = false;
  if (ctx) {
    try { ctx.close(); } catch { }
    ctx = null;
  }
  masterGain = null;
  bedGain = null;
  sfxGain = null;
  initialized = false;
}
