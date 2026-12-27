/* ============================================================================
   intro.js — موتور موشن اینترو سینمایی «فروغ آریا پارسیان»
   ----------------------------------------------------------------------------
   ساختار صحنه‌ها:
     - صحنه ۱: تپش نقطه مرکزی + شبکهٔ نقطه‌ای ظریف
     - صحنه ۲: موج نور افقی و باز شدن پرده به آبی روشن
     - صحنه ۳: تایتل اصلی برند کلمه‌به‌کلمه
     - صحنه ۷: همگرایی ذرات به حلقه -> لوگو و نام شرکت
     - صحنه ۸: انتقال نرمِ بدون برش به پس‌زمینهٔ تیره و جایگاه پوشه
     - صحنه ۹: پوشهٔ شیشه‌ای، کلیک کرسر، فوران آبشاری کارت‌ها به پایین + ScrollTrigger
   ============================================================================ */

import * as audio from './intro-audio.js?v=20261130-4';
import { getRestIconMarkup } from './module-icons.js?v=20261130-4';

let dynamicModulesOverride = null;

function isImageIconPath(val) {
  if (!val || typeof val !== 'string') return false;
  const s = val.trim();
  return s.startsWith('/') || /^https?:\/\//i.test(s) || s.startsWith('data:image/') || /\.(svg|png|jpe?g|webp|avif|gif|ico)(?:[?#].*)?$/i.test(s);
}

function renderBurstCardIcon(iconBox, mod) {
  if (!iconBox || !mod) return;
  iconBox.innerHTML = '';
  const iconVal = mod.icon || mod.id;
  if (isImageIconPath(iconVal)) {
    const img = document.createElement('img');
    img.src = iconVal;
    img.alt = '';
    img.style.width = '78%';
    img.style.height = '78%';
    img.style.objectFit = 'contain';
    img.style.display = 'block';
    img.style.borderRadius = '6px';
    iconBox.appendChild(img);
    return;
  }
  iconBox.innerHTML = typeof getRestIconMarkup === 'function'
    ? getRestIconMarkup(iconVal)
    : (MODULE_ICONS_SVG[iconVal] || MODULE_ICONS_SVG.file);
}

const DEFAULT_MODULES = [
  { id: 'automation', title: 'اتوماسیون اداری', subtitle: 'ماژول نرم‌افزاری فروغ آریا', icon: 'mail', href: '/catalog?cat=tools' },
  { id: 'workorder', title: 'دستور کار', subtitle: 'ماژول نرم‌افزاری فروغ آریا', icon: 'list', href: '/catalog?cat=manufacturing' },
  { id: 'pos', title: 'سامانه فروشگاهی', subtitle: 'ماژول نرم‌افزاری فروغ آریا', icon: 'cart', href: '/catalog?cat=sales' },
  { id: 'erp-hr', title: 'برنامه‌ریزی منابع سازمان / مدیریت منابع انسانی', subtitle: 'ماژول نرم‌افزاری فروغ آریا', icon: 'users', href: '/catalog?cat=hr' },
  { id: 'tax', title: 'سامانه مودیان', subtitle: 'ماژول نرم‌افزاری فروغ آریا', icon: 'shield', href: '/systems' },
  { id: 'archive', title: 'آرشیو اسناد و مدارک', subtitle: 'ماژول نرم‌افزاری فروغ آریا', icon: 'file', href: '/catalog?cat=warehouse' },
  { id: 'messenger', title: 'پیام‌رسان', subtitle: 'ماژول نرم‌افزاری فروغ آریا', icon: 'message', href: '/catalog?cat=mobile' }
];

const DEFAULT_CONFIG = {
  behavior: {
    enabled: true,
    sessionKey: 'aria_intro_seen_v1',
    playOncePerSession: false,
    allowEscToSkip: true,
    allowQueryReplay: true,
    reducedMotionDurationMs: 420
  },
  colors: {
    bgDeep: '#061024',
    bgNavy: '#0B1F3A',
    bgLightBlue: '#EBF3FF',
    bgLightBlueSoft: '#D5E6FF',
    bgWarmWhite: '#FAF8F3',
    blueRoyal: '#1E3A8A',
    bluePrimary: '#2563EB',
    blueLight: '#60A5FA',
    accentGold: '#F59E0B',
    accentGoldLight: '#FBBF24',
    accentGoldGlow: '#FDE68A',
    inkDark: '#0B1F3A',
    inkMuted: '#334155',
    inkLight: '#F8FAFC',
    inkLightMuted: '#93C5FD'
  },
  timings: {
    desktop: {
      total: 4.35,
      scene1End: 0.275,
      scene2End: 0.5,
      scene3End: 1.075,
      scene7End: 1.65,
      scene8End: 1.85,
      scene9End: 4.35
    },
    mobile: {
      total: 3.63,
      scene1End: 0.21,
      scene2End: 0.39,
      scene3End: 0.83,
      scene7End: 1.28,
      scene8End: 1.43,
      scene9End: 3.63
    }
  },
  brand: {
    companyName: 'فروغ آریا پارسیان',
    mainTitle: 'نرم‌افزارهای یکپارچه فروغ آریا',
    englishSubtitle: 'Foroogh Arya Integrated Software',
    logoPath: 'images/logo.svg',
    logoAlt: 'لوگوی فروغ آریا پارسیان',
    skipLabel: 'رد کردن',
    replayLabel: 'پخش مجدد',
    soundOnLabel: 'فعال‌سازی صدا',
    soundOnSub: 'Sound on',
    soundOffLabel: 'صدا روشن'
  },
  folderScene: {
    subtitle: 'ماژول نرم‌افزاری فروغ آریا',
    dockEyebrow: 'اکوسیستم یکپارچه فروغ آریا پارسیان',
    dockTitle: 'هفت ماژول یکپارچه، یک هستهٔ مشترک',
    dockSub: 'پروندهٔ نرم‌افزارهای سازمانی آمادهٔ پیاده‌سازی برای ساماندهی و رشد کسب‌وکار شما',
    scrollPrompt: 'برای دیدن نرم‌افزارها و ماژول‌ها اسکرول کنید',
    sectionTitle: 'نرم‌افزارها و ماژول‌ها',
    desktopCardCount: 14,
    mobileCardCount: 7,
    maxFloatPx: 5,
    scrollHintFadePx: 30,
    colors: {
      cardDark: '#081734',
      cardBlue: '#2563EB',
      cardBlueBright: '#60A5FA',
      cardGoldGlow: '#F59E0B',
      folderGlass: '#1E3A8A',
      folderRim: '#93C5FD'
    },
    modules: DEFAULT_MODULES
  },
  audio: {
    enabled: true,
    autoStart: true,
    storageKey: 'aria_intro_audio_pref_v1',
    mobileDefaultMuted: false,
    referenceTotalSec: 10.0,
    cueReferenceScene8Sec: 3.7,
    cueReferenceScene9Sec: 6.5,
    fadeInMs: 140,
    fadeOutMs: 280,
    skipFadeOutMs: 120,
    masterGain: 0.92,
    bed: { mp3: 'audio/intro-bed.mp3', ogg: 'audio/intro-bed.ogg', gain: 0.68 },
    cueBasePath: 'audio/sfx/',
    cues: {
      pulse: { file: 'pulse.mp3', gain: 0.75 },
      'whoosh-rise': { file: 'whoosh-rise.mp3', gain: 0.78 },
      'soft-impact': { file: 'soft-impact.mp3', gain: 0.80 },
      'word-tick': { file: 'word-tick.mp3', gain: 0.55 },
      'glass-glide': { file: 'glass-glide.mp3', gain: 0.72 },
      'ui-pop': { file: 'ui-pop.mp3', gain: 0.56 },
      'riser-up': { file: 'riser-up.mp3', gain: 0.76 },
      chime: { file: 'chime.mp3', gain: 0.86 },
      'swell-tail': { file: 'swell-tail.mp3', gain: 0.82 },
      'folder-click': { file: 'folder-click.mp3', gain: 0.86 },
      'folder-spill': { file: 'folder-spill.mp3', gain: 0.82 }
    },
    scenes: [
      { scene: 1, sfx: 'pulse', timeMs: 60, subCues: [{ sfx: 'pulse', timeMs: 310 }] },
      { scene: 2, sfx: 'whoosh-rise', timeMs: 560 },
      { scene: 3, sfx: 'soft-impact', timeMs: 1020, subCues: [{ sfx: 'word-tick', timeMs: 1110 }, { sfx: 'word-tick', timeMs: 1200 }, { sfx: 'word-tick', timeMs: 1290 }, { sfx: 'word-tick', timeMs: 1380 }] },
      { scene: 7, sfx: 'riser-up', timeMs: 2160, subCues: [{ sfx: 'chime', timeMs: 2680 }] },
      { scene: 8, sfx: 'glass-glide', timeMs: 3260 },
      {
        scene: 9,
        sfx: 'folder-click',
        timeMs: 4350,
        subCues: [
          { sfx: 'folder-spill', timeMs: 4450 },
          { sfx: 'ui-pop', timeMs: 4530, rate: 0.96, gain: 0.48 },
          { sfx: 'ui-pop', timeMs: 4660, rate: 1.03, gain: 0.52 },
          { sfx: 'ui-pop', timeMs: 4800, rate: 1.08, gain: 0.54 },
          { sfx: 'ui-pop', timeMs: 4940, rate: 0.99, gain: 0.52 },
          { sfx: 'ui-pop', timeMs: 5090, rate: 1.06, gain: 0.50 },
          { sfx: 'ui-pop', timeMs: 5250, rate: 0.95, gain: 0.46 },
          { sfx: 'ui-pop', timeMs: 5410, rate: 1.04, gain: 0.44 },
          { sfx: 'ui-pop', timeMs: 5590, rate: 1.10, gain: 0.40 },
          { sfx: 'swell-tail', timeMs: 5770 }
        ]
      }
    ]
  },
  performance: {
    maxDpr: 1.5,
    maxDprMobile: 1.25,
    desktopParticleCount: 110,
    mobileParticleCount: 50,
    mobileBreakpoint: 768
  }
};

const FALLBACK_LOGO_SVG = `<svg viewBox="0 0 96 96" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
  <defs>
    <linearGradient id="imFbBg" x1="8" y1="8" x2="88" y2="88" gradientUnits="userSpaceOnUse">
      <stop offset="0%" stop-color="#2563EB"/><stop offset="55%" stop-color="#1E3A8A"/><stop offset="100%" stop-color="#0B1F3A"/>
    </linearGradient>
    <linearGradient id="imFbGold" x1="28" y1="22" x2="72" y2="54" gradientUnits="userSpaceOnUse">
      <stop offset="0%" stop-color="#FDE68A"/><stop offset="55%" stop-color="#F59E0B"/><stop offset="100%" stop-color="#D97706"/>
    </linearGradient>
  </defs>
  <rect x="6" y="6" width="84" height="84" rx="24" fill="url(#imFbBg)"/>
  <path d="M29 67V31.5C29 29.8 30.3 28.5 32 28.5H65.5" stroke="#FFF" stroke-width="7.2" stroke-linecap="round" stroke-linejoin="round"/>
  <path d="M29 49.5H54" stroke="url(#imFbGold)" stroke-width="7.2" stroke-linecap="round"/>
  <circle cx="67.5" cy="28.5" r="7.5" fill="url(#imFbGold)"/>
</svg>`;

const MODULE_ICONS_SVG = {
  mail: '<svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="5" width="18" height="14" rx="2"/><polyline points="3 7 12 13 21 7"/></svg>',
  list: '<svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M9 6h11"/><path d="M9 12h11"/><path d="M9 18h11"/><polyline points="3 6 4.5 7.5 7 5"/><polyline points="3 12 4.5 13.5 7 11"/><polyline points="3 18 4.5 19.5 7 17"/></svg>',
  cart: '<svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="9" cy="20" r="1.5"/><circle cx="18" cy="20" r="1.5"/><path d="M2.5 3.5h2.5l2.2 11a2 2 0 0 0 2 1.6h8.7a2 2 0 0 0 1.9-1.4L21.5 8H6.2"/></svg>',
  users: '<svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg>',
  shield: '<svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/><polyline points="9 12 11 14 15 10"/></svg>',
  file: '<svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 20h16a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2z"/><path d="M8 13h8"/><path d="M8 16h5"/></svg>',
  message: '<svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/></svg>'
};

/* ------------------------------- وضعیت ماژول ------------------------------- */
let state = null;
let lastMountArgs = null;
let activeHandoffCleanup = null;

function mergeConfig(base, over) {
  if (!over || typeof over !== 'object') return structuredClone(base);
  const out = Array.isArray(base) ? base.slice() : { ...base };
  for (const key of Object.keys(over)) {
    const bv = out[key];
    const ov = over[key];
    if (ov && typeof ov === 'object' && !Array.isArray(ov) && bv && typeof bv === 'object' && !Array.isArray(bv)) {
      out[key] = mergeConfig(bv, ov);
    } else if (ov !== undefined) {
      out[key] = ov;
    }
  }
  return out;
}

function assetUrl(rel) {
  return new URL(String(rel || '').replace(/^\/+/, ''), document.baseURI).href;
}

function loadScriptOnce(src, globalCheck, timeoutMs = 4500) {
  if (globalCheck()) return Promise.resolve();
  return new Promise((resolve, reject) => {
    let settled = false;
    const done = (ok, err) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      if (ok) resolve();
      else reject(err || new Error(`Failed to load ${src}`));
    };
    const timer = setTimeout(() => done(false, new Error(`Timeout loading ${src}`)), timeoutMs);

    const existing = document.querySelector(`script[data-im-lib="${src}"]`);
    if (existing) {
      if (globalCheck()) return done(true);
      existing.addEventListener('load', () => done(true), { once: true });
      existing.addEventListener('error', () => done(false, new Error('Script load failed')), { once: true });
      return;
    }
    const s = document.createElement('script');
    s.src = src;
    s.async = true;
    s.dataset.imLib = src;
    s.onload = () => done(true);
    s.onerror = () => done(false, new Error(`Failed to load ${src}`));
    document.head.appendChild(s);
  });
}

async function loadConfig(path) {
  let timer = 0;
  try {
    const controller = typeof AbortController === 'function' ? new AbortController() : null;
    if (controller) timer = setTimeout(() => controller.abort(), 1200);
    const res = await fetch(assetUrl(path || 'intro.config.json'), {
      cache: 'no-cache',
      signal: controller ? controller.signal : undefined
    });
    if (!res.ok) return structuredClone(DEFAULT_CONFIG);
    const json = await res.json();
    return mergeConfig(DEFAULT_CONFIG, json);
  } catch {
    return structuredClone(DEFAULT_CONFIG);
  } finally {
    if (timer) clearTimeout(timer);
  }
}

function checkReducedMotion() {
  return !!(window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches);
}

function isMobileContext(cfg, heroSection = false) {
  const bp = cfg.performance.mobileBreakpoint || 768;
  if (heroSection) return window.innerWidth <= bp;
  return window.innerWidth <= bp || window.innerHeight > window.innerWidth;
}

function queryFlag() {
  const qs = window.location.search || '';
  if (/[?&]intro=(1|replay|true)\b/i.test(qs)) return 'replay';
  if (/[?&]intro=(0|skip|off)\b/i.test(qs)) return 'skip';
  return null;
}

function hasSeenSession(cfg) {
  try { return sessionStorage.getItem(cfg.behavior.sessionKey) === '1'; }
  catch { return false; }
}

function markSeenSession(cfg) {
  try { sessionStorage.setItem(cfg.behavior.sessionKey, '1'); } catch { }
}

function clearBootFlags() {
  const root = document.documentElement;
  root.classList.remove('im-boot-pending', 'im-boot-reduced', 'im-lock');
}

function instantScrollTo(y) {
  const top = Math.max(0, Math.round(y));
  try {
    window.scrollTo({ top, left: 0, behavior: 'instant' });
  } catch {
    window.scrollTo(0, top);
  }
}

function dismissOverlay(overlay) {
  if (!overlay) return;
  overlay.classList.add('is-dismissed');
  overlay.style.display = 'none';
}

/* ------------------------------- رنگ و ابزار ------------------------------- */
function hexToRgb(hex) {
  const m = String(hex || '').replace('#', '').trim();
  const full = m.length === 3 ? m.split('').map((c) => c + c).join('') : m.padEnd(6, '0');
  const n = parseInt(full, 16);
  return { r: (n >> 16) & 255, g: (n >> 8) & 255, b: n & 255 };
}

function rgba(rgb, a) {
  return `rgba(${rgb.r},${rgb.g},${rgb.b},${Math.max(0, Math.min(1, a)).toFixed(3)})`;
}

function mixRgb(a, b, t) {
  const k = Math.max(0, Math.min(1, t));
  return {
    r: Math.round(a.r + (b.r - a.r) * k),
    g: Math.round(a.g + (b.g - a.g) * k),
    b: Math.round(a.b + (b.b - a.b) * k)
  };
}

function cfgColorHex(rgb) {
  return `rgb(${rgb.r},${rgb.g},${rgb.b})`;
}

function applyThemeVars(overlay, c) {
  const map = {
    '--im-bg-deep': c.bgDeep,
    '--im-bg-navy': c.bgNavy,
    '--im-bg-light': c.bgLightBlue,
    '--im-bg-warm': c.bgWarmWhite,
    '--im-blue-royal': c.blueRoyal,
    '--im-blue-primary': c.bluePrimary,
    '--im-blue-light': c.blueLight,
    '--im-gold': c.accentGold,
    '--im-gold-light': c.accentGoldLight,
    '--im-gold-glow': c.accentGoldGlow,
    '--im-ink-dark': c.inkDark,
    '--im-ink-muted': c.inkMuted,
    '--im-ink-light': c.inkLight,
    '--im-ink-light-muted': c.inkLightMuted
  };
  for (const [k, v] of Object.entries(map)) {
    if (v) overlay.style.setProperty(k, v);
  }
}

/* ----------------------------- ساخت محتوای DOM ----------------------------- */
function createLogoElement(cfg) {
  const wrap = document.createElement('div');
  wrap.style.width = '100%';
  wrap.style.height = '100%';
  wrap.style.display = 'grid';
  wrap.style.placeItems = 'center';

  const path = cfg.brand && cfg.brand.logoPath;
  if (path) {
    const img = document.createElement('img');
    img.src = assetUrl(path);
    img.alt = cfg.brand.logoAlt || cfg.brand.companyName || '';
    img.decoding = 'async';
    img.onerror = () => { wrap.innerHTML = FALLBACK_LOGO_SVG; };
    wrap.appendChild(img);
  } else {
    wrap.innerHTML = FALLBACK_LOGO_SVG;
  }
  return wrap;
}

function populateBurstCards(burstLayer, cfg, mobile) {
  if (!burstLayer) return { allCards: [], bridgeCards: [] };
  burstLayer.innerHTML = '';

  const folderCfg = cfg.folderScene || DEFAULT_CONFIG.folderScene;
  const sourceModules = (Array.isArray(dynamicModulesOverride) && dynamicModulesOverride.length > 0)
    ? dynamicModulesOverride
    : (Array.isArray(folderCfg.modules) && folderCfg.modules.length >= 7 ? folderCfg.modules : DEFAULT_MODULES);
  const modules = sourceModules.slice(0, 7);

  const totalCount = mobile
    ? Math.min(14, Math.max(7, folderCfg.mobileCardCount || 7))
    : Math.min(30, Math.max(7, folderCfg.desktopCardCount || 14));

  const subtitleFallback = folderCfg.subtitle || 'ماژول نرم‌افزاری فروغ آریا';

  const bridgeIndices = new Set();
  const bridgeStart = Math.max(0, totalCount - modules.length);
  for (let i = bridgeStart; i < totalCount; i++) bridgeIndices.add(i);

  const allCards = [];
  const bridgeCards = [];

  for (let i = 0; i < totalCount; i++) {
    const modIndex = i % modules.length;
    const mod = modules[modIndex];
    const isBridge = bridgeIndices.has(i);

    const wrap = document.createElement('div');
    wrap.className = 'im-fcard-wrap';
    wrap.style.position = 'absolute';
    wrap.style.top = '0px';
    wrap.style.left = '0px';
    wrap.setAttribute('aria-hidden', 'true');
    if (isBridge) wrap.dataset.bridgeModule = mod.id;

    const card = document.createElement('div');
    const amberRim = isBridge ? (modIndex % 3 === 1) : (i % 5 === 2);
    card.className = 'im-fcard' + (amberRim ? ' is-amber-rim' : '');
    card.setAttribute('dir', 'rtl');

    const iconBox = document.createElement('span');
    iconBox.className = 'im-fcard__icon';
    renderBurstCardIcon(iconBox, mod);

    const body = document.createElement('div');
    body.className = 'im-fcard__body';

    const title = document.createElement('span');
    title.className = 'im-fcard__title';
    title.textContent = mod.title;

    const sub = document.createElement('span');
    sub.className = 'im-fcard__sub';
    sub.textContent = mod.subtitle || subtitleFallback;

    body.append(title, sub);
    card.append(iconBox, body);
    wrap.appendChild(card);
    burstLayer.appendChild(wrap);

    const entry = {
      index: i,
      total: totalCount,
      moduleId: mod.id,
      moduleIndex: modIndex,
      isBridge,
      wrap,
      card,
      iconBox,
      titleEl: title,
      subEl: sub
    };
    allCards.push(entry);
    if (isBridge) bridgeCards.push(entry);
  }

  return { allCards, bridgeCards };
}

function populateStage(stage, cfg, mobile, opts = {}) {
  const q = (sel) => stage.querySelector(sel);

  const skipParent = stage.parentElement;
  const skipText = skipParent && skipParent.querySelector('[data-im-el="skipText"]');
  if (skipText) skipText.textContent = cfg.brand.skipLabel || 'رد کردن';
  const replayText = skipParent && skipParent.querySelector('[data-im-el="replayText"]');
  if (replayText) replayText.textContent = cfg.brand.replayLabel || 'پخش مجدد';

  // Scene 3
  const eyebrow = q('[data-im-el="eyebrow"]');
  if (eyebrow) eyebrow.textContent = cfg.brand.companyName;

  const titleEl = q('[data-im-el="mainTitle"]');
  const wordEls = [];
  if (titleEl) {
    titleEl.innerHTML = '';
    const words = String(cfg.brand.mainTitle || '').trim().split(/\s+/).filter(Boolean);
    words.forEach((word) => {
      const mask = document.createElement('span');
      mask.className = 'im-word-mask';
      const inner = document.createElement('span');
      inner.className = word.includes('یکپارچه') ? 'im-word im-word--accent' : 'im-word';
      inner.textContent = word;
      mask.appendChild(inner);
      titleEl.appendChild(mask);
      wordEls.push(inner);
    });
  }

  const subEl = q('[data-im-el="enSubtitle"]');
  let subInner = null;
  if (subEl) {
    subEl.innerHTML = '';
    subInner = document.createElement('span');
    subInner.className = 'im-sub-inner';
    subInner.textContent = cfg.brand.englishSubtitle || '';
    subEl.appendChild(subInner);
  }

  // Scene 7: Company Logo
  const logoMedia = q('[data-im-el="logoMedia"]');
  const logoName = q('[data-im-el="logoName"]');
  const logoSub = q('[data-im-el="logoSub"]');
  if (logoMedia) {
    logoMedia.innerHTML = '';
    logoMedia.appendChild(createLogoElement(cfg));
  }
  if (logoName) logoName.textContent = cfg.brand.companyName;
  if (logoSub) logoSub.textContent = cfg.brand.englishSubtitle;

  // Scene 9: Glass Folder + Burst Cards + Scroll Prompt
  const folderEmblem = q('[data-im-el="folderEmblem"]');
  if (folderEmblem) {
    folderEmblem.innerHTML = '';
    folderEmblem.appendChild(createLogoElement(cfg));
  }
  const scrollHintText = q('[data-im-el="scrollHintText"]');
  if (scrollHintText) {
    scrollHintText.textContent = (cfg.folderScene && cfg.folderScene.scrollPrompt)
      || 'برای دیدن نرم‌افزارها و ماژول‌ها اسکرول کنید';
  }
  const dockCaption = q('[data-im-el="dockCaption"]');
  const dockEyebrow = q('[data-im-el="dockEyebrow"]');
  const dockTitle = q('[data-im-el="dockTitle"]');
  const dockSub = q('[data-im-el="dockSub"]');
  if (dockEyebrow && cfg.folderScene?.dockEyebrow) dockEyebrow.textContent = cfg.folderScene.dockEyebrow;
  if (dockTitle && cfg.folderScene?.dockTitle) dockTitle.textContent = cfg.folderScene.dockTitle;
  if (dockSub && cfg.folderScene?.dockSub) dockSub.textContent = cfg.folderScene.dockSub;

  const burstLayer = q('[data-im-el="burstLayer"]');
  const burstData = opts.skipBurst
    ? { allCards: [], bridgeCards: [] }
    : populateBurstCards(burstLayer, cfg, mobile);

  // Reduced-Motion DOM
  const rLogo = q('[data-im-el="reducedLogo"]');
  const rTitle = q('[data-im-el="reducedTitle"]');
  const rSub = q('[data-im-el="reducedSub"]');
  if (rLogo) {
    rLogo.innerHTML = '';
    rLogo.appendChild(createLogoElement(cfg));
  }
  if (rTitle) rTitle.textContent = cfg.brand.mainTitle;
  if (rSub) rSub.textContent = cfg.brand.englishSubtitle;

  return {
    scenes: {
      brand: q('[data-im-scene="brand"]'),
      logo: q('[data-im-scene="logo"]'),
      folder: q('[data-im-scene="folder"]'),
      reduced: q('[data-im-scene="reduced"]')
    },
    els: {
      eyebrow,
      wordEls,
      titleRule: q('[data-im-el="titleRule"]'),
      subInner,
      logoWrap: q('[data-im-el="logoWrap"]'),
      folderStage: q('[data-im-el="folderStage"]'),
      folderGlow: q('[data-im-el="folderGlow"]'),
      folderBox: q('[data-im-el="folderBox"]'),
      folderBack: q('[data-im-el="folderBack"]'),
      folderEmblem,
      folderFront: q('[data-im-el="folderFront"]'),
      folderRipple: q('[data-im-el="folderRipple"]'),
      folderCursor: q('[data-im-el="folderCursor"]'),
      dockCaption,
      burstLayer,
      burstCards: burstData.allCards,
      bridgeCards: burstData.bridgeCards,
      scrollHint: q('[data-im-el="scrollHint"]'),
      reducedCard: q('[data-im-el="reducedCard"]'),
      progressFill: skipParent && skipParent.querySelector('[data-im-el="progressFill"]')
    }
  };
}

/* ----------------------------- ذرات همگرایی صحنه ۷ ----------------------------- */
function createParticles(count) {
  const list = [];
  for (let i = 0; i < count; i++) {
    const angle = (i / count) * Math.PI * 2;
    const isGold = i % 7 === 0;
    list.push({
      angle,
      jitterAngle: (Math.sin(i * 17.3) * 0.5) * 0.35,
      distFactor: 0.48 + ((i * 37) % 100) / 140,
      radius: isGold ? 2.6 + (i % 3) * 0.7 : 1.7 + (i % 3) * 0.55,
      isGold,
      phase: i * 0.41
    });
  }
  return list;
}

function buildPalette(colors) {
  return {
    bgDeep: hexToRgb(colors.bgDeep),
    bgNavy: hexToRgb(colors.bgNavy),
    bgLightBlue: hexToRgb(colors.bgLightBlue),
    bgLightBlueSoft: hexToRgb(colors.bgLightBlueSoft),
    bgWarmWhite: hexToRgb(colors.bgWarmWhite),
    blueRoyal: hexToRgb(colors.blueRoyal),
    bluePrimary: hexToRgb(colors.bluePrimary),
    blueLight: hexToRgb(colors.blueLight),
    accentGold: hexToRgb(colors.accentGold),
    accentGoldLight: hexToRgb(colors.accentGoldLight),
    accentGoldGlow: hexToRgb(colors.accentGoldGlow)
  };
}

/* ------------------------------ نقطهٔ ورود اصلی ------------------------------ */
export function mount(refs, dotNetRef) {
  if (state) dispose();
  if (activeHandoffCleanup) {
    try { activeHandoffCleanup(); } catch { }
    activeHandoffCleanup = null;
  }

  const overlay = refs && refs.overlay;
  const canvas = refs && refs.canvas;
  const stage = refs && refs.stage;
  if (!overlay || !canvas || !stage) {
    clearBootFlags();
    return { started: false, reducedMotion: false };
  }

  lastMountArgs = { refs, dotNetRef };
  if (Array.isArray(refs.initialModules) && refs.initialModules.length > 0) {
    setDynamicModules(refs.initialModules);
  }
  const heroSection = !!(refs && refs.heroSectionMode);
  const showcaseMode = !!(refs && refs.showcaseScrollMode);
  const autoScrollMode = !!(refs && refs.autoScrollToModules);
  const hasFolderSpill = showcaseMode || autoScrollMode;
  const modulesTargetSelector = (refs && refs.modulesTargetSelector) || '#modulesSection';

  let cfg = structuredClone(DEFAULT_CONFIG);
  const qFlag = cfg.behavior.allowQueryReplay ? queryFlag() : null;
  const force = !!(showcaseMode || heroSection || (autoScrollMode && refs.forcePlay !== false) || refs.forcePlay || qFlag === 'replay');
  const shouldSkipSync = (!showcaseMode && !autoScrollMode && !heroSection && qFlag === 'skip')
    || !cfg.behavior.enabled
    || (!force && cfg.behavior.playOncePerSession && hasSeenSession(cfg));

  if (shouldSkipSync) {
    clearBootFlags();
    return { started: false, reducedMotion: false };
  }

  const reduced = checkReducedMotion();
  applyThemeVars(overlay, cfg.colors);
  overlay.classList.remove('is-dismissed', 'is-docked', 'is-exiting');
  overlay.classList.add('is-ready');
  overlay.style.display = '';
  overlay.style.opacity = '1';
  overlay.style.visibility = '';
  overlay.style.transition = '';
  overlay.style.backgroundColor = '';
  canvas.style.width = '100%';
  canvas.style.height = '100%';
  canvas.style.display = 'block';

  if (!heroSection && !showcaseMode) {
    try {
      const cs = typeof window.getComputedStyle === 'function' ? window.getComputedStyle(overlay) : null;
      if (cs && cs.position && cs.position !== 'fixed') {
        overlay.style.position = 'fixed';
        overlay.style.inset = '0';
        overlay.style.width = '100%';
        overlay.style.height = '100dvh';
        overlay.style.zIndex = '9999';
        overlay.style.overflow = 'hidden';
      }
    } catch { }
  }

  if (showcaseMode) {
    overlay.classList.add('is-showcase-mode');
    overlay.classList.remove('is-hero-intro');
    if (window.scrollY > 0) window.scrollTo(0, 0);
    if (!reduced) {
      document.documentElement.classList.add('im-lock');
    }
    document.documentElement.classList.remove('im-boot-pending', 'im-boot-reduced');
  } else if (autoScrollMode) {
    overlay.classList.remove('is-hero-intro', 'is-showcase-mode');
    if (window.scrollY > 0) window.scrollTo(0, 0);
    if (!reduced) {
      document.documentElement.classList.add('im-lock');
    }
    document.documentElement.classList.remove('im-boot-pending', 'im-boot-reduced');
  } else if (heroSection) {
    overlay.classList.add('is-hero-intro');
    clearBootFlags();
  } else {
    overlay.classList.remove('is-hero-intro', 'is-showcase-mode');
    document.documentElement.classList.add('im-lock');
    document.documentElement.classList.remove('im-boot-pending', 'im-boot-reduced');
  }

  let mobile = isMobileContext(cfg, heroSection || hasFolderSpill);
  let dom = populateStage(stage, cfg, mobile, { skipBurst: !reduced });
  if (dom.els.progressFill) {
    dom.els.progressFill.style.transform = 'scaleX(0)';
  }

  let finished = false;
  let settled = false;
  let disposed = false;
  let skipped = false;
  let watchdogTimer = 0;
  let remainingWatchdogMs = 0;
  let watchdogStartedAt = 0;
  let scrollTriggerInsts = [];
  let idleFloatTweens = [];
  let burstTweens = [];
  let scrollHintListener = null;

  const scheduleWatchdog = (ms) => {
    clearTimeout(watchdogTimer);
    remainingWatchdogMs = Math.max(400, ms);
    watchdogStartedAt = performance.now();
    watchdogTimer = setTimeout(() => {
      if (showcaseMode) settleShowcaseStage(false);
      else if (autoScrollMode) handoffToModules(false);
      else finishIntro();
    }, remainingWatchdogMs);
  };

  const onKeyDown = (e) => {
    if (!cfg.behavior.allowEscToSkip || e.key !== 'Escape') return;
    if (showcaseMode && settled) return;
    if (heroSection && !(overlay.contains && overlay.contains(document.activeElement))) return;
    e.preventDefault();
    skip();
  };
  window.addEventListener('keydown', onKeyDown, { passive: false });

  /* ---------- محاسبه مختصات استراحتِ کارت‌های پل بدون هم‌پوشانی ---------- */
  function getBridgeRestLayout(cardW, cardH, curW, curH, isMob) {
    if (isMob) {
      const fitScale = Math.min(1, Math.max(0.68, (curW - 30) / Math.max(1, cardW * 2.12)));
      const effCardW = cardW * fitScale;
      const spreadW = Math.min(curW - 22, Math.max(260, Math.round(effCardW * 2.08)));
      const safeTop = Math.round(curH * 0.495);
      const safeBot = Math.max(safeTop + cardH * 3 + 28, Math.round(curH - 86 - cardH * 0.5));
      const stepY = (safeBot - safeTop) / 3;
      const specs = [
        { xf: -0.245, y: safeTop,               rot: -3.2, scale: 0.96 * fitScale },
        { xf:  0.245, y: safeTop,               rot:  3.2, scale: 0.96 * fitScale },
        { xf: -0.245, y: safeTop + stepY,       rot:  2.4, scale: 0.98 * fitScale },
        { xf:  0.245, y: safeTop + stepY,       rot: -2.4, scale: 0.98 * fitScale },
        { xf: -0.245, y: safeTop + stepY * 2,   rot: -2.6, scale: 0.96 * fitScale },
        { xf:  0.245, y: safeTop + stepY * 2,   rot:  2.6, scale: 0.96 * fitScale },
        { xf:  0.000, y: safeTop + stepY * 3,   rot:  0.0, scale: 1.00 * fitScale }
      ];
      return specs.map((sp) => ({
        x: Math.round(curW * 0.5 + spreadW * sp.xf - cardW * 0.5),
        y: Math.round(sp.y - cardH * 0.5),
        rot: sp.rot,
        scale: sp.scale
      }));
    }

    const maxSpread = Math.max(760, curW - 44);
    const spreadW = Math.min(maxSpread, Math.max(1160, Math.round(cardW * 4 + 68)));
    const fitScale = Math.min(1, Math.max(0.78, (spreadW - 24) / Math.max(1, cardW * 4)));
    const safeTop = Math.round(curH * 0.545);
    const safeBot = Math.max(safeTop + cardH + 26, Math.round(curH - 96 - cardH * 0.5));
    const row1Y = safeTop;
    const row2Y = Math.round(Math.min(safeBot, safeTop + Math.max(cardH + 28, curH * 0.165)));
    const specs = [
      { xf: -0.375, y: row1Y - 8,  rot: -4.8, scale: 0.96 * fitScale },
      { xf: -0.125, y: row1Y + 6,  rot: -1.8, scale: 0.99 * fitScale },
      { xf:  0.125, y: row1Y + 6,  rot:  1.8, scale: 0.99 * fitScale },
      { xf:  0.375, y: row1Y - 8,  rot:  4.8, scale: 0.96 * fitScale },
      { xf: -0.250, y: row2Y,      rot:  2.8, scale: 0.98 * fitScale },
      { xf:  0.000, y: row2Y + 8,  rot: -1.4, scale: 1.02 * fitScale },
      { xf:  0.250, y: row2Y,      rot: -2.8, scale: 0.98 * fitScale }
    ];

    return specs.map((sp) => ({
      x: Math.round(curW * 0.5 + spreadW * sp.xf - cardW * 0.5),
      y: Math.round(sp.y - cardH * 0.5),
      rot: sp.rot,
      scale: sp.scale
    }));
  }

  function updateShowcaseDockPull() {
    if (!showcaseMode) return;
    const host = overlay.closest('.intro-showcase-stage') || overlay.parentElement;
    if (!host) return;
    const headerEl = document.querySelector('.site-header');
    const announceEl = document.querySelector('.announce');
    const hdrH = headerEl ? Math.round(headerEl.getBoundingClientRect().height) : 68;
    const annH = announceEl ? Math.round(announceEl.getBoundingClientRect().height) : 0;
    const topOffset = Math.max(64, hdrH + annH);
    host.style.removeProperty('--im-dock-pull');
    host.style.marginTop = '';
    host.style.setProperty('--im-top-offset', `${topOffset}px`);
    overlay.style.setProperty('--im-header-h', `${hdrH}px`);
  }

  function repositionBridgeRestCards(gsap) {
    if (!dom?.els?.bridgeCards?.length) return;
    const curW = overlay.clientWidth || window.innerWidth;
    const curH = overlay.clientHeight || window.innerHeight;
    const sampleWrap = dom.els.bridgeCards[0]?.wrap;
    const cardW = (sampleWrap && sampleWrap.offsetWidth) || (mobile ? 172 : 228);
    const cardH = (sampleWrap && sampleWrap.offsetHeight) || (mobile ? 44 : 50);
    const restSpots = getBridgeRestLayout(cardW, cardH, curW, curH, mobile);
    dom.els.bridgeCards.forEach((entry, idx) => {
      const sp = restSpots[idx % restSpots.length];
      entry.wrap.style.display = '';
      if (gsap) {
        gsap.set(entry.wrap, {
          x: sp.x, y: sp.y, rotation: sp.rot, rotationX: 0, rotationY: 0,
          scale: sp.scale, autoAlpha: 1
        });
      } else {
        entry.wrap.style.visibility = 'visible';
        entry.wrap.style.opacity = '1';
        entry.wrap.style.transform = `translate3d(${sp.x}px, ${sp.y}px, 0) rotate(${sp.rot}deg) scale(${sp.scale})`;
      }
    });
  }

  function bindScrollHintVisibility() {
    if (!dom.els.scrollHint) return;
    if (scrollHintListener) {
      window.removeEventListener('scroll', scrollHintListener);
    }
    const threshold = (cfg.folderScene && cfg.folderScene.scrollHintFadePx) || 30;
    const syncHint = () => {
      if (disposed || !dom.els.scrollHint) return;
      if (window.scrollY >= threshold) {
        dom.els.scrollHint.classList.add('is-scrolled-away');
      } else {
        dom.els.scrollHint.classList.remove('is-scrolled-away');
      }
    };
    scrollHintListener = syncHint;
    window.addEventListener('scroll', scrollHintListener, { passive: true });
    syncHint();
  }

  function setupScrollTriggerMapping(gsap, isReduced) {
    if (!showcaseMode || !gsap || !window.ScrollTrigger) return;
    scrollTriggerInsts.forEach((st) => { try { st.kill(); } catch { } });
    scrollTriggerInsts = [];

    const host = overlay.closest('.intro-showcase-stage') || overlay.parentElement;
    const targetSection = document.querySelector(modulesTargetSelector);
    if (!host || !targetSection) return;

    const targetCards = Array.from(targetSection.querySelectorAll('[data-module-id]'));
    if (!targetCards.length) return;

    const targetById = new Map();
    targetCards.forEach((el) => targetById.set(el.getAttribute('data-module-id'), el));

    if (isReduced) {
      targetCards.forEach((c) => {
        c.style.opacity = '1';
        c.style.transform = 'none';
      });
      return;
    }

    const heroEl = document.querySelector('#heroSection');
    const heroBetween = !!(heroEl && targetSection.compareDocumentPosition
      && (heroEl.compareDocumentPosition(targetSection) & Node.DOCUMENT_POSITION_FOLLOWING));

    if (heroBetween) {
      // فاز ۱: هنگام ورود به بخش Hero، پوشه و عنوان و کارت‌های شناور به‌نرمی محو و جمع می‌شوند تا روی متن Hero نیفتند
      const exitTl = gsap.timeline({
        scrollTrigger: {
          trigger: host,
          start: () => {
            const off = parseFloat(host.style.getPropertyValue('--im-top-offset') || '0') || 0;
            return `top ${Math.round(off)}px`;
          },
          endTrigger: heroEl,
          end: 'top 36%',
          scrub: 0.65,
          invalidateOnRefresh: true
        }
      });

      if (dom.els.folderBox) {
        exitTl.to(dom.els.folderBox, { y: -115, scale: 0.88, opacity: 0, ease: 'power1.in', duration: 0.72 }, 0);
      }
      if (dom.els.folderGlow) {
        exitTl.to(dom.els.folderGlow, { y: -95, scale: 0.85, opacity: 0, ease: 'power1.in', duration: 0.65 }, 0);
      }
      if (dom.els.dockCaption) {
        exitTl.to(dom.els.dockCaption, { y: -76, scale: 0.96, opacity: 0, ease: 'power1.in', duration: 0.56 }, 0);
      }

      dom.els.bridgeCards.forEach((entry, idx) => {
        const side = idx < 3 ? -1 : idx > 3 ? 1 : 0;
        exitTl.to(entry.wrap, {
          y: `-=${68 + (idx % 3) * 24}`,
          x: `+=${side * 42}`,
          scale: 0.86,
          opacity: 0,
          ease: 'power2.inOut',
          duration: 0.72
        }, idx * 0.02);
      });

      if (exitTl.scrollTrigger) scrollTriggerInsts.push(exitTl.scrollTrigger);

      // فاز ۲: با رسیدن کاربر به بخش «کدام بخشِ کسب‌وکارتان را سامان می‌دهید؟»، ۷ ماژول آبشاری چیده می‌شوند
      const modulesTl = gsap.timeline({
        scrollTrigger: {
          trigger: targetSection,
          start: 'top 88%',
          end: 'top 36%',
          scrub: 0.6,
          invalidateOnRefresh: true
        }
      });

      modulesTl.fromTo(targetCards,
        { y: -38, opacity: 0.14, scale: 0.92 },
        { y: 0, opacity: 1, scale: 1, stagger: 0.045, ease: 'power2.out', duration: 0.78 },
        0);

      if (modulesTl.scrollTrigger) scrollTriggerInsts.push(modulesTl.scrollTrigger);
      return;
    }

    const burstLayer = dom.els.burstLayer;
    const computeDest = (wrapEl, modId) => {
      const targetEl = targetById.get(modId);
      if (!targetEl || !burstLayer) return { x: 0, y: 260 };
      const tRect = targetEl.getBoundingClientRect();
      const lRect = burstLayer.getBoundingClientRect();
      const wW = wrapEl.offsetWidth || 260;
      const wH = wrapEl.offsetHeight || 54;
      return {
        x: (tRect.left - lRect.left) + (tRect.width - wW) * 0.5,
        y: (tRect.top - lRect.top) + (tRect.height - wH) * 0.5
      };
    };

    const stTl = gsap.timeline({
      scrollTrigger: {
        trigger: host,
        start: 'top top',
        endTrigger: targetSection,
        end: 'top 30%',
        scrub: 0.65,
        invalidateOnRefresh: true
      }
    });

    if (dom.els.folderBox) {
      stTl.to(dom.els.folderBox, { y: -130, scale: 0.88, opacity: 0, ease: 'power1.in', duration: 0.72 }, 0);
    }
    if (dom.els.folderGlow) {
      stTl.to(dom.els.folderGlow, { y: -110, scale: 0.85, opacity: 0, ease: 'power1.in', duration: 0.65 }, 0);
    }

    dom.els.bridgeCards.forEach((entry, idx) => {
      const delay = idx * 0.025;
      stTl.to(entry.wrap, {
        x: () => computeDest(entry.wrap, entry.moduleId).x,
        y: () => computeDest(entry.wrap, entry.moduleId).y,
        rotation: 0,
        scale: 0.94,
        ease: 'power2.inOut',
        duration: 0.78
      }, delay)
      .to(entry.wrap, {
        opacity: 0,
        ease: 'power1.in',
        duration: 0.22
      }, Math.min(0.84, delay + 0.66));
    });

    stTl.fromTo(targetCards,
      { y: 26, opacity: 0.25, scale: 0.96 },
      { y: 0, opacity: 1, scale: 1, stagger: 0.03, ease: 'power2.out', duration: 0.72 },
      0.16);

    if (stTl.scrollTrigger) scrollTriggerInsts.push(stTl.scrollTrigger);
  }

  /* ---------- حالت Reduced Motion ---------- */
  if (reduced) {
    if (showcaseMode) {
      clearBootFlags();
      updateShowcaseDockPull();
      overlay.classList.add('is-docked');
      overlay.style.visibility = 'visible';
      overlay.style.opacity = '1';
      overlay.style.backgroundColor = '';
      if (dom.scenes.folder) {
        dom.scenes.folder.style.visibility = 'visible';
        dom.scenes.folder.style.opacity = '1';
      }
      if (dom.els.folderGlow) {
        dom.els.folderGlow.style.opacity = '0.82';
        dom.els.folderGlow.style.transform = 'translate(-50%, -50%) scale(1)';
      }
      if (dom.els.folderBox) {
        dom.els.folderBox.style.opacity = '1';
        dom.els.folderBox.style.transform = 'translate(-50%, -50%) scale(1)';
      }
      if (dom.els.folderFront) {
        dom.els.folderFront.style.transform = 'perspective(760px) rotateX(-22deg)';
      }
      if (dom.els.folderEmblem) {
        dom.els.folderEmblem.style.opacity = '1';
        dom.els.folderEmblem.style.transform = 'translate(-50%, -50%) translateY(-20px) scale(0.92)';
      }

      dom.els.burstCards.forEach((entry) => {
        if (!entry.isBridge) entry.wrap.style.display = 'none';
      });
      repositionBridgeRestCards(null);
      if (dom.els.scrollHint) {
        dom.els.scrollHint.classList.add('is-visible');
      }
      bindScrollHintVisibility();

      const W = overlay.clientWidth || window.innerWidth;
      const H = overlay.clientHeight || window.innerHeight;
      const rCtx = canvas.getContext('2d', { alpha: true });
      const rDpr = Math.min(window.devicePixelRatio || 1, 1.25);
      canvas.width = Math.max(1, Math.floor(W * rDpr));
      canvas.height = Math.max(1, Math.floor(H * rDpr));
      if (rCtx) {
        rCtx.setTransform(rDpr, 0, 0, rDpr, 0, 0);
        const pal = buildPalette(cfg.colors);
        const mix = mixRgb(pal.bgDeep, pal.bgNavy, 0.45);
        const g = rCtx.createRadialGradient(W * 0.5, H * 0.35, 0, W * 0.5, H * 0.5, Math.max(W, H) * 0.78);
        g.addColorStop(0, cfgColorHex(mix));
        g.addColorStop(1, cfgColorHex(pal.bgDeep));
        rCtx.fillStyle = g;
        rCtx.fillRect(0, 0, W, H);
      }

      settled = true;
      if (dotNetRef) dotNetRef.invokeMethodAsync('NotifyIntroEnded').catch(() => { });

      state = {
        skip: () => { },
        dispose: () => {
          disposed = true;
          window.removeEventListener('keydown', onKeyDown);
          if (scrollHintListener) window.removeEventListener('scroll', scrollHintListener);
          clearBootFlags();
          state = null;
        }
      };
      return { started: true, reducedMotion: true };
    }

    const rScene = dom.scenes.reduced;
    const rCard = dom.els.reducedCard;
    if (rScene) {
      rScene.style.visibility = 'visible';
      rScene.style.opacity = '1';
    }
    if (rCard) {
      rCard.style.opacity = '0';
      rCard.style.transition = 'opacity 320ms ease';
      requestAnimationFrame(() => { if (!disposed) rCard.style.opacity = '1'; });
    }
    const hold = Math.max(600, cfg.behavior.reducedMotionDurationMs || 1100);
    const scrollTargetToModules = () => {
      const targetSection = document.querySelector(modulesTargetSelector);
      if (!targetSection || !targetSection.getBoundingClientRect) return;
      const rect = targetSection.getBoundingClientRect();
      const hdr = document.querySelector('.site-header');
      const hdrH = hdr ? Math.round(hdr.getBoundingClientRect().height) : 68;
      const destY = Math.max(0, Math.round(rect.top + window.scrollY - hdrH));
      instantScrollTo(destY);
    };

    const t1 = setTimeout(() => {
      if (disposed) return;
      if (autoScrollMode) {
        clearBootFlags();
        scrollTargetToModules();
      }
      overlay.style.transition = 'opacity 280ms ease';
      overlay.style.opacity = '0';
    }, hold);
    const t2 = setTimeout(() => {
      if (finished || disposed) return;
      finished = true;
      if (heroSection || autoScrollMode) dismissOverlay(overlay);
      else markSeenSession(cfg);
      clearBootFlags();
      if (autoScrollMode) scrollTargetToModules();
      if (state && state.dispose) state.dispose();
      if (dotNetRef) dotNetRef.invokeMethodAsync('NotifyIntroEnded').catch(() => { });
    }, hold + 300);

    state = {
      skip: () => {
        clearTimeout(t1); clearTimeout(t2);
        if (finished || disposed) return;
        finished = true;
        clearBootFlags();
        if (autoScrollMode) scrollTargetToModules();
        if (heroSection || autoScrollMode) dismissOverlay(overlay);
        else markSeenSession(cfg);
        state.dispose();
        if (dotNetRef) dotNetRef.invokeMethodAsync('NotifyIntroEnded').catch(() => { });
      },
      dispose: () => {
        disposed = true;
        clearTimeout(t1); clearTimeout(t2);
        window.removeEventListener('keydown', onKeyDown);
        clearBootFlags();
        state = null;
      }
    };
    return { started: true, reducedMotion: true };
  }

  /* ---------- حالت کامل سینمایی ---------- */
  let palette = buildPalette(cfg.colors);

  audio.setStateChangeListener((st) => {
    if (!st.muted) removeGestureUnlock();
    if (disposed || !dotNetRef) return;
    dotNetRef.invokeMethodAsync('NotifyAudioStateChanged', !st.muted).catch(() => { });
  });

  const anim = {
    time: 0,
    dotPulse: 0,
    dotAlpha: 1,
    streakProgress: 0,
    curtainOpen: 0,
    scene3BgAlpha: 0,
    warmWhiteAlpha: 0,
    particleProgress: 0,
    ringOpacity: 0,
    ringRotate: 0,
    metaballProgress: 0,
    transitionGlowAlpha: 0,
    progress: 0
  };

  const ctx = canvas.getContext('2d', { alpha: true });
  let W = overlay.clientWidth || window.innerWidth;
  let H = overlay.clientHeight || window.innerHeight;
  let vW = W;
  let vH = H;
  let vCx = W * 0.5;
  let vCy = H * 0.5;
  const maxDprLimit = mobile ? (cfg.performance.maxDprMobile || 1.25) : (cfg.performance.maxDpr || 1.5);
  let dpr = Math.min(window.devicePixelRatio || 1, maxDprLimit);
  let dotCacheCanvas = null;
  let tl = null;
  let skipTimer = 0;
  let hiddenPaused = false;

  const particles = createParticles(
    mobile ? (cfg.performance.mobileParticleCount || 50) : (cfg.performance.desktopParticleCount || 110)
  );

  function rebuildDotCache() {
    dotCacheCanvas = null;
    if (typeof document.createElement !== 'function') return;
    const off = document.createElement('canvas');
    if (!off || typeof off.getContext !== 'function') return;
    off.width = Math.max(1, Math.floor(W));
    off.height = Math.max(1, Math.floor(H));
    const octx = off.getContext('2d');
    if (!octx) return;
    const scaleUi = Math.max(0.55, Math.min(1, Math.min(vW, vH) / 480));
    const spacing = Math.round((mobile ? 38 : 48) * Math.max(0.75, scaleUi));
    const maxR = Math.hypot(vCx, vCy);
    octx.fillStyle = rgba(palette.blueLight, 0.22);
    for (let y = (H % spacing) * 0.5; y < H; y += spacing) {
      for (let x = (W % spacing) * 0.5; x < W; x += spacing) {
        const dist = Math.hypot(x - vCx, y - vCy);
        const falloff = Math.max(0.08, 1 - dist / (maxR * 0.9));
        octx.globalAlpha = falloff * 0.42;
        octx.fillRect(x - 1, y - 1, 2, 2);
      }
    }
    dotCacheCanvas = off;
  }

  function measureVisualBounds() {
    if (!overlay || !stage || !overlay.getBoundingClientRect || !stage.getBoundingClientRect) {
      vW = W; vH = H; vCx = W * 0.5; vCy = H * 0.5;
      return;
    }
    const oRect = overlay.getBoundingClientRect();
    const sRect = stage.getBoundingClientRect();
    if (sRect.width > 0 && sRect.height > 0 && oRect.width > 0 && oRect.height > 0) {
      vW = sRect.width;
      vH = sRect.height;
      vCx = (sRect.left - oRect.left) + vW * 0.5;
      vCy = (sRect.top - oRect.top) + vH * 0.5;
    } else {
      vW = W; vH = H; vCx = W * 0.5; vCy = H * 0.5;
    }
  }

  function resizeCanvas() {
    if (disposed) return;
    const nextW = (!heroSection && !showcaseMode)
      ? (window.innerWidth || overlay.clientWidth || 1280)
      : (overlay.clientWidth || window.innerWidth);
    const nextH = (!heroSection && !showcaseMode)
      ? (window.innerHeight || overlay.clientHeight || 720)
      : (overlay.clientHeight || window.innerHeight);
    const cap = mobile ? (cfg.performance.maxDprMobile || 1.25) : (cfg.performance.maxDpr || 1.5);
    const nextDpr = Math.min(window.devicePixelRatio || 1, cap);
    const pxW = Math.max(1, Math.floor(nextW * nextDpr));
    const pxH = Math.max(1, Math.floor(nextH * nextDpr));
    if (W === nextW && H === nextH && dpr === nextDpr && canvas.width === pxW && canvas.height === pxH) {
      return;
    }
    const sizeChanged = W !== nextW || H !== nextH;
    W = nextW;
    H = nextH;
    dpr = nextDpr;
    if (canvas.width !== pxW) canvas.width = pxW;
    if (canvas.height !== pxH) canvas.height = pxH;
    measureVisualBounds();
    if (sizeChanged || !dotCacheCanvas) rebuildDotCache();
    if (settled && showcaseMode) {
      updateShowcaseDockPull();
      renderCanvas(performance.now());
      if (window.scrollY < 16) {
        repositionBridgeRestCards(window.gsap);
      }
    }
  }

  resizeCanvas();
  const ro = 'ResizeObserver' in window ? new ResizeObserver(() => resizeCanvas()) : null;
  if (ro) ro.observe(overlay);
  const onHeroScroll = heroSection ? () => {
    if (disposed || finished) return;
    measureVisualBounds();
  } : null;
  if (onHeroScroll) window.addEventListener('scroll', onHeroScroll, { passive: true });

  for (const sc of stage.querySelectorAll('.im-scene')) {
    sc.style.visibility = '';
    sc.style.opacity = '';
    sc.style.transform = '';
  }
  if (dom.els.logoWrap) {
    dom.els.logoWrap.style.opacity = '';
    dom.els.logoWrap.style.transform = '';
  }

  let rafId = 0;
  let preRaf = 0;
  let clearedOverlayBg = false;
  const preStart = performance.now();
  const drawBootFrame = (now) => {
    if (disposed || hiddenPaused) return;
    anim.time = (now - preStart) / 1000;
    anim.dotPulse = 0.5 - 0.5 * Math.cos(anim.time * 4.2);
    renderCanvas(now);
    preRaf = requestAnimationFrame(drawBootFrame);
  };

  function startBridgeIdleFloat(gsap) {
    if (!gsap || reduced) return;
    idleFloatTweens.forEach((tw) => { try { tw.kill(); } catch { } });
    idleFloatTweens = [];
    const maxAmp = Math.min(6, (cfg.folderScene && cfg.folderScene.maxFloatPx) || 5);
    dom.els.bridgeCards.forEach((entry, idx) => {
      const amp = maxAmp * (0.72 + (idx % 3) * 0.14);
      const dur = 2.2 + (idx % 4) * 0.28;
      const tw = gsap.to(entry.card, {
        y: idx % 2 === 0 ? -amp : amp,
        duration: dur,
        ease: 'sine.inOut',
        yoyo: true,
        repeat: -1
      });
      idleFloatTweens.push(tw);
    });
  }

  function settleShowcaseStage(instantFromSkip = false) {
    if (settled || disposed) return;
    settled = true;
    finished = true;
    clearTimeout(watchdogTimer);
    clearTimeout(skipTimer);

    cancelAnimationFrame(rafId);
    cancelAnimationFrame(preRaf);

    const gsap = window.gsap;
    if (instantFromSkip && tl) {
      try { tl.kill(); } catch { }
      tl = null;
    }
    burstTweens.forEach((tw) => { try { tw.kill(); } catch { } });
    burstTweens = [];

    ['brand', 'logo'].forEach((k) => {
      const s = dom.scenes[k];
      if (s) {
        s.style.visibility = 'hidden';
        s.style.opacity = '0';
      }
    });

    anim.warmWhiteAlpha = 0;
    anim.dotAlpha = 0;
    anim.curtainOpen = 0;
    anim.scene3BgAlpha = 0;
    anim.ringOpacity = 0;
    anim.metaballProgress = 0;
    anim.transitionGlowAlpha = 0;
    renderCanvas(performance.now());

    if (dom.scenes.folder) {
      dom.scenes.folder.style.visibility = 'visible';
      dom.scenes.folder.style.opacity = '1';
    }
    if (gsap) {
      if (dom.els.folderCursor) gsap.set(dom.els.folderCursor, { opacity: 0 });
      if (dom.els.folderRipple) gsap.set(dom.els.folderRipple, { opacity: 0 });
      if (dom.els.folderGlow) {
        gsap.set(dom.els.folderGlow, { xPercent: -50, yPercent: -50, scale: 1, opacity: 0.86, y: 0 });
      }
      if (dom.els.folderBox) {
        gsap.set(dom.els.folderBox, { xPercent: -50, yPercent: -50, scale: 1, opacity: 1, y: 0 });
      }
      if (dom.els.folderFront) {
        gsap.set(dom.els.folderFront, { rotationX: -24, transformPerspective: 760 });
      }
      if (dom.els.folderEmblem) {
        gsap.set(dom.els.folderEmblem, { xPercent: -50, yPercent: -50, y: -26, scale: 0.96, opacity: 1 });
      }
    }

    dom.els.burstCards.forEach((entry) => {
      if (!entry.isBridge) entry.wrap.style.display = 'none';
    });

    if (dom.els.dockCaption) {
      if (gsap) gsap.set(dom.els.dockCaption, { clearProps: 'transform,opacity' });
      else {
        dom.els.dockCaption.style.opacity = '';
        dom.els.dockCaption.style.transform = '';
      }
    }

    if (dom.els.scrollHint) {
      dom.els.scrollHint.classList.add('is-visible');
    }

    clearBootFlags();
    updateShowcaseDockPull();
    overlay.classList.add('is-docked');
    overlay.style.visibility = 'visible';
    overlay.style.opacity = '1';
    overlay.style.transition = '';
    overlay.style.backgroundColor = '';

    resizeCanvas();
    repositionBridgeRestCards(gsap);
    startBridgeIdleFloat(gsap);
    bindScrollHintVisibility();

    if (dotNetRef) {
      dotNetRef.invokeMethodAsync('NotifyIntroEnded').catch(() => { });
    }

    requestAnimationFrame(() => {
      if (disposed) return;
      requestAnimationFrame(() => {
        if (!disposed) {
          updateShowcaseDockPull();
          resizeCanvas();
          repositionBridgeRestCards(gsap);
          setupScrollTriggerMapping(gsap, false);
        }
      });
    });
  }

  function handoffToModules(instantFromSkip = false) {
    if (finished || disposed) return;
    finished = true;
    clearTimeout(watchdogTimer);
    clearTimeout(skipTimer);
    cancelAnimationFrame(rafId);
    cancelAnimationFrame(preRaf);

    const gsap = window.gsap;
    if (instantFromSkip && tl) {
      try { tl.kill(); } catch { }
      tl = null;
    }
    burstTweens.forEach((tw) => { try { tw.kill(); } catch { } });
    burstTweens = [];

    clearBootFlags();
    overlay.classList.add('is-exiting');

    const targetSection = document.querySelector(modulesTargetSelector);
    const targetTray = targetSection && targetSection.querySelector
      ? targetSection.querySelector('[data-im-tray]')
      : null;
    const targetCards = targetSection
      ? Array.from(targetSection.querySelectorAll('[data-module-id]'))
      : [];

    const computeDestY = () => {
      if (!targetSection || !targetSection.getBoundingClientRect) return 0;
      const rect = targetSection.getBoundingClientRect();
      const hdr = document.querySelector('.site-header');
      const hdrH = hdr ? Math.round(hdr.getBoundingClientRect().height) : 68;
      return Math.max(0, Math.round(rect.top + window.scrollY - hdrH));
    };

    const spillFromVars = {
      x: (i) => (i % 2 === 0 ? -1 : 1) * (30 + (i % 3) * 22),
      y: (i) => -155 - (i % 3) * 28,
      opacity: 0,
      scale: 0.82,
      rotation: (i) => (i - 3) * 4.5
    };

    if (!reduced && gsap && targetCards.length) {
      gsap.set(targetCards, spillFromVars);
      if (targetTray && targetTray.classList) {
        targetTray.classList.add('is-arranging');
      }
    }

    const fadeMs = reduced ? 140 : (instantFromSkip ? 180 : 240);
    const scrollDurMs = reduced ? 0 : (instantFromSkip ? 300 : 480);
    const cascadeDelayMs = instantFromSkip
      ? 160
      : Math.max(fadeMs + 40, Math.round(scrollDurMs * 0.68));
    // Position the products before revealing the page: the video above must not
    // flash during the handoff. The module-card cascade still plays in place.
    instantScrollTo(computeDestY());
    overlay.style.transition = `opacity ${fadeMs}ms cubic-bezier(0.16, 1, 0.3, 1)`;
    overlay.style.opacity = '0';

    let scrollRaf = 0;
    let cascadeTimer = 0;
    let dismissTimer = 0;
    let safetyTimer = 0;
    let placeTimers = [];
    let cascadeTween = null;
    let handoffCancelled = false;

    const cancelManualScroll = () => {
      if (scrollRaf) {
        cancelAnimationFrame(scrollRaf);
        scrollRaf = 0;
      }
    };
    const cleanupHandoff = () => {
      handoffCancelled = true;
      cancelManualScroll();
      clearTimeout(cascadeTimer);
      clearTimeout(dismissTimer);
      clearTimeout(safetyTimer);
      placeTimers.forEach((t) => clearTimeout(t));
      placeTimers = [];
      window.removeEventListener('wheel', cancelManualScroll);
      window.removeEventListener('touchstart', cancelManualScroll);
      if (cascadeTween) {
        try { cascadeTween.kill(); } catch { }
        cascadeTween = null;
      }
      if (targetTray && targetTray.classList) {
        targetTray.classList.remove('is-arranging');
      }
      targetCards.forEach((el) => {
        el.style.opacity = '';
        el.style.transform = '';
        if (el.classList) el.classList.remove('is-just-placed');
      });
      if (activeHandoffCleanup === cleanupHandoff) activeHandoffCleanup = null;
    };
    activeHandoffCleanup = cleanupHandoff;

    if (reduced || typeof requestAnimationFrame !== 'function') {
      instantScrollTo(computeDestY());
      if (targetTray && targetTray.classList) {
        targetTray.classList.remove('is-arranging');
      }
      targetCards.forEach((el) => {
        el.style.opacity = '1';
        el.style.transform = '';
      });
    } else {
      window.addEventListener('wheel', cancelManualScroll, { passive: true });
      window.addEventListener('touchstart', cancelManualScroll, { passive: true });
      const startY = window.scrollY || 0;
      const startTime = performance.now();
      const stepScroll = (now) => {
        if (handoffCancelled) return;
        const p = Math.min(1, Math.max(0, (now - startTime) / scrollDurMs));
        const eased = p < 0.5 ? 4 * p * p * p : 1 - Math.pow(-2 * p + 2, 3) / 2;
        const destY = computeDestY();
        instantScrollTo(startY + (destY - startY) * eased);
        if (p < 1) {
          scrollRaf = requestAnimationFrame(stepScroll);
        } else {
          scrollRaf = 0;
          window.removeEventListener('wheel', cancelManualScroll);
          window.removeEventListener('touchstart', cancelManualScroll);
        }
      };
      scrollRaf = requestAnimationFrame(stepScroll);

      if (gsap && targetCards.length) {
        const staggerSec = instantFromSkip ? 0.035 : 0.065;
        const cardDurSec = instantFromSkip ? 0.36 : 0.56;
        cascadeTimer = setTimeout(() => {
          if (handoffCancelled) return;
          targetCards.forEach((cardEl, idx) => {
            const onLandTimer = setTimeout(() => {
              if (handoffCancelled || !cardEl.classList) return;
              cardEl.classList.add('is-just-placed');
              const offTimer = setTimeout(() => {
                if (cardEl.classList) cardEl.classList.remove('is-just-placed');
              }, 340);
              placeTimers.push(offTimer);
            }, Math.round((idx * staggerSec + cardDurSec * 0.45) * 1000));
            placeTimers.push(onLandTimer);
          });

          cascadeTween = gsap.fromTo(targetCards,
            spillFromVars,
            {
              x: 0,
              y: 0,
              opacity: 1,
              scale: 1,
              rotation: 0,
              duration: cardDurSec,
              stagger: staggerSec,
              ease: 'back.out(1.28)',
              clearProps: 'transform,opacity',
              onComplete: () => {
                cascadeTween = null;
                if (targetTray && targetTray.classList) {
                  targetTray.classList.remove('is-arranging');
                }
              }
            }
          );
        }, cascadeDelayMs);
      }

      safetyTimer = setTimeout(() => {
        if (targetTray && targetTray.classList) {
          targetTray.classList.remove('is-arranging');
        }
        targetCards.forEach((el) => {
          el.style.opacity = '';
          el.style.transform = '';
          if (el.classList) el.classList.remove('is-just-placed');
        });
        if (activeHandoffCleanup === cleanupHandoff) activeHandoffCleanup = null;
      }, Math.max(scrollDurMs, cascadeDelayMs + 900) + 250);
    }

    dismissTimer = setTimeout(() => {
      if (handoffCancelled) return;
      dismissOverlay(overlay);
      localDispose(false);
      if (dotNetRef) {
        dotNetRef.invokeMethodAsync('NotifyIntroEnded').catch(() => { });
      }
    }, fadeMs + 20);
  }

  function finishIntro() {
    if (showcaseMode) {
      settleShowcaseStage(false);
      return;
    }
    if (autoScrollMode) {
      handoffToModules(false);
      return;
    }
    if (finished || disposed) return;
    finished = true;
    if (heroSection) {
      dismissOverlay(overlay);
    } else {
      markSeenSession(cfg);
    }
    clearBootFlags();
    localDispose(false);
    if (dotNetRef) {
      dotNetRef.invokeMethodAsync('NotifyIntroEnded').catch(() => { });
    }
  }

  audio.setTimelineTimeProvider(() => {
    if (tl) return tl.time();
    return Math.max(0, (performance.now() - preStart) / 1000);
  });

  const initialIntent = audio.resolveInitialIntent({
    mobile,
    reducedMotion: false,
    config: cfg.audio
  });
  let gestureUnlockHandler = null;
  function removeGestureUnlock() {
    if (!gestureUnlockHandler) return;
    window.removeEventListener('pointerdown', gestureUnlockHandler, true);
    window.removeEventListener('touchstart', gestureUnlockHandler, true);
    window.removeEventListener('mousedown', gestureUnlockHandler, true);
    window.removeEventListener('keydown', gestureUnlockHandler, true);
    gestureUnlockHandler = null;
  }
  function armGestureUnlock() {
    if (gestureUnlockHandler || disposed || finished || settled) return;
    gestureUnlockHandler = (ev) => {
      if (disposed || finished || settled) {
        removeGestureUnlock();
        return;
      }
      const target = ev && ev.target;
      if (target && refs.skipBtn && (target === refs.skipBtn || (refs.skipBtn.contains && refs.skipBtn.contains(target)))) return;
      if (target && refs.soundBtn && (target === refs.soundBtn || (refs.soundBtn.contains && refs.soundBtn.contains(target)))) return;
      if (ev && ev.type === 'keydown' && ev.key === 'Escape') return;
      removeGestureUnlock();
      audio.setMuted(false).catch(() => { });
    };
    window.addEventListener('pointerdown', gestureUnlockHandler, { capture: true, passive: true });
    window.addEventListener('touchstart', gestureUnlockHandler, { capture: true, passive: true });
    window.addEventListener('mousedown', gestureUnlockHandler, { capture: true, passive: true });
    window.addEventListener('keydown', gestureUnlockHandler, { capture: true, passive: true });
  }

  if (initialIntent.shouldStartNow || initialIntent.wantsAudio) {
    audio.preload(cfg.audio).catch(() => { });
  }
  if (initialIntent.shouldStartNow) {
    audio.tryAutoStart().then((res) => {
      if (!disposed && !finished && !settled && res && res.needsGesture) {
        armGestureUnlock();
      }
    }).catch(() => {
      if (!disposed && !finished && !settled) armGestureUnlock();
    });
  } else if (initialIntent.wantsAudio) {
    armGestureUnlock();
  }

  renderCanvas(preStart);
  preRaf = requestAnimationFrame(drawBootFrame);

  const defaultTotal = mobile ? cfg.timings.mobile.total : cfg.timings.desktop.total;
  scheduleWatchdog((defaultTotal + 3) * 1000);

  function buildAndStartTimeline(gsap, timings, activeCfg) {
    const t1 = timings.scene1End;
    const t2 = timings.scene2End;
    const t3 = timings.scene3End;
    const t7 = timings.scene7End;
    const t8 = timings.scene8End;
    const t9 = hasFolderSpill ? (timings.scene9End || timings.total || (t8 + 1.4)) : t8;

    const cueRefScene8 = activeCfg.audio?.cueReferenceScene8Sec || 3.7;
    const cueRefScene9 = activeCfg.audio?.cueReferenceScene9Sec || 6.5;
    const scale1to8 = t8 / cueRefScene8;
    const bedRefSec = activeCfg.audio?.referenceTotalSec || 10.0;
    audio.setOffsetScale(bedRefSec / t9);

    if (gsap.ticker && typeof gsap.ticker.lagSmoothing === 'function') {
      gsap.ticker.lagSmoothing(250, 33);
    }

    tl = gsap.timeline({
      defaults: { ease: 'power3.out' },
      onComplete: () => finishIntro()
    });

    tl.addLabel('scene1', 0)
      .addLabel('scene2', t1)
      .addLabel('scene3', t2)
      .addLabel('scene7', t3)
      .addLabel('scene8', t7);
    if (hasFolderSpill) tl.addLabel('scene9', t8);

    const audioScenes = activeCfg.audio && Array.isArray(activeCfg.audio.scenes) ? activeCfg.audio.scenes : [];
    for (const sc of audioScenes) {
      if (sc.scene === 9 && !hasFolderSpill) continue;
      const mapTime = (ms) => {
        if (sc.scene === 9) {
          const rel = Math.max(0, (ms - cueRefScene8 * 1000) / Math.max(200, (cueRefScene9 - cueRefScene8) * 1000));
          return Math.max(t8, Math.min(t9 - 0.02, t8 + rel * (t9 - t8)));
        }
        return Math.max(0, Math.min(t8 - 0.02, (ms / 1000) * scale1to8));
      };

      if (sc.sfx && typeof sc.timeMs === 'number') {
        const opts = (typeof sc.rate === 'number' || typeof sc.gain === 'number') ? { rate: sc.rate, gain: sc.gain } : undefined;
        tl.call(() => audio.playCue(sc.sfx, opts), null, mapTime(sc.timeMs));
      }
      if (Array.isArray(sc.subCues)) {
        for (const sub of sc.subCues) {
          if (sub && sub.sfx && typeof sub.timeMs === 'number') {
            const subOpts = (typeof sub.rate === 'number' || typeof sub.gain === 'number') ? { rate: sub.rate, gain: sub.gain } : undefined;
            tl.call(() => audio.playCue(sub.sfx, subOpts), null, mapTime(sub.timeMs));
          }
        }
      }
    }

    const fadeOutMs = activeCfg.audio?.fadeOutMs ?? 480;
    const outroAt = Math.max(hasFolderSpill ? t8 : t7, t9 - (fadeOutMs / 1000));
    tl.call(() => audio.fadeOutOutro(fadeOutMs), null, outroAt);

    if (dom.els.progressFill) {
      tl.to(dom.els.progressFill, { scaleX: 1, duration: t9, ease: 'none' }, 0);
    }

    // صحنه ۱ (0 -> t1): تپش نقطه زرد مرکزی
    tl.to(anim, { dotPulse: 1, duration: t1 * 0.48, ease: 'sine.inOut', yoyo: true, repeat: 1 }, 0);

    // صحنه ۲ (t1 -> t2): عبور موج نور افقی و باز شدن پرده به آبی روشن
    const s2Dur = t2 - t1;
    tl.to(anim, { streakProgress: 1, duration: s2Dur * 0.85, ease: 'expo.inOut' }, t1)
      .to(anim, { curtainOpen: 1, scene3BgAlpha: 1, duration: s2Dur * 0.85, ease: 'expo.inOut' }, t1 + s2Dur * 0.14)
      .to(anim, { dotAlpha: 0, duration: Math.min(0.18, s2Dur * 0.45) }, t1 + 0.03);

    // صحنه ۳ (t2 -> t3): ورود تایتل کلمه‌به‌کلمه روی آبی روشن
    const s3Dur = t3 - t2;
    if (dom.scenes.brand) {
      tl.set(dom.scenes.brand, { autoAlpha: 1 }, t2)
        .fromTo(dom.els.eyebrow, { y: 14, opacity: 0 }, { y: 0, opacity: 1, duration: s3Dur * 0.26 }, t2 + 0.02)
        .fromTo(dom.els.wordEls,
          { yPercent: 115, opacity: 0 },
          { yPercent: 0, opacity: 1, duration: s3Dur * 0.40, stagger: s3Dur * (mobile ? 0.045 : 0.06), ease: 'power3.out' },
          t2 + s3Dur * 0.08)
        .fromTo(dom.els.titleRule, { scaleX: 0, opacity: 0 }, { scaleX: 1, opacity: 1, duration: s3Dur * 0.30, ease: 'expo.out' }, t2 + s3Dur * 0.30)
        .fromTo(dom.els.subInner, { yPercent: 112, opacity: 0 }, { yPercent: 0, opacity: 1, duration: s3Dur * 0.34 }, t2 + s3Dur * 0.36)
        .to(dom.scenes.brand, { y: -18, scale: 0.96, autoAlpha: 0, duration: s3Dur * 0.22, ease: 'power2.inOut' }, t3 - s3Dur * 0.22);
    }

    // صحنه ۷ (t3 -> t7): انتقال نرم به سفید گرم + همگرایی ذرات به حلقه -> لوگوی شرکت
    const s7Dur = t7 - t3;
    const warmTransitionLead = Math.min(0.14, s7Dur * 0.12);
    tl.to(anim, {
      warmWhiteAlpha: 1,
      scene3BgAlpha: 0,
      curtainOpen: 0,
      duration: Math.max(0.24, s7Dur * 0.28),
      ease: 'power2.inOut'
    }, t3 - warmTransitionLead)
      .to(anim, { ringOpacity: 1, duration: Math.min(0.22, s7Dur * 0.22) }, t3 - 0.04)
      .to(anim, { particleProgress: 1, duration: s7Dur * 0.56, ease: 'power3.out' }, t3)
      .to(anim, { ringRotate: Math.PI * 1.15, duration: s7Dur, ease: 'none' }, t3)
      .to(anim, { ringOpacity: 0, duration: s7Dur * 0.26, ease: 'power2.inOut' }, t3 + s7Dur * 0.56);

    if (dom.scenes.logo) {
      tl.set(dom.scenes.logo, { autoAlpha: 1 }, t3 + s7Dur * 0.42)
        .fromTo(dom.els.logoWrap,
          { scale: 0.78, opacity: 0 },
          { scale: 1, opacity: 1, duration: s7Dur * 0.42, ease: 'power3.out' },
          t3 + s7Dur * 0.45);
    }

    const s8Dur = t8 - t7;
    if (!hasFolderSpill) {
      if (dom.scenes.logo) {
        tl.to(dom.els.logoWrap, { scale: 1.12, opacity: 0, duration: s8Dur * 0.34, ease: 'power2.in' }, t7);
      }
      tl.to(anim, { metaballProgress: 1, duration: s8Dur * 0.92, ease: 'expo.inOut' }, t7 + s8Dur * 0.04)
        .to(overlay, { opacity: 0, duration: s8Dur * 0.24, ease: 'power2.out' }, t8 - s8Dur * 0.24);
      return;
    }

    // صحنه ۸ (t7 -> t8): انتقال نرمِ بدون برش از لوگوی شرکت به پس‌زمینهٔ تیره و جایگاه پوشه
    if (dom.scenes.logo) {
      tl.to(dom.els.logoWrap, {
        y: -vH * 0.22,
        scale: 0.44,
        opacity: 0,
        duration: s8Dur * 0.72,
        ease: 'power2.inOut'
      }, t7)
      .set(dom.scenes.logo, { autoAlpha: 0 }, t7 + s8Dur * 0.74);
    }
    tl.to(anim, {
      warmWhiteAlpha: 0,
      transitionGlowAlpha: 1,
      duration: s8Dur * 0.85,
      ease: 'power2.inOut'
    }, t7);

    // صحنه ۹ (t8 -> t9): پوشهٔ شیشه‌ای، کلیک کرسر و سرریزِ واضح کارت‌های ماژول به پایین
    const s9Dur = t9 - t8;
    const clickTime = t8 + s9Dur * 0.17;
    const burstStart = t8 + s9Dur * 0.195;

    if (dom.scenes.folder) {
      tl.set(dom.scenes.folder, { autoAlpha: 1, visibility: 'visible' }, t8)
        .to(anim, { transitionGlowAlpha: 0, duration: s9Dur * 0.22, ease: 'power2.out' }, t8)
        .fromTo(dom.els.folderGlow,
          { xPercent: -50, yPercent: -50, scale: 0.6, opacity: 0 },
          { xPercent: -50, yPercent: -50, scale: 1, opacity: 0.84, duration: s9Dur * 0.16, ease: 'power3.out' },
          t8)
        .fromTo(dom.els.folderBox,
          { xPercent: -50, yPercent: -50, scale: 0.74, opacity: 0 },
          { xPercent: -50, yPercent: -50, scale: 1, opacity: 1, duration: s9Dur * 0.15, ease: 'back.out(1.4)' },
          t8 + 0.01);

      if (dom.els.folderCursor) {
        tl.fromTo(dom.els.folderCursor,
          { x: mobile ? 86 : 124, y: mobile ? 74 : 96, opacity: 0, scale: 1 },
          { x: 6, y: 12, opacity: 1, duration: s9Dur * 0.13, ease: 'power3.out' },
          t8 + s9Dur * 0.03)
          .to(dom.els.folderCursor, { scale: 0.84, y: 15, duration: s9Dur * 0.035, ease: 'power2.in' }, clickTime - s9Dur * 0.018)
          .to(dom.els.folderCursor, { scale: 1, x: 18, y: 24, opacity: 0, duration: s9Dur * 0.09, ease: 'power2.out' }, clickTime + s9Dur * 0.035);
      }

      tl.to(dom.els.folderBox, { scale: 0.92, duration: s9Dur * 0.035, ease: 'power2.in' }, clickTime - s9Dur * 0.01)
        .to(dom.els.folderBox, { scale: 1.04, duration: s9Dur * 0.065, ease: 'back.out(2)' }, clickTime + s9Dur * 0.025)
        .to(dom.els.folderBox, { scale: 1, duration: s9Dur * 0.10, ease: 'power2.out' }, clickTime + s9Dur * 0.095)
        .to(dom.els.folderGlow, { scale: 1.24, opacity: 1, duration: s9Dur * 0.07, ease: 'power2.out' }, clickTime)
        .to(dom.els.folderGlow, { scale: 1, opacity: 0.86, duration: s9Dur * 0.24, ease: 'power2.inOut' }, clickTime + s9Dur * 0.08);

      if (dom.els.folderRipple) {
        tl.fromTo(dom.els.folderRipple,
          { xPercent: -50, yPercent: -50, scale: 0.3, opacity: 0.92 },
          { xPercent: -50, yPercent: -50, scale: 2.25, opacity: 0, duration: s9Dur * 0.19, ease: 'power2.out' },
          clickTime);
      }
      if (dom.els.folderFront) {
        tl.to(dom.els.folderFront, { rotationX: -28, transformPerspective: 760, duration: s9Dur * 0.12, ease: 'back.out(1.5)' }, clickTime + s9Dur * 0.015);
      }
      if (dom.els.folderEmblem) {
        tl.fromTo(dom.els.folderEmblem,
          { xPercent: -50, yPercent: -50, y: 8, scale: 0.55, opacity: 0 },
          { xPercent: -50, yPercent: -50, y: -26, scale: 0.96, opacity: 1, duration: s9Dur * 0.13, ease: 'back.out(1.6)' },
          clickTime + s9Dur * 0.025);
      }
      if (dom.els.burstLayer) {
        dom.els.burstLayer.style.visibility = 'visible';
      }

      const curW = overlay.clientWidth || window.innerWidth;
      const curH = overlay.clientHeight || window.innerHeight;
      const folderTopFrac = mobile ? 0.25 : 0.26;
      const sampleWrap = dom.els.burstCards[0]?.wrap;
      const cardW = (sampleWrap && sampleWrap.offsetWidth) || (mobile ? 218 : 300);
      const cardH = (sampleWrap && sampleWrap.offsetHeight) || 56;
      const originX = Math.round(curW * 0.5 - cardW * 0.5);
      const originY = Math.round(curH * folderTopFrac - cardH * 0.12);
      const restSpots = getBridgeRestLayout(cardW, cardH, curW, curH, mobile);
      const totalC = Math.max(1, dom.els.burstCards.length);
      const bridgeTotal = Math.max(1, dom.els.bridgeCards.length);
      const ambientTotal = Math.max(1, totalC - bridgeTotal);
      let bridgeCursor = 0;

      dom.els.burstCards.forEach((entry, idx) => {
        const side = idx % 2 === 0 ? -1 : 1;
        const swirlSpread = mobile ? curW * 0.24 : curW * 0.36;
        const arcNorm = totalC > 1 ? ((idx / (totalC - 1)) - 0.5) * 2 : 0;
        const midX = Math.round(originX + arcNorm * swirlSpread * 0.72 + side * (mobile ? 18 : 28));
        const midY = Math.round(originY + curH * 0.18 + Math.abs(arcNorm) * 20 + (idx % 3) * 14);
        const makeStartVars = () => ({
          x: originX,
          y: originY,
          scale: 0.36,
          rotation: side * -8,
          rotationX: 14,
          rotationY: side * 8,
          opacity: 0,
          visibility: 'visible'
        });

        gsap.set(entry.wrap, {
          ...makeStartVars(),
          visibility: 'hidden',
          zIndex: entry.isBridge ? (50 + idx) : (10 + idx)
        });

        if (entry.isBridge && showcaseMode) {
          const lane = bridgeCursor++;
          const sp = restSpots[lane % restSpots.length];
          const spawnAt = burstStart + (lane / bridgeTotal) * (s9Dur * 0.22);
          const travelDur = s9Dur * 0.38;
          const cardTl = gsap.timeline();
          cardTl.fromTo(entry.wrap, makeStartVars(), {
            x: midX,
            y: midY,
            scale: 0.96,
            rotation: side * 10,
            rotationX: 6,
            rotationY: side * -6,
            opacity: 1,
            visibility: 'visible',
            duration: travelDur * 0.42,
            ease: 'power2.out'
          })
          .to(entry.wrap, {
            x: sp.x,
            y: sp.y,
            scale: sp.scale,
            rotation: sp.rot,
            rotationX: 0,
            rotationY: 0,
            opacity: 1,
            visibility: 'visible',
            duration: travelDur * 0.58,
            ease: 'power3.out'
          });
          tl.add(cardTl, spawnAt);
          burstTweens.push(cardTl);
        } else if (entry.isBridge && autoScrollMode) {
          const lane = bridgeCursor++;
          const sp = restSpots[lane % restSpots.length];
          const spawnAt = burstStart + (lane / bridgeTotal) * (s9Dur * 0.18);
          const popDur = s9Dur * 0.11;
          const fanDur = s9Dur * 0.16;
          const spillStartAt = t8 + s9Dur * 0.72 + lane * (s9Dur * 0.018);
          const cascadeDur = s9Dur * 0.16;
          const holdShift = Math.max(0.02, spillStartAt - (spawnAt + popDur + fanDur));
          const spreadFrac = (lane - 3) / 3.2;
          const spillMidX = Math.round(originX + spreadFrac * Math.min(curW * 0.34, 420));
          const spillMidY = Math.round(originY + curH * (0.17 + (lane % 2) * 0.06));
          const spillEndX = Math.round(sp.x + spreadFrac * 44);
          const spillEndY = curH + 125 + (lane % 3) * 26;
          const cardTl = gsap.timeline();
          cardTl.fromTo(entry.wrap, makeStartVars(), {
            x: spillMidX,
            y: spillMidY,
            scale: Math.max(0.86, sp.scale * 0.96),
            rotation: spreadFrac * 8,
            rotationX: 6,
            rotationY: -spreadFrac * 8,
            opacity: 1,
            visibility: 'visible',
            duration: popDur,
            ease: 'power2.out'
          })
          .to(entry.wrap, {
            x: sp.x,
            y: sp.y,
            scale: sp.scale,
            rotation: sp.rot,
            rotationX: 0,
            rotationY: 0,
            opacity: 1,
            visibility: 'visible',
            duration: fanDur,
            ease: 'back.out(1.25)'
          })
          .to(entry.wrap, {
            y: sp.y + (lane % 2 === 0 ? -5 : 5),
            duration: holdShift,
            ease: 'sine.inOut'
          })
          .to(entry.wrap, {
            x: spillEndX,
            y: spillEndY,
            scale: Math.min(1.06, sp.scale * 1.04),
            rotation: sp.rot * 0.6 + spreadFrac * 5,
            rotationX: -6,
            rotationY: 0,
            opacity: 0.94,
            duration: cascadeDur,
            ease: 'power2.in'
          });
          tl.add(cardTl, spawnAt);
          burstTweens.push(cardTl);
        } else {
          const tNorm = idx / ambientTotal;
          const spawnAt = burstStart + tNorm * (s9Dur * (autoScrollMode ? 0.18 : 0.28));
          const travelDur = s9Dur * (autoScrollMode ? 0.34 : 0.38);
          const endX = Math.round(originX + arcNorm * swirlSpread * 1.2);
          const endY = curH + 95 + (idx % 3) * 26;
          const endRot = arcNorm * 12;
          const cardTl = gsap.timeline({
            onComplete: () => {
              entry.wrap.style.display = 'none';
            }
          });
          cardTl.fromTo(entry.wrap, makeStartVars(), {
            x: midX,
            y: midY,
            scale: 0.92 + (idx % 3) * 0.03,
            rotation: endRot * 0.65,
            rotationX: 6,
            rotationY: side * -6,
            opacity: 0.94,
            visibility: 'visible',
            duration: travelDur * 0.40,
            ease: 'power2.out'
          })
          .to(entry.wrap, {
            x: endX,
            y: endY,
            scale: 1.00,
            rotation: endRot,
            rotationX: -6,
            rotationY: side * 5,
            opacity: 0,
            duration: travelDur * 0.60,
            ease: 'power2.in'
          });
          tl.add(cardTl, spawnAt);
          burstTweens.push(cardTl);
        }
      });

      if (showcaseMode && dom.els.scrollHint) {
        tl.call(() => {
          if (!disposed && dom.els.scrollHint) {
            dom.els.scrollHint.classList.add('is-visible');
          }
        }, null, t9 - s9Dur * 0.14);
      }
    }
  }

  /* ------------------------- حلقهٔ رندر Canvas ------------------------- */
  function renderCanvas() {
    if (!ctx) return;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, W, H);
    if (!clearedOverlayBg) {
      clearedOverlayBg = true;
      overlay.style.backgroundColor = 'transparent';
    }
    const uiScale = Math.max(0.55, Math.min(1, Math.min(vW, vH) / 480));

    // ۱) پس‌زمینه پایه تیره
    const navyMix = mixRgb(palette.bgDeep, palette.bgNavy, 0.45);
    const darkGrad = ctx.createRadialGradient(vCx, vCy, 0, vCx, vCy, Math.max(W, H) * 0.78);
    darkGrad.addColorStop(0, cfgColorHex(navyMix));
    darkGrad.addColorStop(1, cfgColorHex(palette.bgDeep));
    ctx.fillStyle = darkGrad;
    ctx.fillRect(0, 0, W, H);

    // ۲) شبکه نقطه‌ای صحنه ۱ + تپش نقطه زرد
    if (anim.dotAlpha > 0.001) {
      const cx = vCx, cy = vCy;
      if (dotCacheCanvas && typeof ctx.drawImage === 'function') {
        ctx.save();
        ctx.globalAlpha = anim.dotAlpha;
        ctx.drawImage(dotCacheCanvas, 0, 0, W, H);
        ctx.restore();
      } else {
        const spacing = Math.round((mobile ? 38 : 48) * Math.max(0.75, uiScale));
        const maxR = Math.hypot(cx, cy);
        ctx.fillStyle = rgba(palette.blueLight, 0.22 * anim.dotAlpha);
        for (let y = (H % spacing) * 0.5; y < H; y += spacing) {
          for (let x = (W % spacing) * 0.5; x < W; x += spacing) {
            const dist = Math.hypot(x - cx, y - cy);
            const falloff = Math.max(0.08, 1 - dist / (maxR * 0.9));
            ctx.globalAlpha = falloff * anim.dotAlpha * 0.42;
            ctx.fillRect(x - 1, y - 1, 2, 2);
          }
        }
        ctx.globalAlpha = 1;
      }

      const pulseR = (7 + anim.dotPulse * 6) * uiScale;
      const glow = ctx.createRadialGradient(cx, cy, 0, cx, cy, pulseR * 5.2);
      glow.addColorStop(0, rgba(palette.accentGoldGlow, 0.9 * anim.dotAlpha));
      glow.addColorStop(0.35, rgba(palette.accentGold, 0.42 * anim.dotAlpha));
      glow.addColorStop(1, rgba(palette.accentGold, 0));
      ctx.fillStyle = glow;
      ctx.beginPath();
      ctx.arc(cx, cy, pulseR * 5.2, 0, Math.PI * 2);
      ctx.fill();

      const rippleR = (14 + ((anim.time * 42) % 64)) * uiScale;
      const rippleA = (1 - ((anim.time * 42) % 64) / 64) * 0.45 * anim.dotAlpha;
      ctx.strokeStyle = rgba(palette.accentGoldLight, rippleA);
      ctx.lineWidth = 1.4;
      ctx.beginPath();
      ctx.arc(cx, cy, rippleR, 0, Math.PI * 2);
      ctx.stroke();

      ctx.fillStyle = rgba(palette.accentGold, anim.dotAlpha);
      ctx.beginPath();
      ctx.arc(cx, cy, pulseR, 0, Math.PI * 2);
      ctx.fill();
    }

    // ۳) پرده آبی روشن صحنه ۲ و ۳
    if (anim.curtainOpen > 0.001 && anim.scene3BgAlpha > 0.001) {
      const halfH = anim.curtainOpen * Math.max(vCy, H - vCy) * 1.04;
      const top = vCy - halfH;
      const gLight = ctx.createRadialGradient(vCx, vCy - vH * 0.04, 0, vCx, vCy, Math.max(W, H) * 0.75);
      gLight.addColorStop(0, cfgColorHex(palette.bgLightBlue));
      gLight.addColorStop(1, cfgColorHex(palette.bgLightBlueSoft));

      ctx.save();
      ctx.globalAlpha = Math.max(0, Math.min(1, anim.scene3BgAlpha));
      ctx.fillStyle = gLight;
      ctx.fillRect(0, top, W, halfH * 2);

      const driftX = vCx + Math.sin(anim.time * 0.8) * (vW * 0.14);
      const driftY = vCy - vH * 0.08 + Math.cos(anim.time * 0.6) * (vH * 0.06);
      const orb = ctx.createRadialGradient(driftX, driftY, 0, driftX, driftY, Math.min(vW, vH) * 0.42);
      orb.addColorStop(0, rgba(palette.accentGoldGlow, 0.24));
      orb.addColorStop(0.5, rgba(palette.blueLight, 0.12));
      orb.addColorStop(1, rgba(palette.blueLight, 0));
      ctx.fillStyle = orb;
      ctx.fillRect(0, top, W, halfH * 2);
      ctx.restore();
    }

    // موج نور افقی صحنه ۲
    if (anim.streakProgress > 0.001 && anim.streakProgress < 0.995) {
      const sx = W * (1.15 - anim.streakProgress * 1.35);
      const sy = vCy;
      const beamW = W * 0.55;
      const beamAlpha = Math.sin(anim.streakProgress * Math.PI);
      const beam = ctx.createLinearGradient(sx - beamW, sy, sx + beamW, sy);
      beam.addColorStop(0, 'rgba(37,99,235,0)');
      beam.addColorStop(0.35, rgba(palette.blueLight, 0.7 * beamAlpha));
      beam.addColorStop(0.5, rgba(palette.accentGoldGlow, 0.98 * beamAlpha));
      beam.addColorStop(0.65, rgba(palette.accentGold, 0.8 * beamAlpha));
      beam.addColorStop(1, 'rgba(245,158,11,0)');

      ctx.save();
      ctx.fillStyle = beam;
      ctx.fillRect(0, sy - 18, W, 36);
      ctx.fillStyle = rgba({ r: 255, g: 255, b: 255 }, 0.95 * beamAlpha);
      ctx.fillRect(sx - beamW * 0.35, sy - 2, beamW * 0.7, 4);
      ctx.restore();
    }

    // ۴) لایهٔ سفید گرم صحنه ۷ (پس‌زمینه لوگو و ذرات)
    if (anim.warmWhiteAlpha > 0.001) {
      ctx.save();
      ctx.globalAlpha = Math.max(0, Math.min(1, anim.warmWhiteAlpha));
      const grad = ctx.createRadialGradient(vCx, vCy - vH * 0.05, 0, vCx, vCy, Math.max(W, H) * 0.8);
      grad.addColorStop(0, cfgColorHex(palette.bgWarmWhite));
      grad.addColorStop(1, '#F1EFE7');
      ctx.fillStyle = grad;
      ctx.fillRect(0, 0, W, H);
      ctx.restore();
    }

    // هالهٔ انتقالی به نقطهٔ پوشه (صحنه ۸ -> ۹)
    if (anim.transitionGlowAlpha > 0.01) {
      const targetY = H * (mobile ? 0.25 : 0.26);
      const tGlow = ctx.createRadialGradient(vCx, targetY, 0, vCx, targetY, Math.min(W, H) * 0.46);
      tGlow.addColorStop(0, rgba(palette.blueLight, 0.34 * anim.transitionGlowAlpha));
      tGlow.addColorStop(0.45, rgba(palette.accentGold, 0.14 * anim.transitionGlowAlpha));
      tGlow.addColorStop(1, 'rgba(6,16,36,0)');
      ctx.fillStyle = tGlow;
      ctx.fillRect(0, 0, W, H);
    }

    // ۵) همگرایی ذرات صحنه ۷
    if (anim.ringOpacity > 0.005) {
      const cx = vCx, cy = vCy;
      const ringR = Math.min(vW, vH) * (mobile ? 0.18 : 0.14);
      const startR = Math.max(vW, vH) * 0.62;
      const p = anim.particleProgress;

      ctx.save();
      particles.forEach((pt) => {
        const curDist = startR * pt.distFactor * (1 - p) + ringR * p;
        const spiralOffset = (1 - p) * 1.45;
        const a = pt.angle + pt.jitterAngle * (1 - p) + spiralOffset + anim.ringRotate;
        const x = cx + Math.cos(a) * curDist;
        const y = cy + Math.sin(a) * curDist;

        ctx.fillStyle = pt.isGold
          ? rgba(palette.accentGold, anim.ringOpacity * 0.95)
          : rgba(palette.bluePrimary, anim.ringOpacity * (0.55 + p * 0.35));
        ctx.beginPath();
        ctx.arc(x, y, pt.radius, 0, Math.PI * 2);
        ctx.fill();
      });

      if (p > 0.55) {
        const ringAlpha = ((p - 0.55) / 0.45) * anim.ringOpacity * 0.45;
        ctx.strokeStyle = rgba(palette.accentGold, ringAlpha);
        ctx.lineWidth = 1.8;
        ctx.beginPath();
        ctx.arc(cx, cy, ringR, 0, Math.PI * 2);
        ctx.stroke();
      }
      ctx.restore();
    }

    // ۶) متابال صحنه ۸ (فقط در حالت‌های بدون صحنه پوشه)
    if (!hasFolderSpill && anim.metaballProgress > 0.001) {
      const cx = vCx, cy = vCy;
      const maxRadius = Math.max(
        Math.hypot(cx, cy),
        Math.hypot(W - cx, H - cy),
        Math.hypot(cx, H - cy),
        Math.hypot(W - cx, cy)
      ) * 1.16;
      const mp = anim.metaballProgress;
      const baseR = mp * maxRadius;
      const wobbleAmp = Math.sin(mp * Math.PI) * (mobile ? 26 : 44);

      const traceBlobPath = (radiusOffset) => {
        const steps = 40;
        ctx.beginPath();
        for (let i = 0; i <= steps; i++) {
          const theta = (i / steps) * Math.PI * 2;
          const lobe = Math.sin(theta * 3 + anim.time * 4.5) * 0.55
            + Math.cos(theta * 5 - anim.time * 3.2) * 0.35
            + Math.sin(theta * 2 + mp * 4) * 0.25;
          const r = Math.max(0, baseR + radiusOffset + lobe * wobbleAmp);
          const bx = cx + Math.cos(theta) * r;
          const by = cy + Math.sin(theta) * r;
          if (i === 0) ctx.moveTo(bx, by);
          else ctx.lineTo(bx, by);
        }
        ctx.closePath();
      };

      ctx.save();
      ctx.globalCompositeOperation = 'destination-out';
      traceBlobPath(0);
      ctx.fillStyle = '#000';
      ctx.fill();
      ctx.restore();

      const rimAlpha = Math.sin(mp * Math.PI);
      if (rimAlpha > 0.01) {
        ctx.save();
        traceBlobPath(10);
        ctx.strokeStyle = rgba(palette.bluePrimary, 0.72 * rimAlpha);
        ctx.lineWidth = mobile ? 14 : 22;
        ctx.stroke();

        traceBlobPath(2);
        ctx.strokeStyle = rgba(palette.accentGoldLight, 0.90 * rimAlpha);
        ctx.lineWidth = mobile ? 6 : 9;
        ctx.stroke();
        ctx.restore();
      }
    }
  }

  let lastNow = performance.now();
  const loop = (now) => {
    if (disposed || hiddenPaused || settled) return;
    const dtMs = Math.min(60, Math.max(1, now - lastNow));
    lastNow = now;
    anim.time += dtMs / 1000;
    renderCanvas();
    rafId = requestAnimationFrame(loop);
  };

  /* -------------------- توقف و ازسرگیری با تغییر تب -------------------- */
  const onVisibilityChange = () => {
    if (disposed || finished || settled) return;
    if (document.hidden) {
      if (hiddenPaused) return;
      hiddenPaused = true;
      cancelAnimationFrame(rafId);
      cancelAnimationFrame(preRaf);
      clearTimeout(watchdogTimer);
      remainingWatchdogMs = Math.max(500, remainingWatchdogMs - (performance.now() - watchdogStartedAt));
      if (tl) {
        try { tl.pause(); } catch { }
      }
      audio.pause();
    } else {
      if (!hiddenPaused) return;
      hiddenPaused = false;
      lastNow = performance.now();
      scheduleWatchdog(remainingWatchdogMs);
      if (tl) {
        try { tl.resume(); } catch { }
        rafId = requestAnimationFrame(loop);
      } else {
        preRaf = requestAnimationFrame(drawBootFrame);
      }
      audio.resume(tl ? tl.time() : 0).catch(() => { });
    }
  };
  document.addEventListener('visibilitychange', onVisibilityChange);

  /* ------------------------- توقف و استقرار / پاک‌سازی ------------------------- */
  function skip() {
    if (disposed || skipped) return;
    if (showcaseMode) {
      if (settled) return;
      skipped = true;
      const skipFadeMs = cfg.audio?.skipFadeOutMs ?? 180;
      audio.stop(skipFadeMs);
      settleShowcaseStage(true);
      return;
    }
    if (autoScrollMode) {
      if (finished) return;
      skipped = true;
      const skipFadeMs = cfg.audio?.skipFadeOutMs ?? 180;
      audio.stop(skipFadeMs);
      handoffToModules(true);
      return;
    }
    if (finished) return;
    skipped = true;
    if (tl) {
      try { tl.pause(); } catch { }
    }
    const skipFadeMs = cfg.audio?.skipFadeOutMs ?? 200;
    audio.stop(skipFadeMs);
    overlay.style.transition = 'opacity 260ms cubic-bezier(0.16, 1, 0.3, 1)';
    overlay.style.opacity = '0';
    skipTimer = setTimeout(() => finishIntro(), Math.max(240, skipFadeMs + 40));
  }

  function localDispose(forceStopAudio = true) {
    if (disposed) return;
    disposed = true;
    if (forceStopAudio && activeHandoffCleanup) {
      try { activeHandoffCleanup(); } catch { }
      activeHandoffCleanup = null;
    }
    clearTimeout(watchdogTimer);
    clearTimeout(skipTimer);
    cancelAnimationFrame(rafId);
    cancelAnimationFrame(preRaf);
    if (tl) {
      try { tl.kill(); } catch { }
    }
    burstTweens.forEach((tw) => { try { tw.kill(); } catch { } });
    burstTweens = [];
    idleFloatTweens.forEach((tw) => { try { tw.kill(); } catch { } });
    idleFloatTweens = [];
    scrollTriggerInsts.forEach((st) => { try { st.kill(); } catch { } });
    scrollTriggerInsts = [];
    if (scrollHintListener) {
      window.removeEventListener('scroll', scrollHintListener);
      scrollHintListener = null;
    }
    if (ro) { ro.disconnect(); }
    if (onHeroScroll) window.removeEventListener('scroll', onHeroScroll);
    window.removeEventListener('keydown', onKeyDown);
    document.removeEventListener('visibilitychange', onVisibilityChange);
    removeGestureUnlock();
    audio.setTimelineTimeProvider(null);
    audio.setStateChangeListener(null);
    if (forceStopAudio || skipped) {
      audio.dispose();
    }
    if (ctx) ctx.clearRect(0, 0, canvas.width, canvas.height);
    dotCacheCanvas = null;
    clearBootFlags();
    state = null;
  }

  function refreshBurstCardsContent() {
    if (disposed || !dom?.burst?.allCards?.length) return;
    const folderCfg = cfg?.folderScene || DEFAULT_CONFIG.folderScene;
    const sourceModules = (Array.isArray(dynamicModulesOverride) && dynamicModulesOverride.length > 0)
      ? dynamicModulesOverride
      : (Array.isArray(folderCfg.modules) && folderCfg.modules.length >= 7 ? folderCfg.modules : DEFAULT_MODULES);
    const modules = sourceModules.slice(0, 7);
    const subtitleFallback = folderCfg.subtitle || 'ماژول نرم‌افزاری فروغ آریا';

    for (const entry of dom.burst.allCards) {
      const mod = modules[entry.index % modules.length];
      if (!mod) continue;
      entry.moduleId = mod.id;
      if (entry.isBridge && entry.wrap) {
        entry.wrap.dataset.bridgeModule = mod.id;
      }
      if (entry.iconBox) renderBurstCardIcon(entry.iconBox, mod);
      if (entry.titleEl) entry.titleEl.textContent = mod.title;
      if (entry.subEl) entry.subEl.textContent = mod.subtitle || subtitleFallback;
    }
  }

  state = { skip, dispose: () => localDispose(true), refreshBurstCardsContent };

  const fontGate = document.fonts && document.fonts.ready
    ? Promise.race([document.fonts.ready, new Promise((r) => setTimeout(r, 120))])
    : Promise.resolve();

  (async () => {
    try {
      const loaders = [
        loadConfig(refs.configPath),
        loadScriptOnce(assetUrl('lib/gsap/gsap.min.js'), () => !!window.gsap, 4500),
        fontGate
      ];
      if (showcaseMode) {
        loaders.push(loadScriptOnce(assetUrl('lib/gsap/ScrollTrigger.min.js'), () => !!window.ScrollTrigger, 4500));
      }
      const [loadedCfg] = await Promise.all(loaders);

      if (disposed || finished) return;

      const loadedQFlag = loadedCfg.behavior.allowQueryReplay ? queryFlag() : null;
      const loadedForce = !!(showcaseMode || heroSection || (autoScrollMode && refs.forcePlay !== false) || refs.forcePlay || loadedQFlag === 'replay');
      const shouldSkipAfterCfg = (!showcaseMode && !autoScrollMode && !heroSection && loadedQFlag === 'skip')
        || !loadedCfg.behavior.enabled
        || (!loadedForce && loadedCfg.behavior.playOncePerSession && hasSeenSession(loadedCfg));

      if (shouldSkipAfterCfg) {
        finishIntro();
        return;
      }

      const gsap = window.gsap;
      if (!gsap) {
        finishIntro();
        return;
      }
      if (showcaseMode && window.ScrollTrigger && typeof gsap.registerPlugin === 'function') {
        try { gsap.registerPlugin(window.ScrollTrigger); } catch { }
      }

      cfg = loadedCfg;
      mobile = isMobileContext(cfg, heroSection || hasFolderSpill);
      palette = buildPalette(cfg.colors);
      applyThemeVars(overlay, cfg.colors);
      dom = populateStage(stage, cfg, mobile);
      rebuildDotCache();
      if (initialIntent.shouldStartNow || initialIntent.wantsAudio) {
        audio.preload(cfg.audio).catch(() => { });
      }

      const timings = mobile ? cfg.timings.mobile : cfg.timings.desktop;
      if (!hiddenPaused) {
        scheduleWatchdog(((timings.scene9End || timings.scene8End || timings.total || 7.0) + 3) * 1000);
      } else {
        remainingWatchdogMs = ((timings.scene9End || timings.scene8End || timings.total || 7.0) + 3) * 1000;
      }

      cancelAnimationFrame(preRaf);
      lastNow = performance.now();
      buildAndStartTimeline(gsap, timings, cfg);
      if (hiddenPaused) {
        try { tl.pause(); } catch { }
      } else {
        rafId = requestAnimationFrame(loop);
      }
    } catch {
      finishIntro();
    }
  })();

  return { started: true, reducedMotion: false, soundOn: !initialIntent.muted };
}

export function setDynamicModules(items) {
  if (!Array.isArray(items) || items.length === 0) {
    dynamicModulesOverride = null;
    return;
  }
  dynamicModulesOverride = items
    .filter((x) => x && (x.id || x.slug || x.title))
    .map((x) => ({
      id: String(x.id || x.slug || 'automation'),
      title: String(x.title || ''),
      subtitle: String(x.subtitle || 'ماژول نرم‌افزاری فروغ آریا'),
      icon: String(x.icon || x.id || 'automation'),
      href: String(x.href || '/catalog')
    }));
  if (state && typeof state.refreshBurstCardsContent === 'function') {
    state.refreshBurstCardsContent();
  }
}

export function replay() {
  if (!lastMountArgs) return { started: false, reducedMotion: false };
  if (activeHandoffCleanup) {
    try { activeHandoffCleanup(); } catch { }
    activeHandoffCleanup = null;
  }
  const host = lastMountArgs.refs?.overlay?.closest('.intro-showcase-stage');
  if (host) {
    host.style.marginTop = '';
    host.style.removeProperty('--im-dock-pull');
    host.style.removeProperty('--im-top-offset');
  }
  if (lastMountArgs.refs?.overlay) {
    lastMountArgs.refs.overlay.classList.remove('is-docked', 'is-dismissed', 'is-exiting');
    lastMountArgs.refs.overlay.style.display = '';
    lastMountArgs.refs.overlay.style.backgroundColor = '';
    lastMountArgs.refs.overlay.style.visibility = '';
    lastMountArgs.refs.overlay.style.opacity = '';
    lastMountArgs.refs.overlay.style.transition = '';
  }
  const dockCap = lastMountArgs.refs?.stage?.querySelector('[data-im-el="dockCaption"]');
  if (dockCap) {
    dockCap.style.opacity = '';
    dockCap.style.transform = '';
  }
  const scrollHint = lastMountArgs.refs?.stage?.querySelector('[data-im-el="scrollHint"]');
  if (scrollHint) scrollHint.classList.remove('is-visible', 'is-scrolled-away');
  const burstLayer = lastMountArgs.refs?.stage?.querySelector('[data-im-el="burstLayer"]');
  if (burstLayer) {
    burstLayer.innerHTML = '';
    burstLayer.style.visibility = '';
  }
  const targetSel = lastMountArgs.refs?.modulesTargetSelector || '#modulesSection';
  const targetSection = document.querySelector(targetSel);
  if (targetSection) {
    const tray = targetSection.querySelector('[data-im-tray]');
    if (tray && tray.classList) tray.classList.remove('is-arranging');
    targetSection.querySelectorAll('[data-module-id]').forEach((el) => {
      el.style.opacity = '';
      el.style.transform = '';
      if (el.classList) el.classList.remove('is-just-placed');
    });
  }
  if (window.scrollY > 0) instantScrollTo(0);
  return mount(lastMountArgs.refs, lastMountArgs.dotNetRef);
}

export function skip() {
  if (state && typeof state.skip === 'function') state.skip();
}

export function dispose() {
  if (state && typeof state.dispose === 'function') state.dispose();
  if (activeHandoffCleanup) {
    try { activeHandoffCleanup(); } catch { }
    activeHandoffCleanup = null;
  }
}
