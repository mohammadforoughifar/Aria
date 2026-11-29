/* ============================================================================
   module-icons.js — موتور آیکون‌های موشنی بخش «نرم‌افزارها و ماژول‌ها»
   ----------------------------------------------------------------------------
   - هر هفت آیکون به‌صورت SVG خالص (viewBox="0 0 96 96") با سبک مسطح Material،
     سایهٔ نرم از پیش ساخته‌شده (بدون blur/filter) و یک تأکید زرد (#F59E0B)
   - حروف عدد فارسی در آیکون سامانه مودیان با مسیر برداری خالص Vazirmatn
   - تمام مختصات چرخش/مقیاس GSAP با svgOrigin دقیق در فضای 96×96
   - هر آیکون فقط یک Timeline واحد GSAP (paused) در Map دارد
   ============================================================================ */

const DEFAULT_MODULE_ICON_CONFIG = {
  cycleDurationSec: 1.5,
  loopPauseSec: 0.3,
  hoverScale: 1.06,
  returnDurationSec: 0.25,
  triggerOn: 'icon',
  accentColor: '#F59E0B',
  accentLight: '#FBBF24',
  accentGlow: '#FDE68A'
};

const ICON_ALIASES = {
  automation: 'automation',
  mail: 'automation',
  workorder: 'workorder',
  list: 'workorder',
  pos: 'pos',
  cart: 'pos',
  'erp-hr': 'erp-hr',
  users: 'erp-hr',
  tax: 'tax',
  shield: 'tax',
  archive: 'archive',
  file: 'archive',
  messenger: 'messenger',
  message: 'messenger'
};

const TAX_PERSIAN_PATHS = {
  0: 'M57.44 37.88H55.41V36.38Q55.41 34.62 55.28 33.21Q55.14 31.79 54.83 30.61Q54.53 29.43 54.03 28.39L55.92 27.7Q56.76 29.55 57.1 31.66Q57.44 33.78 57.44 36.41Z',
  1: 'M53.63 37.88H51.61V36.38Q51.61 34.62 51.47 33.21Q51.33 31.79 51.03 30.61Q50.73 29.43 50.22 28.39L52.12 27.7Q52.95 29.55 53.29 31.66Q53.63 33.78 53.63 36.41Z M58.16 33.84Q57.35 33.84 56.65 33.64Q55.96 33.43 55.55 32.86Q55.13 32.29 55.13 31.18Q55.13 30.62 55.32 30.03Q55.5 29.43 55.87 28.92Q56.23 28.42 56.75 28.1Q57.27 27.78 57.95 27.78Q58.85 27.78 59.44 28.17Q60.04 28.55 60.39 29.23Q60.74 29.92 60.9 30.83Q61.06 31.73 61.09 32.77Q61.1 33.14 61.12 33.75Q61.13 34.37 61.14 35.1Q61.16 35.84 61.17 36.57Q61.19 37.29 61.21 37.88H59.2Q59.17 36.81 59.15 35.77Q59.13 34.73 59.11 33.74Q58.82 33.79 58.59 33.81Q58.37 33.84 58.16 33.84ZM58.06 31.78Q58.24 31.78 58.55 31.75Q58.86 31.72 59.06 31.67Q59.03 31.22 58.92 30.8Q58.81 30.37 58.58 30.1Q58.34 29.82 57.93 29.82Q57.58 29.82 57.36 30.06Q57.15 30.3 57.07 30.61Q56.98 30.93 56.98 31.18Q56.98 31.5 57.18 31.64Q57.38 31.78 58.06 31.78Z',
  2: 'M54.81 27.88Q54.85 28.22 54.87 28.59Q54.9 28.96 54.9 29.31Q54.9 30.38 54.62 31.19Q54.34 32.01 53.7 32.46Q53.06 32.92 51.95 32.92Q51.75 32.92 51.43 32.9Q51.12 32.89 50.84 32.83Q50.93 33.78 50.97 34.68Q51.01 35.58 51.01 36.41V37.88H48.98V36.38Q48.98 34.62 48.85 33.21Q48.71 31.79 48.41 30.61Q48.11 29.43 47.6 28.39L49.5 27.71Q49.72 28.25 49.88 28.66Q50.03 29.08 50.25 29.6Q50.42 30.02 50.6 30.28Q50.79 30.53 51.08 30.65Q51.37 30.76 51.88 30.76Q52.47 30.76 52.76 30.42Q53.05 30.08 53.05 29.56Q53.05 29.16 53 28.78Q52.95 28.41 52.89 28.06Z M59.2 28.1H61.11Q61.41 29.98 61.99 31.71Q62.57 33.45 63.25 34.88Q63.93 36.32 64.54 37.3L62.7 38.3Q62.29 37.55 61.81 36.52Q61.33 35.5 60.89 34.35Q60.45 33.2 60.15 32.09Q59.65 33.95 58.94 35.56Q58.23 37.17 57.6 38.3L55.76 37.3Q56.37 36.32 57.05 34.88Q57.73 33.45 58.31 31.71Q58.89 29.97 59.2 28.1Z',
  3: 'M55.78 32.92Q55.29 32.92 54.81 32.75Q54.34 32.57 54.08 32.28Q53.82 32.55 53.41 32.74Q53 32.92 52.61 32.92Q52.51 32.92 52.35 32.92Q52.2 32.91 52.09 32.89Q52.2 33.85 52.23 34.69Q52.26 35.53 52.26 36.41V37.88H50.23V36.38Q50.23 34.62 50.1 33.21Q49.96 31.79 49.66 30.61Q49.36 29.43 48.85 28.39L50.75 27.71Q51.01 28.34 51.18 28.85Q51.35 29.35 51.63 30Q51.76 30.32 51.96 30.54Q52.15 30.76 52.54 30.76Q52.97 30.76 53.1 30.43Q53.23 30.1 53.23 29.46L53.25 28.34L54.88 28.25L54.93 29.31Q54.96 30.21 55.15 30.48Q55.33 30.76 55.7 30.76Q55.99 30.76 56.13 30.56Q56.27 30.36 56.31 30.06Q56.36 29.76 56.36 29.44Q56.36 29.07 56.3 28.69Q56.24 28.31 56.21 28.06L58.12 27.88Q58.15 28.25 58.18 28.64Q58.2 29.02 58.2 29.4Q58.2 30.33 57.98 31.13Q57.75 31.93 57.22 32.43Q56.7 32.92 55.78 32.92Z M62.61 37.88H60.59V36.38Q60.59 34.62 60.45 33.21Q60.31 31.79 60.01 30.61Q59.71 29.43 59.2 28.39L61.1 27.7Q61.93 29.55 62.27 31.66Q62.61 33.78 62.61 36.41Z'
};

let uidCounter = 1;
let iconRegistryId = 1;
const registry = new Map();
let cachedConfigPromise = null;
let cachedGsapPromise = null;
let sharedObserver = null;
let lastInputKeyboard = false;

if (typeof window !== 'undefined') {
  try {
    window.addEventListener('keydown', (ev) => {
      if (ev && (ev.key === 'Tab' || ev.key === 'ArrowDown' || ev.key === 'ArrowUp' || ev.key === 'ArrowLeft' || ev.key === 'ArrowRight')) {
        lastInputKeyboard = true;
      }
    }, { capture: true, passive: true });
    window.addEventListener('pointerdown', () => {
      lastInputKeyboard = false;
    }, { capture: true, passive: true });
  } catch { }
}

export function normalizeIconName(name) {
  const key = String(name || 'automation').trim().toLowerCase();
  return ICON_ALIASES[key] || 'automation';
}

function assetUrl(rel) {
  return new URL(String(rel || '').replace(/^\/+/, ''), document.baseURI).href;
}

function loadGsapOnce(timeoutMs = 4500) {
  if (typeof window !== 'undefined' && window.gsap) return Promise.resolve(window.gsap);
  if (cachedGsapPromise) return cachedGsapPromise;

  const src = assetUrl('lib/gsap/gsap.min.js');
  cachedGsapPromise = new Promise((resolve) => {
    let settled = false;
    const done = (g) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      resolve(g || null);
    };
    const timer = setTimeout(() => done(window.gsap || null), timeoutMs);

    const existing = document.querySelector(`script[data-im-lib="${src}"], script[src*="gsap.min.js"]`);
    if (existing) {
      if (window.gsap) return done(window.gsap);
      existing.addEventListener('load', () => done(window.gsap || null), { once: true });
      existing.addEventListener('error', () => done(null), { once: true });
      return;
    }

    const s = document.createElement('script');
    s.src = src;
    s.async = true;
    s.dataset.imLib = src;
    s.onload = () => done(window.gsap || null);
    s.onerror = () => done(null);
    document.head.appendChild(s);
  });
  return cachedGsapPromise;
}

function loadConfigOnce() {
  if (cachedConfigPromise) return cachedConfigPromise;
  cachedConfigPromise = (async () => {
    let timer = 0;
    try {
      const ctrl = typeof AbortController === 'function' ? new AbortController() : null;
      if (ctrl) timer = setTimeout(() => ctrl.abort(), 1200);
      const res = await fetch(assetUrl('intro.config.json'), {
        cache: 'no-cache',
        signal: ctrl ? ctrl.signal : undefined
      });
      clearTimeout(timer);
      if (!res.ok) return { ...DEFAULT_MODULE_ICON_CONFIG };
      const json = await res.json();
      const mi = json && json.moduleIcons && typeof json.moduleIcons === 'object' ? json.moduleIcons : {};
      return {
        ...DEFAULT_MODULE_ICON_CONFIG,
        ...mi,
        triggerOn: mi.triggerOn === 'card' ? 'card' : 'icon',
        cycleDurationSec: Math.max(0.9, Math.min(2.4, Number(mi.cycleDurationSec) || 1.5)),
        loopPauseSec: Math.max(0.05, Math.min(1.5, Number(mi.loopPauseSec) || 0.3)),
        hoverScale: Math.max(1.0, Math.min(1.16, Number(mi.hoverScale) || 1.06)),
        returnDurationSec: Math.max(0.14, Math.min(0.45, Number(mi.returnDurationSec) || 0.25))
      };
    } catch {
      clearTimeout(timer);
      return { ...DEFAULT_MODULE_ICON_CONFIG };
    }
  })();
  return cachedConfigPromise;
}

function prefersReducedMotion() {
  try {
    return !!(window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches);
  } catch {
    return false;
  }
}

function isTouchDevice() {
  try {
    return !!(window.matchMedia && window.matchMedia('(hover: none), (pointer: coarse)').matches);
  } catch {
    return false;
  }
}

/* --------------------- سازندهٔ SVG خالص (حالت استراحت) --------------------- */
export function buildIconSvgMarkup(rawName, options = {}) {
  const name = normalizeIconName(rawName);
  const p = options.prefix || `mi${uidCounter++}`;
  const accent = options.accentColor || DEFAULT_MODULE_ICON_CONFIG.accentColor;
  const accentLight = options.accentLight || DEFAULT_MODULE_ICON_CONFIG.accentLight;
  const accentGlow = options.accentGlow || DEFAULT_MODULE_ICON_CONFIG.accentGlow;
  const cls = options.svgClass ? ` class="${options.svgClass}"` : ' class="mi-svg"';

  const shadows = `
    <g class="mi-shadows" data-mi-shadows="1">
      <ellipse class="mi-shadow-outer" data-mi-shadow="1" cx="48" cy="84" rx="26" ry="5" fill="#0B1F3A" opacity="0.22"/>
      <ellipse class="mi-shadow-inner" cx="48" cy="84" rx="16" ry="2.8" fill="#0B1F3A" opacity="0.14"/>
    </g>`;

  const sheenDef = `
    <linearGradient id="${p}-sheen" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0%" stop-color="#FFFFFF" stop-opacity="0"/>
      <stop offset="50%" stop-color="#FFFFFF" stop-opacity="0.44"/>
      <stop offset="100%" stop-color="#FFFFFF" stop-opacity="0"/>
    </linearGradient>`;

  switch (name) {
    case 'automation':
      return `<svg${cls} viewBox="0 0 96 96" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <clipPath id="${p}-env"><rect x="16" y="39" width="64" height="39" rx="10"/></clipPath>
          <clipPath id="${p}-sheet"><rect x="25" y="13" width="46" height="46" rx="8"/></clipPath>
          <clipPath id="${p}-front"><path d="M16 45 L48 64 L80 45 V68 C80 73.5 75.5 78 70 78 H26 C20.5 78 16 73.5 16 68 Z"/></clipPath>
          ${sheenDef}
        </defs>
        ${shadows}
        <g class="mi-stage" data-mi-stage="1">
          <g class="mi-env" data-mi-env="1">
            <path class="mi-topflap" data-mi-flap="1" d="M16 46 V40 C16 38.5 16.8 37.2 18 36.4 L44.5 20.5 C46.6 19.2 49.4 19.2 51.5 20.5 L78 36.4 C79.2 37.2 80 38.5 80 40 V46 Z" fill="#1D4ED8"/>
            <rect x="16" y="39" width="64" height="39" rx="10" fill="#1E3A8A"/>
            <g class="mi-letter" data-mi-letter="1">
              <rect x="25" y="14" width="46" height="46" rx="8" fill="#FFFFFF"/>
              <rect x="25" y="14" width="46" height="8" rx="4" fill="#DBEAFE"/>
              <path class="mi-letter-fold" data-mi-fold="1" d="M25 18 C25 15.8 26.8 14 29 14 H67 C69.2 14 71 15.8 71 18 L48 26.5 Z" fill="#BFDBFE"/>
              <rect x="30.5" y="29.5" width="18" height="4" rx="2" fill="#2563EB"/>
              <rect x="30.5" y="36.5" width="16" height="3.2" rx="1.6" fill="#93C5FD"/>
              <rect x="30.5" y="42.5" width="12" height="3.2" rx="1.6" fill="#BFDBFE"/>
              <g class="mi-seal" data-mi-seal="1">
                <circle cx="60" cy="35" r="8.5" fill="${accent}"/>
                <circle cx="60" cy="35" r="6.4" fill="${accentLight}" opacity="0.35"/>
                <path d="M55.94 36.16 L58.34 38.56 A1.08 1.08 0 0 0 59.86 37.04 L57.46 34.64 A1.08 1.08 0 0 0 55.94 36.16 Z M59.92 38.51 L64.42 33.31 A1.08 1.08 0 0 0 62.78 31.89 L58.28 37.09 A1.08 1.08 0 0 0 59.92 38.51 Z" fill="#FFFFFF"/>
              </g>
              <g clip-path="url(#${p}-sheet)">
                <rect class="mi-sheen" data-mi-sheen="1" x="-42" y="8" width="24" height="72" transform="rotate(24 48 36)" fill="url(#${p}-sheen)" opacity="0"/>
              </g>
            </g>
            <path d="M16 45 L48 64 L80 45 V68 C80 73.5 75.5 78 70 78 H26 C20.5 78 16 73.5 16 68 Z" fill="#2563EB"/>
            <g clip-path="url(#${p}-front)">
              <path d="M16 74 L48 56 L80 74 V80 H16 Z" fill="#3B82F6"/>
            </g>
            <path d="M16 44.5 L48 63.5 L80 44.5 L80 46.8 L48 65.8 L16 46.8 Z" fill="#93C5FD" opacity="0.82"/>
            <g clip-path="url(#${p}-env)">
              <rect class="mi-sheen-env" data-mi-sheen-sub="1" x="-42" y="28" width="24" height="68" transform="rotate(24 48 58)" fill="url(#${p}-sheen)" opacity="0"/>
            </g>
          </g>
        </g>
      </svg>`;

    case 'workorder':
      return `<svg${cls} viewBox="0 0 96 96" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <clipPath id="${p}-clip"><rect x="20" y="18" width="56" height="60" rx="12"/></clipPath>
          ${sheenDef}
        </defs>
        ${shadows}
        <g class="mi-stage" data-mi-stage="1">
          <g class="mi-board" data-mi-board="1">
            <rect x="20" y="18" width="56" height="60" rx="12" fill="#2563EB"/>
            <rect x="24" y="22" width="48" height="52" rx="9" fill="#FFFFFF"/>
            <rect x="34" y="11" width="28" height="12" rx="6" fill="#1E3A8A"/>
            <circle cx="48" cy="17" r="2.4" fill="#93C5FD"/>
            <g class="mi-row" data-mi-row="0">
              <rect x="29" y="30" width="11" height="11" rx="3.2" fill="#2563EB"/>
              <path class="mi-check" data-mi-check="0" d="M31.6 35.6 L33.7 37.8 L37.6 33.4" fill="none" stroke="#FFFFFF" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" pathLength="100" stroke-dasharray="100" stroke-dashoffset="0"/>
              <rect class="mi-line" data-mi-line="0" x="44" y="33" width="22" height="5" rx="2.5" fill="#1E3A8A"/>
            </g>
            <g class="mi-row" data-mi-row="1">
              <rect x="29" y="45" width="11" height="11" rx="3.2" fill="#3B82F6"/>
              <path class="mi-check" data-mi-check="1" d="M31.6 50.6 L33.7 52.8 L37.6 48.4" fill="none" stroke="#FFFFFF" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" pathLength="100" stroke-dasharray="100" stroke-dashoffset="0"/>
              <rect class="mi-line" data-mi-line="1" x="44" y="48" width="18" height="5" rx="2.5" fill="#3B82F6"/>
            </g>
            <g class="mi-row" data-mi-row="2">
              <rect x="29" y="60" width="11" height="11" rx="3.2" fill="${accent}"/>
              <path class="mi-check mi-check--gold" data-mi-check="2" d="M31.6 65.6 L33.7 67.8 L37.6 63.4" fill="none" stroke="#FFFFFF" stroke-width="2.3" stroke-linecap="round" stroke-linejoin="round" pathLength="100" stroke-dasharray="100" stroke-dashoffset="0"/>
              <rect class="mi-line" data-mi-line="2" x="44" y="63" width="21" height="5" rx="2.5" fill="#93C5FD"/>
            </g>
            <g clip-path="url(#${p}-clip)">
              <rect class="mi-sheen" data-mi-sheen="1" x="-42" y="10" width="24" height="84" transform="rotate(24 48 48)" fill="url(#${p}-sheen)" opacity="0"/>
            </g>
          </g>
        </g>
      </svg>`;

    case 'pos':
      return `<svg${cls} viewBox="0 0 96 96" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <clipPath id="${p}-basket"><path d="M26 34 H77 L71.2 57.4 C70.4 60.7 67.4 63 64 63 H34.6 C31.4 63 28.6 60.8 27.8 57.7 Z"/></clipPath>
          ${sheenDef}
        </defs>
        ${shadows}
        <g class="mi-stage" data-mi-stage="1">
          <g class="mi-cart" data-mi-cart="1">
            <g class="mi-parcel" data-mi-parcel="1">
              <rect x="42" y="20" width="23" height="20" rx="5.5" fill="${accent}"/>
              <rect x="51.5" y="20" width="4" height="20" fill="${accentGlow}" opacity="0.92"/>
              <rect x="42" y="28" width="23" height="3.2" fill="${accentGlow}" opacity="0.72"/>
            </g>
            <path d="M14 25 H22.5 C24.3 25 25.8 26.2 26.2 28 L31.8 58 C32.3 60.8 34.8 63 37.7 63 H66" fill="none" stroke="#1E3A8A" stroke-width="4.4" stroke-linecap="round" stroke-linejoin="round"/>
            <rect x="11" y="22.5" width="9" height="5" rx="2.5" fill="#3B82F6"/>
            <path d="M26 34 H77 L71.2 57.4 C70.4 60.7 67.4 63 64 63 H34.6 C31.4 63 28.6 60.8 27.8 57.7 Z" fill="#2563EB"/>
            <path d="M26 34 H77 L74.6 43.5 H27.2 Z" fill="#60A5FA" opacity="0.92"/>
            <path d="M27.2 43.5 H74.6 L71.2 57.4 C70.4 60.7 67.4 63 64 63 H46 Z" fill="#1D4ED8" opacity="0.28"/>
            <rect x="35" y="47" width="32" height="3.2" rx="1.6" fill="#DBEAFE"/>
            <rect x="37.5" y="53.5" width="27" height="3.2" rx="1.6" fill="#93C5FD"/>
            <g clip-path="url(#${p}-basket)">
              <rect class="mi-sheen" data-mi-sheen="1" x="-36" y="20" width="22" height="60" transform="rotate(24 52 48)" fill="url(#${p}-sheen)" opacity="0"/>
            </g>
            <g class="mi-wheel" data-mi-wheel="0">
              <circle cx="37.5" cy="71" r="6.8" fill="#1E3A8A"/>
              <circle cx="37.5" cy="71" r="3.4" fill="#60A5FA"/>
              <rect x="36.9" y="65.2" width="1.2" height="11.6" rx="0.6" fill="#172554" opacity="0.72"/>
              <rect x="31.7" y="70.4" width="11.6" height="1.2" rx="0.6" fill="#172554" opacity="0.72"/>
              <circle cx="37.5" cy="71" r="1.7" fill="#FFFFFF"/>
            </g>
            <g class="mi-wheel" data-mi-wheel="1">
              <circle cx="62.5" cy="71" r="6.8" fill="#1E3A8A"/>
              <circle cx="62.5" cy="71" r="3.4" fill="#60A5FA"/>
              <rect x="61.9" y="65.2" width="1.2" height="11.6" rx="0.6" fill="#172554" opacity="0.72"/>
              <rect x="56.7" y="70.4" width="11.6" height="1.2" rx="0.6" fill="#172554" opacity="0.72"/>
              <circle cx="62.5" cy="71" r="1.7" fill="#FFFFFF"/>
            </g>
          </g>
        </g>
      </svg>`;

    case 'erp-hr':
      return `<svg${cls} viewBox="0 0 96 96" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <clipPath id="${p}-card"><rect x="14" y="14" width="68" height="66" rx="14"/></clipPath>
          ${sheenDef}
        </defs>
        ${shadows}
        <g class="mi-stage" data-mi-stage="1">
          <g class="mi-org" data-mi-org="1">
            <rect x="14" y="14" width="68" height="66" rx="14" fill="#DBEAFE"/>
            <rect x="16" y="16" width="64" height="62" rx="12" fill="#EFF6FF"/>
            <path class="mi-wire" data-mi-wire="0" d="M48 36 V47" fill="none" stroke="#2563EB" stroke-width="2.8" stroke-linecap="round" pathLength="100" stroke-dasharray="100" stroke-dashoffset="0"/>
            <path class="mi-wire" data-mi-wire="1" d="M26 56 V47 H70 V56" fill="none" stroke="#2563EB" stroke-width="2.8" stroke-linecap="round" stroke-linejoin="round" pathLength="100" stroke-dasharray="100" stroke-dashoffset="0"/>
            <path class="mi-wire" data-mi-wire="2" d="M48 47 V56" fill="none" stroke="#2563EB" stroke-width="2.8" stroke-linecap="round" pathLength="100" stroke-dasharray="100" stroke-dashoffset="0"/>
            <g class="mi-node-top" data-mi-node-top="1">
              <rect x="35" y="20" width="26" height="17" rx="6" fill="#1E3A8A"/>
              <circle cx="48" cy="25.5" r="2.4" fill="#FFFFFF"/>
              <path d="M43 33.2 C43 30.6 45.2 29.3 48 29.3 C50.8 29.3 53 30.6 53 33.2 Z" fill="#93C5FD"/>
            </g>
            <g class="mi-node" data-mi-node="0">
              <rect x="18" y="56" width="16" height="17" rx="5.5" fill="#60A5FA"/>
              <circle cx="26" cy="61.5" r="2.1" fill="#FFFFFF"/>
              <path d="M21.8 68.5 C21.8 66.2 23.6 65 26 65 C28.4 65 30.2 66.2 30.2 68.5 Z" fill="#FFFFFF"/>
            </g>
            <g class="mi-node" data-mi-node="1">
              <rect x="40" y="56" width="16" height="17" rx="5.5" fill="#2563EB"/>
              <circle cx="48" cy="61.5" r="2.1" fill="#FFFFFF"/>
              <path d="M43.8 68.5 C43.8 66.2 45.6 65 48 65 C50.4 65 52.2 66.2 52.2 68.5 Z" fill="#FFFFFF"/>
            </g>
            <circle class="mi-pulse-ring" data-mi-pulse-ring="1" cx="70" cy="64.5" r="10.5" fill="none" stroke="${accentLight}" stroke-width="2" opacity="0"/>
            <g class="mi-node mi-node--gold" data-mi-node="2">
              <rect x="62" y="56" width="16" height="17" rx="5.5" fill="${accent}"/>
              <circle cx="70" cy="61.5" r="2.1" fill="#FFFFFF"/>
              <path d="M65.8 68.5 C65.8 66.2 67.6 65 70 65 C72.4 65 74.2 66.2 74.2 68.5 Z" fill="#FFFFFF"/>
            </g>
            <g clip-path="url(#${p}-card)">
              <rect class="mi-sheen" data-mi-sheen="1" x="-44" y="8" width="24" height="84" transform="rotate(24 48 48)" fill="url(#${p}-sheen)" opacity="0"/>
            </g>
          </g>
        </g>
      </svg>`;

    case 'tax':
      return `<svg${cls} viewBox="0 0 96 96" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <clipPath id="${p}-paper"><path d="M22 19 H74 V75 L67.5 70.5 L61 75 L54.5 70.5 L48 75 L41.5 70.5 L35 75 L28.5 70.5 L22 75 Z"/></clipPath>
          <clipPath id="${p}-numbox"><rect x="44" y="25" width="24" height="16" rx="4.5"/></clipPath>
          ${sheenDef}
        </defs>
        ${shadows}
        <g class="mi-stage" data-mi-stage="1">
          <g class="mi-receipt-slot">
            <rect x="17" y="14" width="62" height="10" rx="5" fill="#1E3A8A"/>
            <rect x="21" y="17.5" width="54" height="3" rx="1.5" fill="#0B1F3A"/>
          </g>
          <g class="mi-receipt" data-mi-receipt="1">
            <path d="M22 19 H74 V75 L67.5 70.5 L61 75 L54.5 70.5 L48 75 L41.5 70.5 L35 75 L28.5 70.5 L22 75 Z" fill="#FFFFFF"/>
            <rect x="27" y="27" width="13" height="4.2" rx="2.1" fill="#1E3A8A"/>
            <rect x="27" y="34" width="10" height="3.2" rx="1.6" fill="#93C5FD"/>
            <rect x="44" y="25" width="24" height="16" rx="4.5" fill="#2563EB"/>
            <path d="M44 29.5 C44 27 46 25 48.5 25 H63.5 C66 25 68 27 68 29.5 V33 H44 Z" fill="#1D4ED8"/>
            <rect x="44" y="32.6" width="24" height="0.8" fill="#1E3A8A" opacity="0.32"/>
            <g clip-path="url(#${p}-numbox)">
              <g class="mi-num" data-mi-num="0" opacity="0"><path d="${TAX_PERSIAN_PATHS[0]}" fill="#FFFFFF"/></g>
              <g class="mi-num" data-mi-num="1" opacity="0"><path d="${TAX_PERSIAN_PATHS[1]}" fill="#FFFFFF"/></g>
              <g class="mi-num" data-mi-num="2" opacity="0"><path d="${TAX_PERSIAN_PATHS[2]}" fill="#FFFFFF"/></g>
              <g class="mi-num" data-mi-num="3" opacity="1"><path d="${TAX_PERSIAN_PATHS[3]}" fill="#FFFFFF"/></g>
            </g>
            <rect class="mi-inv-line" data-mi-inv-line="0" x="27" y="46" width="41" height="4" rx="2" fill="#3B82F6"/>
            <rect class="mi-inv-line" data-mi-inv-line="1" x="39" y="54" width="29" height="4" rx="2" fill="#60A5FA"/>
            <rect class="mi-inv-line" data-mi-inv-line="2" x="43" y="62" width="25" height="4" rx="2" fill="#93C5FD"/>
            <g clip-path="url(#${p}-paper)">
              <rect class="mi-sheen" data-mi-sheen="1" x="-40" y="12" width="24" height="78" transform="rotate(24 48 48)" fill="url(#${p}-sheen)" opacity="0"/>
            </g>
            <g class="mi-tax-seal" data-mi-tax-seal="1">
              <circle cx="31.5" cy="59.5" r="8.2" fill="${accent}"/>
              <circle cx="31.5" cy="59.5" r="6.2" fill="${accentLight}" opacity="0.35"/>
              <path d="M27.44 60.56 L29.84 62.96 A1.08 1.08 0 0 0 31.36 61.44 L28.96 59.04 A1.08 1.08 0 0 0 27.44 60.56 Z M31.42 62.91 L35.82 57.81 A1.08 1.08 0 0 0 34.18 56.39 L29.78 61.49 A1.08 1.08 0 0 0 31.42 62.91 Z" fill="#FFFFFF"/>
            </g>
          </g>
        </g>
      </svg>`;

    case 'archive':
      return `<svg${cls} viewBox="0 0 96 96" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <clipPath id="${p}-front"><rect x="16" y="41" width="64" height="37" rx="12"/></clipPath>
          ${sheenDef}
        </defs>
        ${shadows}
        <g class="mi-stage" data-mi-stage="1">
          <g class="mi-archive" data-mi-archive="1">
            <rect x="16" y="30" width="64" height="46" rx="12" fill="#1E3A8A"/>
            <g class="mi-sheet" data-mi-sheet="0">
              <path d="M23 22 C23 19.8 24.8 18 27 18 H42 C43.5 18 44.8 18.8 45.4 20 L46.6 22 H69 C71.2 22 73 23.8 73 26 V52 H23 Z" fill="#93C5FD"/>
            </g>
            <g class="mi-sheet" data-mi-sheet="1">
              <rect x="22" y="25" width="52" height="32" rx="7" fill="#DBEAFE"/>
              <rect x="28" y="32" width="22" height="3.5" rx="1.75" fill="#60A5FA"/>
            </g>
            <g class="mi-sheet mi-sheet--gold" data-mi-sheet="2">
              <rect x="24" y="31" width="48" height="28" rx="7" fill="#FFFFFF"/>
              <rect x="49" y="27" width="19" height="8" rx="4" fill="${accent}"/>
              <rect x="30" y="38" width="24" height="4" rx="2" fill="#2563EB"/>
              <rect x="30" y="45" width="32" height="3.2" rx="1.6" fill="#93C5FD"/>
            </g>
            <g class="mi-drawer" data-mi-drawer="1">
              <path d="M16 47 C16 43.7 18.7 41 22 41 H74 C77.3 41 80 43.7 80 47 V66 C80 72.6 74.6 78 68 78 H28 C21.4 78 16 72.6 16 66 Z" fill="#2563EB"/>
              <path d="M16 47 C16 43.7 18.7 41 22 41 H74 C77.3 41 80 43.7 80 47 V50 H16 Z" fill="#60A5FA" opacity="0.9"/>
              <rect x="37" y="55" width="22" height="6.5" rx="3.25" fill="#FFFFFF"/>
              <g clip-path="url(#${p}-front)">
                <rect class="mi-sheen" data-mi-sheen="1" x="-42" y="28" width="24" height="68" transform="rotate(24 48 58)" fill="url(#${p}-sheen)" opacity="0"/>
              </g>
            </g>
          </g>
        </g>
      </svg>`;

    case 'messenger':
    default:
      return `<svg${cls} viewBox="0 0 96 96" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <clipPath id="${p}-mainbubble"><rect x="16" y="19" width="64" height="41" rx="14"/></clipPath>
          ${sheenDef}
        </defs>
        ${shadows}
        <g class="mi-stage" data-mi-stage="1">
          <g class="mi-bubble-main" data-mi-bubble-main="1">
            <rect x="16" y="19" width="64" height="41" rx="14" fill="#2563EB"/>
            <path d="M62 59 L71 71 L53 59 Z" fill="#2563EB"/>
            <path d="M16 32 C16 24.8 21.8 19 29 19 H67 C74.2 19 80 24.8 80 32 V33 H16 Z" fill="#60A5FA" opacity="0.45"/>
            <circle class="mi-dot" data-mi-dot="0" cx="37" cy="39.5" r="3.8" fill="#FFFFFF"/>
            <circle class="mi-dot" data-mi-dot="1" cx="48" cy="39.5" r="3.8" fill="#FFFFFF"/>
            <circle class="mi-dot" data-mi-dot="2" cx="59" cy="39.5" r="3.8" fill="#FFFFFF"/>
            <g clip-path="url(#${p}-mainbubble)">
              <rect class="mi-sheen" data-mi-sheen="1" x="-42" y="12" width="24" height="64" transform="rotate(24 48 40)" fill="url(#${p}-sheen)" opacity="0"/>
            </g>
          </g>
          <g class="mi-bubble-reply" data-mi-bubble-reply="1">
            <rect x="12" y="48" width="42" height="27" rx="10" fill="#0B1F3A" opacity="0.18"/>
            <rect x="12" y="46" width="40" height="26" rx="10" fill="${accent}"/>
            <path d="M24 71 L18 79 L29 71 Z" fill="${accent}"/>
            <rect x="19" y="54" width="22" height="3.6" rx="1.8" fill="#FFFFFF"/>
            <rect x="19" y="61" width="14" height="3.6" rx="1.8" fill="#FEF3C7"/>
          </g>
        </g>
      </svg>`;
  }
}

export function getRestIconMarkup(name, options) {
  return buildIconSvgMarkup(name, { svgClass: 'im-rest-svg', ...options });
}

/* ------------------ سازندهٔ Timeline واحد هر آیکون (GSAP) ------------------ */
function addSheen(tl, sheenEl, at, dur = 0.6) {
  if (!sheenEl) return;
  tl.fromTo(sheenEl,
    { x: -42, opacity: 0 },
    { x: 96, opacity: 0.92, duration: dur, ease: 'power1.inOut', immediateRender: false },
    at
  ).to(sheenEl, { opacity: 0, duration: 0.14 }, at + dur - 0.1);
}

const TIMELINE_BUILDERS = {
  automation(gsap, root, cfg) {
    const s = cfg.cycleDurationSec / 1.5;
    const tl = gsap.timeline({ paused: true });
    const env = root.querySelector('[data-mi-env]');
    const letter = root.querySelector('[data-mi-letter]');
    const fold = root.querySelector('[data-mi-fold]');
    const flap = root.querySelector('[data-mi-flap]');
    const seal = root.querySelector('[data-mi-seal]');
    const sheen = root.querySelector('[data-mi-sheen]');

    if (env) gsap.set(env, { svgOrigin: '48 58' });
    if (letter) gsap.set(letter, { svgOrigin: '48 48' });
    if (fold) gsap.set(fold, { svgOrigin: '48 14' });
    if (flap) gsap.set(flap, { svgOrigin: '48 39' });
    if (seal) gsap.set(seal, { svgOrigin: '60 35' });

    if (env) {
      tl.to(env, { scaleY: 0.95, scaleX: 1.04, duration: 0.14 * s, ease: 'power2.inOut' }, 0)
        .to(env, { scaleY: 1.03, scaleX: 0.98, duration: 0.16 * s, ease: 'power2.out' }, 0.14 * s)
        .to(env, { scaleY: 1, scaleX: 1, duration: 0.18 * s, ease: 'power2.out' }, 0.30 * s);
    }
    if (flap) {
      tl.to(flap, { scaleY: 0.55, duration: 0.22 * s, ease: 'power2.inOut' }, 0.06 * s)
        .to(flap, { scaleY: 1, duration: 0.30 * s, ease: 'power2.inOut' }, 1.08 * s);
    }
    if (letter) {
      tl.to(letter, { y: -8, scaleY: 1.04, duration: 0.38 * s, ease: 'power2.out' }, 0.16 * s)
        .to(letter, { y: 0, scaleY: 1, duration: 0.34 * s, ease: 'power2.inOut' }, 1.04 * s);
    }
    if (fold) {
      tl.to(fold, { scaleY: 1.18, duration: 0.26 * s, ease: 'power2.out' }, 0.24 * s)
        .to(fold, { scaleY: 1, duration: 0.28 * s, ease: 'power2.inOut' }, 1.04 * s);
    }
    addSheen(tl, sheen, 0.30 * s, 0.54 * s);
    if (seal) {
      tl.to(seal, { scale: 0.72, opacity: 0.45, duration: 0.15 * s, ease: 'power2.in' }, 0.46 * s)
        .to(seal, { scale: 1.24, opacity: 1, duration: 0.22 * s, ease: 'back.out(2.2)' }, 0.61 * s)
        .to(seal, { scale: 0.96, duration: 0.12 * s, ease: 'power1.out' }, 0.83 * s)
        .to(seal, { scale: 1, duration: 0.16 * s, ease: 'power2.out' }, 0.95 * s);
    }
    return tl;
  },

  workorder(gsap, root, cfg) {
    const s = cfg.cycleDurationSec / 1.5;
    const tl = gsap.timeline({ paused: true });
    const board = root.querySelector('[data-mi-board]');
    const checkOrigins = ['34.6 35.6', '34.6 50.6', '34.6 65.6'];
    const lineOrigins = ['55 35.5', '53 50.5', '54.5 65.5'];
    const checks = [0, 1, 2].map((i) => root.querySelector(`[data-mi-check="${i}"]`));
    const lines = [0, 1, 2].map((i) => root.querySelector(`[data-mi-line="${i}"]`));
    const sheen = root.querySelector('[data-mi-sheen]');

    if (board) gsap.set(board, { svgOrigin: '48 48' });
    checks.forEach((c, i) => { if (c) gsap.set(c, { svgOrigin: checkOrigins[i] }); });
    lines.forEach((l, i) => { if (l) gsap.set(l, { svgOrigin: lineOrigins[i] }); });

    if (board) {
      tl.to(board, { rotation: -2.4, scaleY: 0.96, scaleX: 1.03, duration: 0.14 * s, ease: 'power2.inOut' }, 0)
        .to(board, { rotation: 0, scaleY: 1, scaleX: 1, duration: 0.24 * s, ease: 'power2.out' }, 0.14 * s);
    }

    checks.forEach((chk, i) => {
      if (!chk) return;
      const startAt = (0.16 + i * 0.24) * s;
      tl.to(chk, { strokeDashoffset: 100, duration: 0.10 * s, ease: 'power1.in' }, 0.02 * s)
        .to(chk, { strokeDashoffset: 0, duration: 0.26 * s, ease: 'power2.out' }, startAt);
      if (i === 2) {
        tl.to(chk, { scale: 1.18, duration: 0.12 * s, ease: 'power2.out' }, startAt + 0.18 * s)
          .to(chk, { scale: 1, duration: 0.18 * s, ease: 'power2.out' }, startAt + 0.30 * s);
      }
    });

    lines.forEach((ln, i) => {
      if (!ln) return;
      const startAt = (0.18 + i * 0.24) * s;
      tl.to(ln, { x: 3.5, duration: 0.18 * s, ease: 'power2.out' }, startAt)
        .to(ln, { x: 0, duration: 0.28 * s, ease: 'power2.inOut' }, 1.10 * s);
    });

    addSheen(tl, sheen, 0.54 * s, 0.56 * s);
    return tl;
  },

  pos(gsap, root, cfg) {
    const s = cfg.cycleDurationSec / 1.5;
    const tl = gsap.timeline({ paused: true });
    const cart = root.querySelector('[data-mi-cart]');
    const parcel = root.querySelector('[data-mi-parcel]');
    const wheels = [0, 1].map((i) => root.querySelector(`[data-mi-wheel="${i}"]`));
    const sheen = root.querySelector('[data-mi-sheen]');

    if (cart) gsap.set(cart, { svgOrigin: '48 62' });
    if (parcel) gsap.set(parcel, { svgOrigin: '53.5 30' });
    if (wheels[0]) gsap.set(wheels[0], { svgOrigin: '37.5 71' });
    if (wheels[1]) gsap.set(wheels[1], { svgOrigin: '62.5 71' });

    if (cart) {
      tl.to(cart, { x: -3.5, rotation: -3.2, scaleX: 1.03, scaleY: 0.96, duration: 0.24 * s, ease: 'power2.out' }, 0)
        .to(cart, { y: 2.5, scaleY: 0.94, scaleX: 1.03, rotation: 1.4, duration: 0.16 * s, ease: 'power2.in' }, 0.54 * s)
        .to(cart, { x: 0, y: 0, rotation: 0, scaleX: 1, scaleY: 1, duration: 0.42 * s, ease: 'power2.out' }, 0.72 * s);
    }

    wheels.forEach((w) => {
      if (w) {
        tl.to(w, { rotation: -360, duration: 1.16 * s, ease: 'power2.inOut' }, 0.04 * s);
      }
    });

    if (parcel) {
      tl.to(parcel, { y: -12, scale: 0.90, opacity: 0.42, duration: 0.22 * s, ease: 'power2.in' }, 0.05 * s)
        .to(parcel, { y: 3, scaleY: 0.86, scaleX: 1.10, opacity: 1, duration: 0.26 * s, ease: 'power2.in' }, 0.30 * s)
        .to(parcel, { y: -2, scaleY: 1.05, scaleX: 0.97, duration: 0.18 * s, ease: 'power2.out' }, 0.56 * s)
        .to(parcel, { y: 0, scaleY: 1, scaleX: 1, duration: 0.24 * s, ease: 'power2.out' }, 0.76 * s);
    }

    addSheen(tl, sheen, 0.34 * s, 0.56 * s);
    return tl;
  },

  'erp-hr'(gsap, root, cfg) {
    const s = cfg.cycleDurationSec / 1.5;
    const tl = gsap.timeline({ paused: true });
    const org = root.querySelector('[data-mi-org]');
    const topNode = root.querySelector('[data-mi-node-top]');
    const wires = [0, 1, 2].map((i) => root.querySelector(`[data-mi-wire="${i}"]`));
    const nodes = [0, 1, 2].map((i) => root.querySelector(`[data-mi-node="${i}"]`));
    const ring = root.querySelector('[data-mi-pulse-ring]');
    const sheen = root.querySelector('[data-mi-sheen]');

    if (org) gsap.set(org, { svgOrigin: '48 48' });
    if (topNode) gsap.set(topNode, { svgOrigin: '48 28.5' });
    if (nodes[0]) gsap.set(nodes[0], { svgOrigin: '26 64.5' });
    if (nodes[1]) gsap.set(nodes[1], { svgOrigin: '48 64.5' });
    if (nodes[2]) gsap.set(nodes[2], { svgOrigin: '70 64.5' });
    if (ring) gsap.set(ring, { svgOrigin: '70 64.5' });

    if (org) {
      tl.to(org, { scaleY: 0.96, scaleX: 1.03, duration: 0.14 * s, ease: 'power2.inOut' }, 0)
        .to(org, { scaleY: 1, scaleX: 1, duration: 0.22 * s, ease: 'power2.out' }, 0.14 * s);
    }
    if (topNode) {
      tl.to(topNode, { scale: 1.12, duration: 0.16 * s, ease: 'power2.out' }, 0.06 * s)
        .to(topNode, { scale: 1, duration: 0.20 * s, ease: 'power2.inOut' }, 0.22 * s);
    }

    wires.forEach((el, idx) => {
      if (!el) return;
      tl.to(el, { strokeDashoffset: 100, duration: 0.10 * s, ease: 'power1.in' }, 0.02 * s)
        .to(el, { strokeDashoffset: 0, duration: (idx === 0 ? 0.22 : 0.34) * s, ease: 'power2.out' }, (idx === 0 ? 0.18 : 0.30) * s);
    });

    nodes.forEach((n, i) => {
      if (!n) return;
      const startAt = (0.44 + i * 0.12) * s;
      tl.to(n, { scale: 0.48, opacity: 0, duration: 0.12 * s, ease: 'power2.in' }, 0.03 * s)
        .to(n, { scale: 1.12, opacity: 1, duration: 0.22 * s, ease: 'back.out(2)' }, startAt)
        .to(n, { scale: 1, duration: 0.16 * s, ease: 'power2.out' }, startAt + 0.22 * s);
    });

    if (nodes[2] && ring) {
      tl.to(nodes[2], { scale: 1.16, duration: 0.16 * s, ease: 'power2.out' }, 0.94 * s)
        .to(nodes[2], { scale: 1, duration: 0.24 * s, ease: 'power2.inOut' }, 1.10 * s)
        .fromTo(ring, { scale: 0.78, opacity: 0.85 }, { scale: 1.46, opacity: 0, duration: 0.42 * s, ease: 'power2.out', immediateRender: false }, 0.94 * s);
    }

    addSheen(tl, sheen, 0.28 * s, 0.60 * s);
    return tl;
  },

  tax(gsap, root, cfg) {
    const s = cfg.cycleDurationSec / 1.5;
    const tl = gsap.timeline({ paused: true });
    const receipt = root.querySelector('[data-mi-receipt]');
    const lines = [0, 1, 2].map((i) => root.querySelector(`[data-mi-inv-line="${i}"]`));
    const nums = [0, 1, 2, 3].map((i) => root.querySelector(`[data-mi-num="${i}"]`));
    const seal = root.querySelector('[data-mi-tax-seal]');
    const sheen = root.querySelector('[data-mi-sheen]');

    if (receipt) gsap.set(receipt, { svgOrigin: '48 19' });
    lines.forEach((l, i) => { if (l) gsap.set(l, { svgOrigin: `68 ${48 + i * 8}` }); });
    nums.forEach((n) => { if (n) gsap.set(n, { svgOrigin: '56 33' }); });
    if (seal) gsap.set(seal, { svgOrigin: '31.5 59.5' });

    if (receipt) {
      tl.to(receipt, { y: -5, scaleY: 0.95, duration: 0.15 * s, ease: 'power2.inOut' }, 0)
        .to(receipt, { y: 2, scaleY: 1.03, duration: 0.22 * s, ease: 'power2.out' }, 0.15 * s)
        .to(receipt, { y: 0, scaleY: 1, duration: 0.22 * s, ease: 'power2.out' }, 0.37 * s);
    }

    lines.forEach((ln, idx) => {
      if (!ln) return;
      tl.to(ln, { scaleX: 0, duration: 0.10 * s, ease: 'power1.in' }, 0.02 * s)
        .to(ln, { scaleX: 1, duration: 0.24 * s, ease: 'power2.out' }, (0.18 + idx * 0.14) * s);
    });

    // ورق‌خوردن سریع عددهای فارسی برداری: ۳۱ -> ۱ -> ۱۹ -> ۲۸ -> ۳۱ (الهام از کارت آبی متریال)
    if (nums[3]) {
      tl.to(nums[3], { y: -8, opacity: 0, scaleY: 0.42, duration: 0.12 * s, ease: 'power2.in' }, 0.08 * s);
    }
    [0, 1, 2].forEach((idx, step) => {
      const el = nums[idx];
      if (!el) return;
      const t = (0.18 + step * 0.22) * s;
      tl.fromTo(el,
        { y: 9, opacity: 0, scaleY: 0.42 },
        { y: 0, opacity: 1, scaleY: 1.04, duration: 0.11 * s, ease: 'power2.out', immediateRender: false },
        t
      ).to(el, { y: -9, opacity: 0, scaleY: 0.42, duration: 0.11 * s, ease: 'power2.in' }, t + 0.11 * s);
    });
    if (nums[3]) {
      tl.fromTo(nums[3],
        { y: 10, opacity: 0, scaleY: 0.45 },
        { y: 0, opacity: 1, scaleY: 1.06, duration: 0.16 * s, ease: 'back.out(1.8)', immediateRender: false },
        0.84 * s
      ).to(nums[3], { scaleY: 1, duration: 0.14 * s, ease: 'power2.out' }, 1.00 * s);
    }

    if (seal) {
      tl.to(seal, { scale: 0.55, opacity: 0.38, duration: 0.15 * s, ease: 'power2.in' }, 0.66 * s)
        .to(seal, { scale: 1.24, opacity: 1, duration: 0.20 * s, ease: 'back.out(2.2)' }, 0.86 * s)
        .to(seal, { scale: 1, duration: 0.22 * s, ease: 'power2.out' }, 1.06 * s);
    }

    addSheen(tl, sheen, 0.36 * s, 0.58 * s);
    return tl;
  },

  archive(gsap, root, cfg) {
    const s = cfg.cycleDurationSec / 1.5;
    const tl = gsap.timeline({ paused: true });
    const archive = root.querySelector('[data-mi-archive]');
    const drawer = root.querySelector('[data-mi-drawer]');
    const s0 = root.querySelector('[data-mi-sheet="0"]');
    const s1 = root.querySelector('[data-mi-sheet="1"]');
    const s2 = root.querySelector('[data-mi-sheet="2"]');
    const sheen = root.querySelector('[data-mi-sheen]');

    if (archive) gsap.set(archive, { svgOrigin: '48 54' });
    if (drawer) gsap.set(drawer, { svgOrigin: '48 60' });
    [s0, s1, s2].forEach((sh) => { if (sh) gsap.set(sh, { svgOrigin: '48 45' }); });

    if (archive) {
      tl.to(archive, { scaleY: 0.96, scaleX: 1.03, duration: 0.16 * s, ease: 'power2.inOut' }, 0)
        .to(archive, { scaleY: 1, scaleX: 1, duration: 0.24 * s, ease: 'power2.out' }, 0.16 * s);
    }
    if (drawer) {
      tl.to(drawer, { y: 6, scaleY: 0.94, scaleX: 1.03, duration: 0.26 * s, ease: 'power2.out' }, 0.08 * s)
        .to(drawer, { y: 0, scaleY: 1, scaleX: 1, duration: 0.34 * s, ease: 'power2.inOut' }, 1.08 * s);
    }

    if (s0) {
      tl.to(s0, { y: -7, scaleY: 0.84, rotation: -3, duration: 0.22 * s, ease: 'power2.inOut' }, 0.24 * s)
        .to(s0, { y: 0, scaleY: 1, rotation: 0, duration: 0.30 * s, ease: 'power2.out' }, 0.48 * s);
    }
    if (s1) {
      tl.to(s1, { y: -9, scaleY: 0.80, rotation: 3, duration: 0.24 * s, ease: 'power2.inOut' }, 0.42 * s)
        .to(s1, { y: 0, scaleY: 1, rotation: 0, duration: 0.32 * s, ease: 'power2.out' }, 0.68 * s);
    }
    if (s2) {
      tl.to(s2, { y: -11, scale: 1.06, duration: 0.30 * s, ease: 'back.out(1.6)' }, 0.66 * s)
        .to(s2, { y: 0, scale: 1, duration: 0.36 * s, ease: 'power2.inOut' }, 1.04 * s);
    }

    addSheen(tl, sheen, 0.38 * s, 0.56 * s);
    return tl;
  },

  messenger(gsap, root, cfg) {
    const s = cfg.cycleDurationSec / 1.5;
    const tl = gsap.timeline({ paused: true });
    const mainB = root.querySelector('[data-mi-bubble-main]');
    const replyB = root.querySelector('[data-mi-bubble-reply]');
    const dots = [0, 1, 2].map((i) => root.querySelector(`[data-mi-dot="${i}"]`));
    const sheen = root.querySelector('[data-mi-sheen]');

    if (mainB) gsap.set(mainB, { svgOrigin: '48 40' });
    if (replyB) gsap.set(replyB, { svgOrigin: '32 59' });
    dots.forEach((d, idx) => { if (d) gsap.set(d, { svgOrigin: `${37 + idx * 11} 39.5` }); });

    if (mainB) {
      tl.to(mainB, { scaleX: 1.06, scaleY: 0.94, duration: 0.14 * s, ease: 'power2.inOut' }, 0)
        .to(mainB, { scaleX: 0.98, scaleY: 1.04, duration: 0.16 * s, ease: 'power2.out' }, 0.14 * s)
        .to(mainB, { scaleX: 1, scaleY: 1, duration: 0.22 * s, ease: 'power2.out' }, 0.30 * s);
    }
    if (replyB) {
      tl.to(replyB, { scale: 0.72, y: 5, opacity: 0.38, duration: 0.18 * s, ease: 'power2.in' }, 0.06 * s)
        .to(replyB, { scale: 1.12, y: -2, opacity: 1, duration: 0.26 * s, ease: 'back.out(2)' }, 0.76 * s)
        .to(replyB, { scale: 1, y: 0, duration: 0.24 * s, ease: 'power2.out' }, 1.02 * s);
    }

    dots.forEach((dotEl, idx) => {
      if (!dotEl) return;
      const t = (0.26 + idx * 0.13) * s;
      tl.to(dotEl, { y: -5.5, scale: 1.22, duration: 0.16 * s, ease: 'power2.out' }, t)
        .to(dotEl, { y: 0, scale: 1, duration: 0.20 * s, ease: 'power2.inOut' }, t + 0.16 * s);
    });

    addSheen(tl, sheen, 0.36 * s, 0.54 * s);
    return tl;
  }
};

function getSharedObserver() {
  if (sharedObserver || typeof IntersectionObserver !== 'function') return sharedObserver;
  sharedObserver = new IntersectionObserver((entries) => {
    for (const entry of entries) {
      const id = Number(entry.target?.dataset?.miId);
      const rec = registry.get(id);
      if (!rec || rec.disposed) continue;

      if (entry.isIntersecting) {
        if (rec.touchMode && !rec.playedOnScroll && !prefersReducedMotion()) {
          rec.playedOnScroll = true;
          playOnceInternal(rec);
        }
      } else {
        if (rec.isHovering || rec.isLooping) {
          stopInternal(rec);
        }
      }
    }
  }, { threshold: 0.35 });
  return sharedObserver;
}

function setHoverVisuals(rec, active) {
  if (!rec.gsap || !rec.svg) return;
  const stage = rec.svg.querySelector('[data-mi-stage]');
  const shadow = rec.svg.querySelector('[data-mi-shadow]');
  if (rec.scaleTween) { try { rec.scaleTween.kill(); } catch { } }
  if (rec.shadowTween) { try { rec.shadowTween.kill(); } catch { } }

  if (active) {
    if (stage) {
      rec.gsap.set(stage, { svgOrigin: '48 48' });
      rec.scaleTween = rec.gsap.to(stage, { scale: rec.cfg.hoverScale, duration: 0.22, ease: 'power2.out' });
    }
    if (shadow) {
      rec.gsap.set(shadow, { svgOrigin: '48 84' });
      rec.shadowTween = rec.gsap.to(shadow, { scaleX: 1.14, scaleY: 1.18, opacity: 0.16, duration: 0.24, ease: 'power2.out' });
    }
  } else {
    if (stage) {
      rec.scaleTween = rec.gsap.to(stage, { scale: 1, duration: rec.cfg.returnDurationSec, ease: 'power2.out' });
    }
    if (shadow) {
      rec.shadowTween = rec.gsap.to(shadow, { scaleX: 1, scaleY: 1, opacity: 0.22, duration: rec.cfg.returnDurationSec, ease: 'power2.out' });
    }
  }
}

function playLoopInternal(rec) {
  if (!rec || rec.disposed || !rec.tl || prefersReducedMotion()) return;
  rec.isLooping = true;
  if (rec.returnTween) { try { rec.returnTween.kill(); } catch { } rec.returnTween = null; }
  if (rec.pauseCall) { try { rec.pauseCall.kill(); } catch { } rec.pauseCall = null; }
  setHoverVisuals(rec, true);

  if (rec.tl.progress() >= 0.99) {
    rec.tl.play(0);
  } else {
    rec.tl.play();
  }
}

function playOnceInternal(rec) {
  if (!rec || rec.disposed || !rec.tl || prefersReducedMotion()) return;
  rec.isLooping = false;
  if (rec.returnTween) { try { rec.returnTween.kill(); } catch { } rec.returnTween = null; }
  if (rec.pauseCall) { try { rec.pauseCall.kill(); } catch { } rec.pauseCall = null; }
  setHoverVisuals(rec, true);
  rec.tl.play(0);
}

function stopInternal(rec) {
  if (!rec || rec.disposed || !rec.tl || !rec.gsap) return;
  rec.isLooping = false;
  rec.isHovering = false;
  if (rec.pauseCall) { try { rec.pauseCall.kill(); } catch { } rec.pauseCall = null; }
  if (rec.returnTween) { try { rec.returnTween.kill(); } catch { } rec.returnTween = null; }

  rec.tl.pause();
  setHoverVisuals(rec, false);

  if (rec.tl.progress() > 0.001) {
    rec.returnTween = rec.gsap.to(rec.tl, {
      progress: 0,
      duration: rec.cfg.returnDurationSec,
      ease: 'power2.out',
      onComplete: () => {
        rec.returnTween = null;
      }
    });
  }
}

/* --------------------- رابط عمومی برای فراخوانی از C# --------------------- */
export async function registerIcon(elementRef, name, options) {
  if (!elementRef) return 0;
  const id = iconRegistryId++;
  const iconName = normalizeIconName(name);
  const rec = {
    id,
    name: iconName,
    el: elementRef,
    svg: null,
    gsap: null,
    tl: null,
    cfg: { ...DEFAULT_MODULE_ICON_CONFIG, ...(options || {}) },
    isLooping: false,
    isHovering: false,
    playedOnScroll: false,
    touchMode: isTouchDevice(),
    returnTween: null,
    pauseCall: null,
    scaleTween: null,
    shadowTween: null,
    disposed: false,
    cleanupFns: []
  };
  registry.set(id, rec);

  const [cfg, gsap] = await Promise.all([loadConfigOnce(), loadGsapOnce()]);
  if (rec.disposed) return id;

  rec.cfg = { ...cfg, ...(options || {}) };
  rec.gsap = gsap;
  rec.svg = elementRef.querySelector('svg') || elementRef;
  elementRef.dataset.miId = String(id);
  elementRef.dataset.miTrigger = rec.cfg.triggerOn || 'icon';

  if (!gsap || !rec.svg) return id;

  const builder = TIMELINE_BUILDERS[iconName] || TIMELINE_BUILDERS.automation;
  const tl = builder(gsap, rec.svg, rec.cfg);
  tl.eventCallback('onComplete', () => {
    if (rec.disposed) return;
    if (rec.isLooping && !prefersReducedMotion()) {
      rec.pauseCall = gsap.delayedCall(rec.cfg.loopPauseSec, () => {
        rec.pauseCall = null;
        if (rec.isLooping && !rec.disposed) {
          rec.tl.restart();
        }
      });
    } else {
      setHoverVisuals(rec, false);
      if (rec.tl.progress() > 0.001) {
        rec.returnTween = gsap.to(rec.tl, {
          progress: 0,
          duration: rec.cfg.returnDurationSec,
          ease: 'power2.out',
          onComplete: () => { rec.returnTween = null; }
        });
      }
    }
  });
  rec.tl = tl;

  const cardSelector = '.module-card, .cat-item, .cat-card, .cat-tile, .cat-icon-opt, .mod-card, .prod-card, .sw-card, .cart-line, .admin-cat-card, .cat-preview';
  const iconBoxSelector = '.module-card__icon, .cat-tile__icon, .cat-item__icon, .cat-card__icon, .prod-card__icon, .sw-card__icon, .mod-card__icon, .cat-icon-opt__glyph, .cat-preview__box';
  const hoverTarget = rec.cfg.triggerOn === 'card'
    ? (elementRef.closest(cardSelector) || elementRef.closest(iconBoxSelector) || elementRef)
    : (elementRef.closest('.cat-icon-opt, .cat-preview, .cat-item, .cat-card') || elementRef.closest(iconBoxSelector) || elementRef);
  const focusTarget = elementRef.closest(`${cardSelector}, button, a`) || elementRef;

  const onPointerEnter = (ev) => {
    if (rec.disposed || prefersReducedMotion()) return;
    if (ev && ev.pointerType === 'touch') return;
    rec.isHovering = true;
    playLoopInternal(rec);
  };
  const onPointerLeave = (ev) => {
    if (rec.disposed) return;
    if (ev && ev.pointerType === 'touch') return;
    stopInternal(rec);
  };
  const onPointerDown = (ev) => {
    if (rec.disposed || prefersReducedMotion()) return;
    if ((ev && ev.pointerType === 'touch') || rec.touchMode) {
      playOnceInternal(rec);
    }
  };
  const onFocusIn = () => {
    if (rec.disposed || prefersReducedMotion()) return;
    let keyboardFocused = false;
    try { keyboardFocused = !!(focusTarget.matches && focusTarget.matches(':focus-visible')); } catch { }
    if (!keyboardFocused && !lastInputKeyboard) return;
    rec.isHovering = true;
    playLoopInternal(rec);
  };
  const onFocusOut = (ev) => {
    if (rec.disposed) return;
    if (ev && ev.relatedTarget && focusTarget.contains && focusTarget.contains(ev.relatedTarget)) return;
    stopInternal(rec);
  };

  hoverTarget.addEventListener('pointerenter', onPointerEnter);
  hoverTarget.addEventListener('pointerleave', onPointerLeave);
  hoverTarget.addEventListener('pointercancel', onPointerLeave);
  hoverTarget.addEventListener('pointerdown', onPointerDown, { passive: true });
  focusTarget.addEventListener('focusin', onFocusIn);
  focusTarget.addEventListener('focusout', onFocusOut);

  rec.cleanupFns.push(() => {
    hoverTarget.removeEventListener('pointerenter', onPointerEnter);
    hoverTarget.removeEventListener('pointerleave', onPointerLeave);
    hoverTarget.removeEventListener('pointercancel', onPointerLeave);
    hoverTarget.removeEventListener('pointerdown', onPointerDown);
    focusTarget.removeEventListener('focusin', onFocusIn);
    focusTarget.removeEventListener('focusout', onFocusOut);
  });

  const obs = getSharedObserver();
  if (obs) {
    obs.observe(elementRef);
    rec.cleanupFns.push(() => {
      try { obs.unobserve(elementRef); } catch { }
    });
  }

  try {
    if (!rec.touchMode && !prefersReducedMotion() && hoverTarget.matches && hoverTarget.matches(':hover')) {
      rec.isHovering = true;
      playLoopInternal(rec);
    }
  } catch { }

  return id;
}

export function play(id) {
  const rec = registry.get(Number(id));
  if (rec && !rec.disposed) {
    playLoopInternal(rec);
  }
}

export function stop(id) {
  const rec = registry.get(Number(id));
  if (rec && !rec.disposed) {
    stopInternal(rec);
  }
}

export function disposeIcon(id) {
  const numId = Number(id);
  const rec = registry.get(numId);
  if (!rec) return;
  rec.disposed = true;
  rec.isLooping = false;
  rec.isHovering = false;
  if (rec.pauseCall) { try { rec.pauseCall.kill(); } catch { } rec.pauseCall = null; }
  if (rec.returnTween) { try { rec.returnTween.kill(); } catch { } rec.returnTween = null; }
  if (rec.scaleTween) { try { rec.scaleTween.kill(); } catch { } rec.scaleTween = null; }
  if (rec.shadowTween) { try { rec.shadowTween.kill(); } catch { } rec.shadowTween = null; }
  if (rec.tl) { try { rec.tl.kill(); } catch { } rec.tl = null; }
  rec.cleanupFns.forEach((fn) => { try { fn(); } catch { } });
  rec.cleanupFns = [];
  registry.delete(numId);
}

export function disposeAll() {
  for (const id of Array.from(registry.keys())) {
    disposeIcon(id);
  }
}
