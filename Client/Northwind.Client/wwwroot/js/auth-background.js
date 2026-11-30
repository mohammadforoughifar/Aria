/* ============================================================================
   auth-background.js — پس‌زمینه موشن کره زمین هولوگرامی (صفحات احراز هویت)
   ----------------------------------------------------------------------------
   - مسیر A (پیش‌فرض): Three.js محلی (فقط روی صفحات احراز هویت بارگذاری می‌شود)
     · کره‌ی نقطه‌ای با توزیع فیبوناچی روی ماسک خشکی Natural Earth
     · روشنایی لبه سواحل + چشمک ملایم شهرها + گره‌های اصلی ایران با تپش طلایی
     · کمان‌های بزرگ‌دایره‌ای با سر درخشان و دم محو
     · هاله اتمسفر فرنل، چرخش آرام سینمایی (۹۰–۱۲۰ ثانیه)، پارالاکس ظریف ماوس
   - مسیر B (پشتیبان خودکار / ویدیویی): mode = "webgl" | "video" | "static"
     · افت خودکار روی نبود WebGL، saveData یا سخت‌افزار ضعیف به پوستر باکیفیت + CSS
   - کنترل کامل عملکرد: سقف DPR، سقف ۳۰fps در موبایل، کاهش کیفیت خودکار،
     توقف در تب پنهان، کاهش حرکت هنگام تایپ، reduced-motion تک‌فریم، dispose کامل
   ============================================================================ */

const DEG2RAD = Math.PI / 180;
const RAD2DEG = 180 / Math.PI;
const GOLDEN_ANGLE = Math.PI * (3 - Math.sqrt(5));

const DEFAULT_CFG = {
  mode: 'webgl',
  landMaskPath: 'media/earth-land-mask.png',
  posterPath: 'media/auth-bg-poster.jpg',
  videoWebmPath: 'media/auth-bg.webm',
  videoMp4Path: 'media/auth-bg.mp4',
  rotationPeriodSec: 105,
  typingSlowFactor: 0.45,
  initialCenterLat: 22,
  initialCenterLon: 40,
  axialTiltDeg: 22,
  composition: {
    desktop: { offsetX: -0.44, offsetY: 0.08, globeScale: 1.28 },
    mobile: { offsetX: -0.28, offsetY: 0.24, globeScale: 1.52 }
  },
  parallax: { enabled: true, maxPx: 5 },
  colors: {
    bgTop: '#040B1A',
    bgMid: '#061024',
    bgBottom: '#091735',
    globeCore: '#050E22',
    landDot: '#1E40AF',
    landCoastDot: '#38BDF8',
    cityDot: '#7DD3FC',
    gridLine: '#1E3A8A',
    atmosphere: '#38BDF8',
    arcTail: '#2563EB',
    arcHead: '#BAE6FD',
    goldAccent: '#F59E0B',
    goldGlow: '#FDE68A'
  },
  dots: {
    desktopCount: 12000,
    mobileCount: 6000,
    cityCountDesktop: 380,
    cityCountMobile: 180,
    dotSizeDesktop: 3.0,
    dotSizeMobile: 2.6
  },
  arcs: {
    desktopMaxActive: 8,
    mobileMaxActive: 4,
    goldRatio: 0.14,
    minDurationSec: 2.8,
    maxDurationSec: 4.6,
    trailLength: 0.44,
    widthPxDesktop: 2.4,
    widthPxMobile: 2.0,
    hubBias: 0.72
  },
  performance: {
    maxDprDesktop: 1.5,
    maxDprMobile: 1.0,
    mobileMaxFps: 30,
    mobileBreakpoint: 768,
    minAvgFpsThreshold: 24,
    downgradeSampleWindowMs: 3200
  },
  hubNodes: [
    { id: 'tehran', lat: 35.6892, lon: 51.3890, primary: true, weight: 1.0 },
    { id: 'isfahan', lat: 32.6546, lon: 51.6680, primary: true, weight: 0.85 },
    { id: 'mashhad', lat: 36.2605, lon: 59.6168, primary: true, weight: 0.85 },
    { id: 'shiraz', lat: 29.5918, lon: 52.5837, primary: true, weight: 0.8 },
    { id: 'tabriz', lat: 38.0962, lon: 46.2738, primary: true, weight: 0.8 },
    { id: 'istanbul', lat: 41.0082, lon: 28.9784, primary: false, weight: 0.55 },
    { id: 'dubai', lat: 25.2631, lon: 55.2972, primary: false, weight: 0.55 },
    { id: 'cairo', lat: 30.0444, lon: 31.2357, primary: false, weight: 0.45 },
    { id: 'london', lat: 51.5074, lon: -0.1278, primary: false, weight: 0.5 },
    { id: 'frankfurt', lat: 50.1109, lon: 8.6821, primary: false, weight: 0.5 },
    { id: 'moscow', lat: 55.7558, lon: 37.6173, primary: false, weight: 0.45 },
    { id: 'delhi', lat: 28.6139, lon: 77.2090, primary: false, weight: 0.5 },
    { id: 'singapore', lat: 1.3521, lon: 103.8198, primary: false, weight: 0.5 },
    { id: 'tokyo', lat: 35.6762, lon: 139.6503, primary: false, weight: 0.45 },
    { id: 'beijing', lat: 39.9042, lon: 116.4074, primary: false, weight: 0.45 },
    { id: 'newyork', lat: 40.7128, lon: -74.0060, primary: false, weight: 0.45 },
    { id: 'saopaulo', lat: -23.5505, lon: -46.6333, primary: false, weight: 0.35 },
    { id: 'sydney', lat: -33.8688, lon: 151.2093, primary: false, weight: 0.35 }
  ]
};

const instances = new Map();
let lastHostEl = null;
let cachedThreePromise = null;
let cachedConfigPromise = null;
let cachedMaskPromise = null;

function assetUrl(rel) {
  const clean = String(rel || '').replace(/^\/+/, '');
  const base =
    (typeof document !== 'undefined' && document.baseURI) ||
    (typeof window !== 'undefined' && window.location && window.location.href) ||
    new URL('../', import.meta.url).href;
  return new URL(clean, base).href;
}

function deepMerge(base, extra) {
  if (!extra || typeof extra !== 'object') return structuredClone(base);
  const out = Array.isArray(base) ? base.slice() : { ...base };
  for (const key of Object.keys(extra)) {
    const bv = out[key];
    const ev = extra[key];
    if (ev === undefined || ev === null) continue;
    if (
      bv &&
      typeof bv === 'object' &&
      !Array.isArray(bv) &&
      typeof ev === 'object' &&
      !Array.isArray(ev)
    ) {
      out[key] = deepMerge(bv, ev);
    } else {
      out[key] = Array.isArray(ev) ? ev.slice() : ev;
    }
  }
  return out;
}

async function loadConfig(configPath, overrides) {
  let fileSection = {};
  const path = configPath || 'intro.config.json';
  if (!cachedConfigPromise || cachedConfigPromise.path !== path) {
    cachedConfigPromise = {
      path,
      promise: fetch(assetUrl(path), { cache: 'default' })
        .then((r) => (r.ok ? r.json() : {}))
        .then((json) => (json && json.authBackground ? json.authBackground : {}))
        .catch(() => ({}))
    };
  }
  try {
    fileSection = await cachedConfigPromise.promise;
  } catch {
    fileSection = {};
  }
  const merged = deepMerge(DEFAULT_CFG, fileSection);
  return deepMerge(merged, overrides || {});
}

function prefersReducedMotion() {
  return !!(
    typeof window !== 'undefined' &&
    window.matchMedia &&
    window.matchMedia('(prefers-reduced-motion: reduce)').matches
  );
}

function isLowSpecOrSaveData() {
  try {
    const conn = navigator.connection || navigator.mozConnection || navigator.webkitConnection;
    if (conn && conn.saveData) return true;
    if (typeof navigator.hardwareConcurrency === 'number' && navigator.hardwareConcurrency <= 2) {
      return true;
    }
    if (typeof navigator.deviceMemory === 'number' && navigator.deviceMemory <= 1.5) {
      return true;
    }
  } catch {
    /* نادیده گرفتن */
  }
  return false;
}

function canUseWebGL() {
  try {
    const canvas = document.createElement('canvas');
    const opts = {
      alpha: true,
      antialias: false,
      powerPreference: 'low-power',
      failIfMajorPerformanceCaveat: false
    };
    const gl = canvas.getContext('webgl2', opts) || canvas.getContext('webgl', opts);
    if (!gl) return false;
    const ext = gl.getExtension('WEBGL_lose_context');
    if (ext) ext.loseContext();
    return true;
  } catch {
    return false;
  }
}

function loadThree() {
  if (!cachedThreePromise) {
    cachedThreePromise = import('../lib/three/three.auth.min.js');
  }
  return cachedThreePromise;
}

function loadLandMask(maskPath) {
  const url = assetUrl(maskPath || 'media/earth-land-mask.png');
  if (!cachedMaskPromise || cachedMaskPromise.url !== url) {
    cachedMaskPromise = {
      url,
      promise: new Promise((resolve) => {
        const img = new Image();
        img.crossOrigin = 'anonymous';
        img.decoding = 'async';
        img.onload = () => {
          try {
            const w = img.naturalWidth || 2048;
            const h = img.naturalHeight || 1024;
            const c = document.createElement('canvas');
            c.width = w;
            c.height = h;
            const ctx = c.getContext('2d', { willReadFrequently: true });
            if (!ctx) {
              resolve(null);
              return;
            }
            ctx.drawImage(img, 0, 0, w, h);
            const data = ctx.getImageData(0, 0, w, h).data;
            resolve({ width: w, height: h, data });
          } catch {
            resolve(null);
          }
        };
        img.onerror = () => resolve(null);
        img.src = url;
      })
    };
  }
  return cachedMaskPromise.promise;
}

function makeRng(seed) {
  let s = seed >>> 0;
  return () => {
    s = (s + 0x6d2b79f5) | 0;
    let t = Math.imul(s ^ (s >>> 15), 1 | s);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function sampleMask(mask, lat, lon) {
  if (!mask) return { land: true, coast: false };
  const w = mask.width;
  const h = mask.height;
  const d = mask.data;
  const x = Math.min(w - 1, Math.max(0, Math.floor(((lon + 180) / 360) * w)));
  const y = Math.min(h - 1, Math.max(0, Math.floor(((90 - lat) / 180) * h)));
  const land = d[(y * w + x) * 4] >= 128;
  if (!land) return { land: false, coast: false };

  const step = 3;
  const xL = (x - step + w) % w;
  const xR = (x + step) % w;
  const yU = Math.max(0, y - step);
  const yD = Math.min(h - 1, y + step);
  const coast =
    d[(yU * w + x) * 4] < 128 ||
    d[(yD * w + x) * 4] < 128 ||
    d[(y * w + xL) * 4] < 128 ||
    d[(y * w + xR) * 4] < 128;

  return { land: true, coast };
}

function latLonToVec3(THREE, lat, lon, radius = 1) {
  const latRad = lat * DEG2RAD;
  const lonRad = lon * DEG2RAD;
  const cosLat = Math.cos(latRad);
  return new THREE.Vector3(
    radius * cosLat * Math.sin(lonRad),
    radius * Math.sin(latRad),
    radius * cosLat * Math.cos(lonRad)
  );
}

function buildGraticule(THREE, gridHex) {
  const positions = [];
  const R = 0.996;
  const latSteps = 72;
  const lonSteps = 48;

  for (let lat = -60; lat <= 60; lat += 30) {
    for (let i = 0; i < latSteps; i++) {
      const lon0 = -180 + (i / latSteps) * 360;
      const lon1 = -180 + ((i + 1) / latSteps) * 360;
      const p0 = latLonToVec3(THREE, lat, lon0, R);
      const p1 = latLonToVec3(THREE, lat, lon1, R);
      positions.push(p0.x, p0.y, p0.z, p1.x, p1.y, p1.z);
    }
  }

  for (let lon = -180; lon < 180; lon += 30) {
    for (let i = 0; i < lonSteps; i++) {
      const lat0 = -84 + (i / lonSteps) * 168;
      const lat1 = -84 + ((i + 1) / lonSteps) * 168;
      const p0 = latLonToVec3(THREE, lat0, lon, R);
      const p1 = latLonToVec3(THREE, lat1, lon, R);
      positions.push(p0.x, p0.y, p0.z, p1.x, p1.y, p1.z);
    }
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  const mat = new THREE.LineBasicMaterial({
    color: new THREE.Color(gridHex),
    transparent: true,
    opacity: 0.14,
    depthWrite: false
  });
  return new THREE.LineSegments(geo, mat);
}

function buildLandDots(THREE, mask, targetCount, cfg) {
  const rng = makeRng(20261130);
  const latticeTotal = mask ? Math.round(targetCount / 0.292) : targetCount;

  const posList = [];
  const coastList = [];
  const phaseList = [];
  const twinkleList = [];
  const rankList = [];
  const landSamples = [];

  for (let i = 0; i < latticeTotal && posList.length / 3 < targetCount; i++) {
    const y = 1 - (2 * (i + 0.5)) / latticeTotal;
    const rad = Math.sqrt(Math.max(0, 1 - y * y));
    const theta = GOLDEN_ANGLE * i;
    const x = Math.cos(theta) * rad;
    const z = Math.sin(theta) * rad;

    const lat = Math.asin(Math.max(-1, Math.min(1, y))) * RAD2DEG;
    const lon = Math.atan2(x, z) * RAD2DEG;
    const s = sampleMask(mask, lat, lon);
    if (!s.land) continue;

    const r = 1.001;
    posList.push(x * r, y * r, z * r);
    coastList.push(s.coast ? 1.0 : 0.0);
    phaseList.push(rng() * Math.PI * 2);
    twinkleList.push(rng() < 0.14 ? 0.5 + rng() * 0.5 : 0.08 * rng());
    rankList.push(rng());

    if (Math.abs(lat) < 64) {
      landSamples.push({ x, y, z, coast: s.coast, lat, lon });
    }
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(posList, 3));
  geo.setAttribute('aCoast', new THREE.Float32BufferAttribute(coastList, 1));
  geo.setAttribute('aPhase', new THREE.Float32BufferAttribute(phaseList, 1));
  geo.setAttribute('aTwinkle', new THREE.Float32BufferAttribute(twinkleList, 1));
  geo.setAttribute('aRank', new THREE.Float32BufferAttribute(rankList, 1));

  const mat = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    blending: THREE.AdditiveBlending,
    uniforms: {
      uTime: { value: 0 },
      uPixelRatio: { value: 1 },
      uPointSize: { value: 3.0 },
      uDensityCutoff: { value: 1.0 },
      uLandColor: { value: new THREE.Color(cfg.colors.landDot) },
      uCoastColor: { value: new THREE.Color(cfg.colors.landCoastDot) }
    },
    vertexShader: `
      attribute float aCoast;
      attribute float aPhase;
      attribute float aTwinkle;
      attribute float aRank;
      uniform float uTime;
      uniform float uPixelRatio;
      uniform float uPointSize;
      uniform float uDensityCutoff;
      varying float vCoast;
      varying float vAlpha;
      varying float vPulse;

      void main() {
        if (aRank > uDensityCutoff) {
          gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
          gl_PointSize = 0.0;
          vAlpha = 0.0;
          return;
        }
        vec4 mv = modelViewMatrix * vec4(position, 1.0);
        vec3 nrm = normalize(normalMatrix * normalize(position));
        vec3 viewDir = normalize(-mv.xyz);
        float facing = dot(nrm, viewDir);
        float frontFade = smoothstep(-0.14, 0.34, facing);
        vCoast = aCoast;
        vPulse = 0.78 + 0.22 * sin(uTime * 1.15 + aPhase) * aTwinkle;
        vAlpha = frontFade * mix(0.46, 0.92, aCoast) * vPulse;
        float distScale = clamp(3.8 / max(1.2, -mv.z), 0.72, 1.45);
        gl_PointSize = max(1.25, uPointSize * uPixelRatio * mix(0.76, 1.18, aCoast) * distScale);
        gl_Position = projectionMatrix * mv;
      }
    `,
    fragmentShader: `
      uniform vec3 uLandColor;
      uniform vec3 uCoastColor;
      varying float vCoast;
      varying float vAlpha;
      varying float vPulse;

      void main() {
        if (vAlpha <= 0.005) discard;
        float d = length(gl_PointCoord - vec2(0.5));
        if (d > 0.5) discard;
        float soft = smoothstep(0.5, 0.06, d);
        vec3 col = mix(uLandColor, uCoastColor, vCoast * 0.85 + 0.12 * vPulse);
        gl_FragColor = vec4(col, soft * vAlpha);
      }
    `
  });

  const points = new THREE.Points(geo, mat);
  return { points, landSamples };
}

function buildCityAndHubPoints(THREE, landSamples, hubNodes, cityCount, cfg) {
  const rng = makeRng(90421);
  const posList = [];
  const kindList = []; // 0 = city, 1 = secondary hub, 2 = primary Iranian gold hub
  const phaseList = [];
  const rankList = [];

  if (landSamples.length > 0) {
    const stride = Math.max(1, Math.floor(landSamples.length / Math.max(1, cityCount * 2)));
    let added = 0;
    for (let k = 0; k < cityCount * 3 && added < cityCount; k++) {
      const idx = Math.floor(rng() * landSamples.length);
      const p = landSamples[idx];
      if (!p) continue;
      if (!p.coast && rng() > 0.35) continue;
      const r = 1.003;
      posList.push(p.x * r, p.y * r, p.z * r);
      kindList.push(0);
      phaseList.push(rng() * Math.PI * 2);
      rankList.push(rng());
      added++;
    }
    void stride;
  }

  for (const hub of hubNodes) {
    const v = latLonToVec3(THREE, hub.lat, hub.lon, 1.005);
    posList.push(v.x, v.y, v.z);
    kindList.push(hub.primary ? 2 : 1);
    phaseList.push(rng() * Math.PI * 2);
    rankList.push(0); // گره‌های اصلی هیچ‌وقت در کاهش کیفیت مخفی نمی‌شوند
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(posList, 3));
  geo.setAttribute('aKind', new THREE.Float32BufferAttribute(kindList, 1));
  geo.setAttribute('aPhase', new THREE.Float32BufferAttribute(phaseList, 1));
  geo.setAttribute('aRank', new THREE.Float32BufferAttribute(rankList, 1));

  const mat = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    blending: THREE.AdditiveBlending,
    uniforms: {
      uTime: { value: 0 },
      uPixelRatio: { value: 1 },
      uCityCutoff: { value: 1.0 },
      uCityColor: { value: new THREE.Color(cfg.colors.cityDot) },
      uGoldColor: { value: new THREE.Color(cfg.colors.goldAccent) },
      uGoldGlow: { value: new THREE.Color(cfg.colors.goldGlow) }
    },
    vertexShader: `
      attribute float aKind;
      attribute float aPhase;
      attribute float aRank;
      uniform float uTime;
      uniform float uPixelRatio;
      uniform float uCityCutoff;
      varying float vKind;
      varying float vAlpha;
      varying float vPulse;

      void main() {
        if (aKind < 0.5 && aRank > uCityCutoff) {
          gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
          gl_PointSize = 0.0;
          vAlpha = 0.0;
          return;
        }
        vec4 mv = modelViewMatrix * vec4(position, 1.0);
        vec3 nrm = normalize(normalMatrix * normalize(position));
        vec3 viewDir = normalize(-mv.xyz);
        float facing = dot(nrm, viewDir);
        float frontFade = smoothstep(-0.08, 0.30, facing);

        vKind = aKind;
        float speed = aKind > 1.5 ? 2.1 : 1.1;
        float pulse = 0.5 + 0.5 * sin(uTime * speed + aPhase);
        vPulse = pulse;

        float baseSize = aKind > 1.5 ? 11.5 : (aKind > 0.5 ? 6.8 : 4.2);
        float sizePulse = aKind > 1.5 ? (1.0 + 0.25 * pulse) : (0.85 + 0.25 * pulse);
        float distScale = clamp(3.8 / max(1.2, -mv.z), 0.75, 1.45);
        gl_PointSize = baseSize * sizePulse * uPixelRatio * distScale;

        vAlpha = frontFade * (aKind > 1.5 ? (0.82 + 0.18 * pulse) : (aKind > 0.5 ? 0.80 : (0.38 + 0.45 * pulse)));
        gl_Position = projectionMatrix * mv;
      }
    `,
    fragmentShader: `
      uniform vec3 uCityColor;
      uniform vec3 uGoldColor;
      uniform vec3 uGoldGlow;
      varying float vKind;
      varying float vAlpha;
      varying float vPulse;

      void main() {
        if (vAlpha <= 0.005) discard;
        float d = length(gl_PointCoord - vec2(0.5)) * 2.0;
        if (d > 1.0) discard;

        float core = exp(-d * d * (vKind > 1.5 ? 10.0 : 8.5));
        float halo = exp(-d * d * 2.6) * (vKind > 1.5 ? 0.58 : 0.35);
        float shape = core + halo;

        vec3 col = uCityColor;
        if (vKind > 1.5) {
          col = mix(uGoldColor, uGoldGlow, core * 0.85 + vPulse * 0.25);
        }
        gl_FragColor = vec4(col, clamp(shape * vAlpha, 0.0, 1.0));
      }
    `
  });

  return new THREE.Points(geo, mat);
}

function buildAtmosphere(THREE, atmoHex) {
  const color = new THREE.Color(atmoHex);

  const outerGeo = new THREE.SphereGeometry(1.135, 48, 36);
  const outerMat = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    side: THREE.BackSide,
    blending: THREE.AdditiveBlending,
    uniforms: { uColor: { value: color } },
    vertexShader: `
      varying vec3 vNormal;
      varying vec3 vViewPos;
      void main() {
        vec4 mv = modelViewMatrix * vec4(position, 1.0);
        vNormal = normalize(normalMatrix * normal);
        vViewPos = -mv.xyz;
        gl_Position = projectionMatrix * mv;
      }
    `,
    fragmentShader: `
      uniform vec3 uColor;
      varying vec3 vNormal;
      varying vec3 vViewPos;
      void main() {
        vec3 n = normalize(vNormal);
        vec3 v = normalize(vViewPos);
        float intensity = pow(clamp(0.64 - dot(n, v), 0.0, 1.0), 3.1);
        gl_FragColor = vec4(uColor, intensity * 0.62);
      }
    `
  });

  const innerGeo = new THREE.SphereGeometry(1.005, 48, 36);
  const innerMat = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    side: THREE.FrontSide,
    blending: THREE.AdditiveBlending,
    uniforms: { uColor: { value: color } },
    vertexShader: `
      varying vec3 vNormal;
      varying vec3 vViewPos;
      void main() {
        vec4 mv = modelViewMatrix * vec4(position, 1.0);
        vNormal = normalize(normalMatrix * normal);
        vViewPos = -mv.xyz;
        gl_Position = projectionMatrix * mv;
      }
    `,
    fragmentShader: `
      uniform vec3 uColor;
      varying vec3 vNormal;
      varying vec3 vViewPos;
      void main() {
        vec3 n = normalize(vNormal);
        vec3 v = normalize(vViewPos);
        float rim = pow(clamp(1.0 - max(0.0, dot(n, v)), 0.0, 1.0), 3.4);
        gl_FragColor = vec4(uColor, rim * 0.42);
      }
    `
  });

  return {
    outer: new THREE.Mesh(outerGeo, outerMat),
    inner: new THREE.Mesh(innerGeo, innerMat)
  };
}

function buildArcPool(THREE, poolSize, cfg) {
  const SEGMENTS = 64;
  const slots = [];
  const group = new THREE.Group();

  const tailBlue = new THREE.Color(cfg.colors.arcTail);
  const headBlue = new THREE.Color(cfg.colors.arcHead);
  const tailGold = new THREE.Color(cfg.colors.goldAccent);
  const headGold = new THREE.Color(cfg.colors.goldGlow);

  for (let s = 0; s < poolSize; s++) {
    const vertCount = (SEGMENTS + 1) * 2;
    const pos = new Float32Array(vertCount * 3);
    const tangent = new Float32Array(vertCount * 3);
    const tAttr = new Float32Array(vertCount);
    const sideAttr = new Float32Array(vertCount);
    const indices = [];

    for (let i = 0; i <= SEGMENTS; i++) {
      const t = i / SEGMENTS;
      tAttr[i * 2] = t;
      tAttr[i * 2 + 1] = t;
      sideAttr[i * 2] = -1;
      sideAttr[i * 2 + 1] = 1;
      if (i < SEGMENTS) {
        const a = i * 2;
        const b = a + 1;
        const c = a + 2;
        const d = a + 3;
        indices.push(a, b, c, b, d, c);
      }
    }

    const geo = new THREE.BufferGeometry();
    const posAttr = new THREE.Float32BufferAttribute(pos, 3);
    const tanAttr = new THREE.Float32BufferAttribute(tangent, 3);
    geo.setAttribute('position', posAttr);
    geo.setAttribute('aTangent', tanAttr);
    geo.setAttribute('aT', new THREE.Float32BufferAttribute(tAttr, 1));
    geo.setAttribute('aSide', new THREE.Float32BufferAttribute(sideAttr, 1));
    geo.setIndex(indices);

    const mat = new THREE.ShaderMaterial({
      transparent: true,
      depthWrite: false,
      side: THREE.DoubleSide,
      blending: THREE.AdditiveBlending,
      uniforms: {
        uProgress: { value: 0 },
        uTrail: { value: cfg.arcs.trailLength },
        uWidthPx: { value: cfg.arcs.widthPxDesktop },
        uPixelRatio: { value: 1 },
        uResolution: { value: new THREE.Vector2(1280, 720) },
        uTailColor: { value: tailBlue.clone() },
        uHeadColor: { value: headBlue.clone() },
        uMasterAlpha: { value: 1.0 }
      },
      vertexShader: `
        attribute vec3 aTangent;
        attribute float aT;
        attribute float aSide;
        uniform float uWidthPx;
        uniform float uPixelRatio;
        uniform vec2 uResolution;
        varying float vT;
        varying float vSide;

        void main() {
          vT = aT;
          vSide = aSide;
          vec4 clip0 = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
          vec4 clip1 = projectionMatrix * modelViewMatrix * vec4(position + aTangent * 0.02, 1.0);
          vec2 ndc0 = clip0.xy / max(0.0001, clip0.w);
          vec2 ndc1 = clip1.xy / max(0.0001, clip1.w);
          vec2 delta = (ndc1 - ndc0) * uResolution * 0.5;
          float dLen = length(delta);
          vec2 dir = dLen > 0.0001 ? delta / dLen : vec2(1.0, 0.0);
          vec2 perp = vec2(-dir.y, dir.x);
          float halfPx = uWidthPx * (1.2 + 0.55 * smoothstep(0.6, 1.0, aT)) * uPixelRatio;
          clip0.xy += perp * aSide * (halfPx * 2.0 / max(vec2(1.0), uResolution)) * clip0.w;
          gl_Position = clip0;
        }
      `,
      fragmentShader: `
        uniform float uProgress;
        uniform float uTrail;
        uniform vec3 uTailColor;
        uniform vec3 uHeadColor;
        uniform float uMasterAlpha;
        varying float vT;
        varying float vSide;

        void main() {
          float head = uProgress;
          float tail = head - uTrail;
          if (vT > head || vT < tail) discard;

          float u = clamp((vT - tail) / max(0.001, uTrail), 0.0, 1.0);
          float core = exp(-vSide * vSide * 5.0);
          float halo = exp(-vSide * vSide * 1.45) * 0.36;
          float radial = core + halo;

          float tailFade = pow(u, 1.85);
          float headSpike = pow(u, 7.5);
          float overall = smoothstep(0.0, 0.12, uProgress) * (1.0 - smoothstep(0.92, 1.0 + uTrail, uProgress));
          float alpha = clamp(radial * tailFade * overall * uMasterAlpha, 0.0, 1.0);
          if (alpha < 0.004) discard;

          vec3 col = mix(uTailColor, uHeadColor, pow(u, 1.45));
          col = mix(col, vec3(1.0, 0.98, 0.94), headSpike * 0.72);
          gl_FragColor = vec4(col, alpha);
        }
      `
    });

    const mesh = new THREE.Mesh(geo, mat);
    mesh.visible = false;
    mesh.frustumCulled = false;
    group.add(mesh);

    slots.push({
      mesh,
      geo,
      mat,
      posAttr,
      tanAttr,
      active: false,
      delay: s < 3 ? 0.05 + s * 0.14 : 0.35 + (s - 3) * 0.42,
      progress: 0,
      duration: 3.4,
      isGold: false,
      origin: new THREE.Vector3(),
      dest: new THREE.Vector3()
    });
  }

  // پالس نوری مبدأ و مقصد کمان‌ها در یک draw-call سبک
  const pulseCount = poolSize * 2;
  const pulsePos = new Float32Array(pulseCount * 3);
  const pulseAlpha = new Float32Array(pulseCount);
  const pulseGold = new Float32Array(pulseCount);
  const pulseGeo = new THREE.BufferGeometry();
  const pulsePosAttr = new THREE.Float32BufferAttribute(pulsePos, 3);
  const pulseAlphaAttr = new THREE.Float32BufferAttribute(pulseAlpha, 1);
  const pulseGoldAttr = new THREE.Float32BufferAttribute(pulseGold, 1);
  pulseGeo.setAttribute('position', pulsePosAttr);
  pulseGeo.setAttribute('aAlpha', pulseAlphaAttr);
  pulseGeo.setAttribute('aGold', pulseGoldAttr);

  const pulseMat = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    blending: THREE.AdditiveBlending,
    uniforms: {
      uPixelRatio: { value: 1 },
      uBlue: { value: headBlue.clone() },
      uGold: { value: headGold.clone() }
    },
    vertexShader: `
      attribute float aAlpha;
      attribute float aGold;
      uniform float uPixelRatio;
      varying float vAlpha;
      varying float vGold;
      void main() {
        vec4 mv = modelViewMatrix * vec4(position, 1.0);
        vec3 nrm = normalize(normalMatrix * normalize(position));
        vec3 viewDir = normalize(-mv.xyz);
        float front = smoothstep(-0.08, 0.25, dot(nrm, viewDir));
        vAlpha = aAlpha * front;
        vGold = aGold;
        gl_PointSize = (10.0 + 10.0 * (1.0 - aAlpha)) * uPixelRatio;
        gl_Position = projectionMatrix * mv;
      }
    `,
    fragmentShader: `
      uniform vec3 uBlue;
      uniform vec3 uGold;
      varying float vAlpha;
      varying float vGold;
      void main() {
        if (vAlpha <= 0.005) discard;
        float d = length(gl_PointCoord - vec2(0.5)) * 2.0;
        if (d > 1.0) discard;
        float ring = exp(-pow((d - 0.58) * 3.8, 2.0)) * 0.85 + exp(-d * d * 8.0) * 0.55;
        vec3 col = mix(uBlue, uGold, vGold);
        gl_FragColor = vec4(col, clamp(ring * vAlpha, 0.0, 1.0));
      }
    `
  });

  const pulses = new THREE.Points(pulseGeo, pulseMat);
  pulses.frustumCulled = false;
  pulses.renderOrder = 4;
  group.add(pulses);

  const tmpPts = new Array(SEGMENTS + 1);
  for (let i = 0; i <= SEGMENTS; i++) tmpPts[i] = new THREE.Vector3();
  const tmpTan = new THREE.Vector3();

  function populateSlot(slot, p0, p1, isGold, duration) {
    const dot = Math.max(-0.9999, Math.min(0.9999, p0.dot(p1)));
    const omega = Math.acos(dot);
    const sinOmega = Math.abs(omega) > 1e-4 ? Math.sin(omega) : 1.0;
    const arcHeight = 0.11 + 0.28 * (omega / Math.PI);

    for (let i = 0; i <= SEGMENTS; i++) {
      const t = i / SEGMENTS;
      let vx, vy, vz;
      if (Math.abs(omega) > 1e-4) {
        const a = Math.sin((1 - t) * omega) / sinOmega;
        const b = Math.sin(t * omega) / sinOmega;
        vx = a * p0.x + b * p1.x;
        vy = a * p0.y + b * p1.y;
        vz = a * p0.z + b * p1.z;
      } else {
        vx = p0.x;
        vy = p0.y;
        vz = p0.z;
      }
      const len = Math.hypot(vx, vy, vz) || 1;
      const elev = 1.006 + arcHeight * Math.sin(Math.PI * t);
      tmpPts[i].set((vx / len) * elev, (vy / len) * elev, (vz / len) * elev);
    }

    const posArr = slot.posAttr.array;
    const tanArr = slot.tanAttr.array;

    for (let i = 0; i <= SEGMENTS; i++) {
      const curr = tmpPts[i];
      const prev = tmpPts[Math.max(0, i - 1)];
      const next = tmpPts[Math.min(SEGMENTS, i + 1)];
      tmpTan.subVectors(next, prev);
      if (tmpTan.lengthSq() < 1e-10) tmpTan.set(1, 0, 0);
      else tmpTan.normalize();

      const idx0 = i * 6;
      const idx1 = idx0 + 3;
      posArr[idx0] = curr.x;
      posArr[idx0 + 1] = curr.y;
      posArr[idx0 + 2] = curr.z;
      posArr[idx1] = curr.x;
      posArr[idx1 + 1] = curr.y;
      posArr[idx1 + 2] = curr.z;

      tanArr[idx0] = tmpTan.x;
      tanArr[idx0 + 1] = tmpTan.y;
      tanArr[idx0 + 2] = tmpTan.z;
      tanArr[idx1] = tmpTan.x;
      tanArr[idx1 + 1] = tmpTan.y;
      tanArr[idx1 + 2] = tmpTan.z;
    }

    slot.posAttr.needsUpdate = true;
    slot.tanAttr.needsUpdate = true;
    slot.mat.uniforms.uTailColor.value.copy(isGold ? tailGold : tailBlue);
    slot.mat.uniforms.uHeadColor.value.copy(isGold ? headGold : headBlue);
    slot.mat.uniforms.uProgress.value = 0;
    slot.isGold = isGold;
    slot.duration = duration;
    slot.progress = 0;
    slot.active = true;
    slot.origin.copy(p0).multiplyScalar(1.006);
    slot.dest.copy(p1).multiplyScalar(1.006);
    slot.mesh.visible = true;
  }

  function updatePulses() {
    for (let s = 0; s < slots.length; s++) {
      const slot = slots[s];
      const i0 = s * 2;
      const i1 = i0 + 1;
      if (!slot.active) {
        pulseAlpha[i0] = 0;
        pulseAlpha[i1] = 0;
        continue;
      }
      pulsePos[i0 * 3] = slot.origin.x;
      pulsePos[i0 * 3 + 1] = slot.origin.y;
      pulsePos[i0 * 3 + 2] = slot.origin.z;
      pulsePos[i1 * 3] = slot.dest.x;
      pulsePos[i1 * 3 + 1] = slot.dest.y;
      pulsePos[i1 * 3 + 2] = slot.dest.z;

      const p = slot.progress;
      const trail = cfg.arcs.trailLength;
      const launchGlow = p < 0.42 ? Math.sin((p / 0.42) * Math.PI) * 0.72 : 0;
      const landSpan = 0.22 + trail * 0.7;
      const landGlow =
        p >= 0.85 && p <= 0.85 + landSpan
          ? Math.sin(((p - 0.85) / landSpan) * Math.PI) * 0.82
          : 0;

      pulseAlpha[i0] = launchGlow;
      pulseAlpha[i1] = landGlow;
      pulseGold[i0] = slot.isGold ? 1.0 : 0.0;
      pulseGold[i1] = slot.isGold ? 1.0 : 0.0;
    }
    pulsePosAttr.needsUpdate = true;
    pulseAlphaAttr.needsUpdate = true;
    pulseGoldAttr.needsUpdate = true;
  }

  return { group, slots, pulseGeo, pulseMat, populateSlot, updatePulses };
}

function setupVideoMode(ctrl) {
  const { el, cfg } = ctrl;
  const videoSlot = el.querySelector('[data-auth-bg-video]');
  if (!videoSlot) {
    setupStaticMode(ctrl);
    return;
  }

  videoSlot.innerHTML = '';
  const video = document.createElement('video');
  video.className = 'auth-bg__video';
  video.muted = true;
  video.loop = true;
  video.playsInline = true;
  video.autoplay = true;
  video.preload = 'metadata';
  video.poster = assetUrl(cfg.posterPath);
  video.setAttribute('tabindex', '-1');
  video.setAttribute('aria-hidden', 'true');
  video.disablePictureInPicture = true;

  const sWebm = document.createElement('source');
  sWebm.src = assetUrl(cfg.videoWebmPath);
  sWebm.type = 'video/webm';

  const sMp4 = document.createElement('source');
  sMp4.src = assetUrl(cfg.videoMp4Path);
  sMp4.type = 'video/mp4';

  video.appendChild(sWebm);
  video.appendChild(sMp4);

  let failed = false;
  const fallback = () => {
    if (failed || ctrl.disposed) return;
    failed = true;
    cleanupVideo();
    setupStaticMode(ctrl);
  };

  const onCanPlay = () => {
    if (ctrl.disposed || failed) return;
    el.classList.remove('is-static');
    el.classList.add('is-video-ready');
    if (!ctrl.paused && !prefersReducedMotion()) {
      const p = video.play();
      if (p && typeof p.catch === 'function') p.catch(() => {});
    }
  };

  const onVisibility = () => {
    if (ctrl.disposed) return;
    if (document.hidden || ctrl.paused || prefersReducedMotion()) {
      try { video.pause(); } catch {}
    } else {
      const p = video.play();
      if (p && typeof p.catch === 'function') p.catch(() => {});
    }
  };

  sMp4.addEventListener('error', fallback);
  video.addEventListener('error', fallback);
  video.addEventListener('canplay', onCanPlay);
  document.addEventListener('visibilitychange', onVisibility);

  videoSlot.appendChild(video);
  try {
    if (!prefersReducedMotion()) {
      const p = video.play();
      if (p && typeof p.catch === 'function') p.catch(() => {});
    }
  } catch {}

  function cleanupVideo() {
    sMp4.removeEventListener('error', fallback);
    video.removeEventListener('error', fallback);
    video.removeEventListener('canplay', onCanPlay);
    document.removeEventListener('visibilitychange', onVisibility);
    try { video.pause(); } catch {}
    video.removeAttribute('src');
    videoSlot.innerHTML = '';
    el.classList.remove('is-video-ready');
  }

  ctrl.pauseImpl = () => { try { video.pause(); } catch {} };
  ctrl.resumeImpl = () => {
    if (!document.hidden && !prefersReducedMotion()) {
      const p = video.play();
      if (p && typeof p.catch === 'function') p.catch(() => {});
    }
  };
  ctrl.disposeImpl = cleanupVideo;
}

function setupStaticMode(ctrl) {
  const { el } = ctrl;
  el.classList.remove('is-canvas-ready', 'is-video-ready');
  el.classList.add('is-static');
  ctrl.pauseImpl = () => {};
  ctrl.resumeImpl = () => {};
  ctrl.disposeImpl = () => {
    el.classList.remove('is-static');
  };
}

async function setupWebGLMode(ctrl) {
  const { el, cfg } = ctrl;
  const host = el.querySelector('[data-auth-bg-canvas]') || el;

  const [THREE, mask] = await Promise.all([
    loadThree(),
    loadLandMask(cfg.landMaskPath)
  ]);
  if (ctrl.disposed) return;

  let renderer;
  try {
    renderer = new THREE.WebGLRenderer({
      alpha: true,
      antialias: true,
      powerPreference: 'low-power',
      stencil: false,
      depth: true
    });
  } catch {
    setupStaticMode(ctrl);
    return;
  }

  if (ctrl.disposed) {
    renderer.dispose();
    return;
  }

  renderer.setClearColor(0x000000, 0);
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.NoToneMapping;

  const canvas = renderer.domElement;
  canvas.className = 'auth-bg__canvas';
  canvas.setAttribute('aria-hidden', 'true');
  canvas.tabIndex = -1;
  host.innerHTML = '';
  host.appendChild(canvas);

  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(40, 1, 0.1, 30);
  camera.position.set(0, 0, 4.2);

  const globeRoot = new THREE.Group();
  const tiltGroup = new THREE.Group();
  const spinGroup = new THREE.Group();
  tiltGroup.rotation.x = cfg.axialTiltDeg * DEG2RAD;
  spinGroup.rotation.y = -cfg.initialCenterLon * DEG2RAD;
  tiltGroup.add(spinGroup);
  globeRoot.add(tiltGroup);
  scene.add(globeRoot);

  const initIsMobile = window.innerWidth <= cfg.performance.mobileBreakpoint;

  // هسته داخل کره با سایه‌زن ظریف (opaque + depthWrite برای پنهان‌کردن تمیز پشت کره بدون تداخل ترتیبی)
  const coreGeo = new THREE.SphereGeometry(0.992, 48, 36);
  const coreMat = new THREE.ShaderMaterial({
    transparent: false,
    depthWrite: true,
    uniforms: {
      uCoreColor: { value: new THREE.Color(cfg.colors.bgTop) },
      uRimColor: { value: new THREE.Color(cfg.colors.globeCore) }
    },
    vertexShader: `
      varying vec3 vNormal;
      varying vec3 vViewPos;
      void main() {
        vec4 mv = modelViewMatrix * vec4(position, 1.0);
        vNormal = normalize(normalMatrix * normal);
        vViewPos = -mv.xyz;
        gl_Position = projectionMatrix * mv;
      }
    `,
    fragmentShader: `
      uniform vec3 uCoreColor;
      uniform vec3 uRimColor;
      varying vec3 vNormal;
      varying vec3 vViewPos;
      void main() {
        vec3 n = normalize(vNormal);
        vec3 v = normalize(vViewPos);
        float rim = pow(clamp(1.0 - max(0.0, dot(n, v)), 0.0, 1.0), 2.2);
        gl_FragColor = vec4(mix(uCoreColor, uRimColor, rim * 0.85), 1.0);
      }
    `
  });
  const coreMesh = new THREE.Mesh(coreGeo, coreMat);
  coreMesh.renderOrder = 0;
  spinGroup.add(coreMesh);

  // خطوط کم‌رنگ طول و عرض جغرافیایی
  const graticule = buildGraticule(THREE, cfg.colors.gridLine);
  graticule.renderOrder = 1;
  spinGroup.add(graticule);

  // نقاط خشکی با توزیع فیبوناچی
  const dotBudget = initIsMobile ? cfg.dots.mobileCount : cfg.dots.desktopCount;
  const cityBudget = initIsMobile ? cfg.dots.cityCountMobile : cfg.dots.cityCountDesktop;
  const landDots = buildLandDots(THREE, mask, dotBudget, cfg);
  landDots.points.renderOrder = 2;
  spinGroup.add(landDots.points);

  // شهرها و گره‌های اصلی ایران
  const hubNodes = Array.isArray(cfg.hubNodes) ? cfg.hubNodes : DEFAULT_CFG.hubNodes;
  const cities = buildCityAndHubPoints(THREE, landDots.landSamples, hubNodes, cityBudget, cfg);
  cities.renderOrder = 3;
  spinGroup.add(cities);

  // هاله‌ی لبه اتمسفر فرنل
  const atmo = buildAtmosphere(THREE, cfg.colors.atmosphere);
  atmo.outer.renderOrder = 5;
  atmo.inner.renderOrder = 5;
  globeRoot.add(atmo.outer);
  globeRoot.add(atmo.inner);

  // کمان‌های بزرگ‌دایره‌ای
  const maxArcs = Math.max(1, initIsMobile ? cfg.arcs.mobileMaxActive : cfg.arcs.desktopMaxActive);
  const arcPool = buildArcPool(THREE, maxArcs, cfg);
  arcPool.group.renderOrder = 4;
  for (const slot of arcPool.slots) slot.mesh.renderOrder = 4;
  spinGroup.add(arcPool.group);

  // آماده کردن بردار گره‌ها برای پرتاب کمان‌ها
  const primaryHubVecs = [];
  const allHubVecs = [];
  for (const h of hubNodes) {
    const vec = latLonToVec3(THREE, h.lat, h.lon, 1);
    allHubVecs.push({ vec, primary: !!h.primary });
    if (h.primary) primaryHubVecs.push(vec);
  }
  const rng = makeRng(7331);
  let activeArcCap = maxArcs;

  function pickArcEndpoints() {
    if (allHubVecs.length < 2) return null;
    for (let attempt = 0; attempt < 12; attempt++) {
      let a;
      if (primaryHubVecs.length > 0 && rng() < cfg.arcs.hubBias) {
        a = primaryHubVecs[Math.floor(rng() * primaryHubVecs.length)];
      } else {
        a = allHubVecs[Math.floor(rng() * allHubVecs.length)].vec;
      }
      const b = allHubVecs[Math.floor(rng() * allHubVecs.length)].vec;
      const dot = Math.max(-1, Math.min(1, a.dot(b)));
      const deg = Math.acos(dot) * RAD2DEG;
      if (deg >= 8 && deg <= 145) return [a, b];
    }
    return [allHubVecs[0].vec, allHubVecs[allHubVecs.length - 1].vec];
  }

  let viewW = 1280;
  let viewH = 720;
  let currentDpr = 1;
  let isMobile = initIsMobile;
  let visHalfW = 2.4;
  let visHalfH = 1.53;
  let baseGlobeX = 0;
  let baseGlobeY = 0;

  function applyLayoutSize() {
    const rect = el.getBoundingClientRect();
    viewW = Math.max(1, Math.round(rect.width || window.innerWidth || 1280));
    viewH = Math.max(1, Math.round(rect.height || window.innerHeight || 720));
    const aspect = viewW / viewH;
    isMobile = viewW <= cfg.performance.mobileBreakpoint || aspect < 0.85;

    const maxDpr = isMobile ? cfg.performance.maxDprMobile : cfg.performance.maxDprDesktop;
    currentDpr = Math.min(window.devicePixelRatio || 1, maxDpr);

    renderer.setPixelRatio(currentDpr);
    renderer.setSize(viewW, viewH, false);
    camera.aspect = aspect;
    camera.updateProjectionMatrix();

    visHalfH = camera.position.z * Math.tan((camera.fov * DEG2RAD) * 0.5);
    visHalfW = visHalfH * aspect;

    const comp = isMobile ? cfg.composition.mobile : cfg.composition.desktop;
    const worldScale = isMobile
      ? Math.max(visHalfH * 0.82, visHalfW * 1.18) * comp.globeScale
      : visHalfH * comp.globeScale;

    globeRoot.scale.setScalar(worldScale);
    baseGlobeX = comp.offsetX * visHalfW;
    baseGlobeY = comp.offsetY * visHalfH;
    globeRoot.position.set(baseGlobeX, baseGlobeY, 0);

    landDots.points.material.uniforms.uPixelRatio.value = currentDpr;
    landDots.points.material.uniforms.uPointSize.value = isMobile ? cfg.dots.dotSizeMobile : cfg.dots.dotSizeDesktop;
    cities.material.uniforms.uPixelRatio.value = currentDpr;
    arcPool.pulseMat.uniforms.uPixelRatio.value = currentDpr;

    for (const slot of arcPool.slots) {
      slot.mat.uniforms.uPixelRatio.value = currentDpr;
      slot.mat.uniforms.uWidthPx.value = isMobile ? cfg.arcs.widthPxMobile : cfg.arcs.widthPxDesktop;
      slot.mat.uniforms.uResolution.value.set(viewW, viewH);
    }

    if (!qualityReduced) {
      activeArcCap = Math.min(maxArcs, isMobile ? cfg.arcs.mobileMaxActive : cfg.arcs.desktopMaxActive);
      landDots.points.material.uniforms.uDensityCutoff.value =
        isMobile && dotBudget > cfg.dots.mobileCount
          ? Math.min(1.0, cfg.dots.mobileCount / dotBudget)
          : 1.0;
    }
  }

  let qualityReduced = false;
  let targetParallaxX = 0;
  let targetParallaxY = 0;
  let currParallaxX = 0;
  let currParallaxY = 0;
  let typingTargetScale = 1;
  let typingCurrScale = 1;
  let typingTimer = 0;
  let reduced = prefersReducedMotion();
  let rafId = 0;
  let lastTick = 0;
  let lastDraw = 0;
  let elapsed = 0;
  let fpsFrames = 0;
  let fpsWindowStart = 0;
  let lowFpsStrikes = 0;

  const spinSpeed = (Math.PI * 2) / Math.max(20, cfg.rotationPeriodSec || 105);

  function renderFrame(dt, nowMs) {
    if (!reduced) {
      elapsed += dt;
      typingCurrScale += (typingTargetScale - typingCurrScale) * Math.min(1, dt * 6);
      spinGroup.rotation.y += spinSpeed * dt * typingCurrScale;

      landDots.points.material.uniforms.uTime.value = elapsed;
      cities.material.uniforms.uTime.value = elapsed;

      if (cfg.parallax && cfg.parallax.enabled && !isMobile) {
        currParallaxX += (targetParallaxX - currParallaxX) * Math.min(1, dt * 5);
        currParallaxY += (targetParallaxY - currParallaxY) * Math.min(1, dt * 5);
        const pxToWorld = (visHalfH * 2) / Math.max(1, viewH);
        const maxShift = (cfg.parallax.maxPx || 5) * pxToWorld;
        globeRoot.position.set(
          baseGlobeX + currParallaxX * maxShift,
          baseGlobeY + currParallaxY * maxShift,
          0
        );
      }

      for (let i = 0; i < arcPool.slots.length; i++) {
        const slot = arcPool.slots[i];
        if (i >= activeArcCap) {
          if (slot.active) {
            slot.active = false;
            slot.mesh.visible = false;
          }
          continue;
        }
        if (!slot.active) {
          slot.delay -= dt;
          if (slot.delay <= 0) {
            const pair = pickArcEndpoints();
            if (pair) {
              const isGold = rng() < cfg.arcs.goldRatio;
              const dur = cfg.arcs.minDurationSec + rng() * (cfg.arcs.maxDurationSec - cfg.arcs.minDurationSec);
              arcPool.populateSlot(slot, pair[0], pair[1], isGold, dur);
            }
          }
          continue;
        }
        slot.progress += dt / slot.duration;
        slot.mat.uniforms.uProgress.value = slot.progress;
        if (slot.progress >= 1.0 + cfg.arcs.trailLength) {
          slot.active = false;
          slot.mesh.visible = false;
          slot.delay = 0.25 + rng() * 1.4;
        }
      }
      arcPool.updatePulses();
    } else {
      // حالت کاهش حرکت: هیچ کمان یا چرخشی پخش نشود، فقط تک‌فریم تمیز
      for (const slot of arcPool.slots) {
        slot.active = false;
        slot.mesh.visible = false;
      }
      arcPool.updatePulses();
    }

    renderer.render(scene, camera);
    el.classList.add('is-canvas-ready');

    // پایش نرخ فریم و کاهش کیفیت خودکار در صورت افت شدید
    if (!reduced && fpsWindowStart > 0) {
      fpsFrames++;
      const winMs = nowMs - fpsWindowStart;
      if (winMs >= cfg.performance.downgradeSampleWindowMs) {
        const avgFps = (fpsFrames * 1000) / winMs;
        const threshold = isMobile ? Math.min(20, cfg.performance.minAvgFpsThreshold) : cfg.performance.minAvgFpsThreshold;
        if (avgFps < threshold) {
          lowFpsStrikes++;
          if (!qualityReduced) {
            qualityReduced = true;
            activeArcCap = Math.max(2, Math.floor(activeArcCap * 0.5));
            landDots.points.material.uniforms.uDensityCutoff.value = 0.56;
            cities.material.uniforms.uCityCutoff.value = 0.5;
          } else if (lowFpsStrikes >= 2) {
            // اگر همچنان دستگاه خیلی کند است، به پوستر ایستا برگرد
            cleanupWebGL();
            setupStaticMode(ctrl);
            return;
          }
        } else {
          lowFpsStrikes = 0;
        }
        fpsFrames = 0;
        fpsWindowStart = nowMs;
      }
    } else if (!reduced) {
      fpsWindowStart = nowMs;
      fpsFrames = 0;
    }
  }

  function loop(nowMs) {
    if (ctrl.disposed || ctrl.paused || document.hidden || reduced) {
      rafId = 0;
      return;
    }
    rafId = requestAnimationFrame(loop);

    if (isMobile && cfg.performance.mobileMaxFps > 0) {
      const minInterval = 1000 / cfg.performance.mobileMaxFps;
      if (lastDraw > 0 && nowMs - lastDraw < minInterval - 1.5) {
        return;
      }
    }

    const dt = lastTick > 0 ? Math.min(0.1, Math.max(0.001, (nowMs - lastTick) * 0.001)) : 0.016;
    lastTick = nowMs;
    lastDraw = nowMs;
    renderFrame(dt, nowMs);
  }

  function startLoop() {
    if (ctrl.disposed || ctrl.paused || document.hidden) return;
    if (reduced) {
      renderFrame(0, performance.now());
      return;
    }
    if (!rafId) {
      lastTick = 0;
      lastDraw = 0;
      fpsFrames = 0;
      fpsWindowStart = 0;
      rafId = requestAnimationFrame(loop);
    }
  }

  function stopLoop() {
    if (rafId) {
      cancelAnimationFrame(rafId);
      rafId = 0;
    }
  }

  const onVisibility = () => {
    if (document.hidden) stopLoop();
    else if (!ctrl.paused) startLoop();
  };

  const onPointerMove = (e) => {
    if (reduced || isMobile || !cfg.parallax || !cfg.parallax.enabled) return;
    const w = viewW || window.innerWidth || 1;
    const h = viewH || window.innerHeight || 1;
    targetParallaxX = Math.max(-1, Math.min(1, (e.clientX / w) * 2 - 1));
    targetParallaxY = Math.max(-1, Math.min(1, -((e.clientY / h) * 2 - 1)));
  };

  const onPointerLeave = () => {
    targetParallaxX = 0;
    targetParallaxY = 0;
  };

  const onTyping = (e) => {
    const t = e.target;
    if (!t || !(t instanceof HTMLElement)) return;
    if (!t.matches('input, textarea')) return;
    typingTargetScale = cfg.typingSlowFactor || 0.45;
    clearTimeout(typingTimer);
    typingTimer = setTimeout(() => {
      typingTargetScale = 1;
    }, 1600);
  };

  let resizeRaf = 0;
  const onResize = () => {
    cancelAnimationFrame(resizeRaf);
    resizeRaf = requestAnimationFrame(() => {
      if (ctrl.disposed) return;
      applyLayoutSize();
      if (reduced) renderFrame(0, performance.now());
    });
  };

  let ro = null;
  if (typeof ResizeObserver !== 'undefined') {
    ro = new ResizeObserver(onResize);
    ro.observe(el);
  }

  const mqReduced = window.matchMedia ? window.matchMedia('(prefers-reduced-motion: reduce)') : null;
  const onReducedChange = () => {
    reduced = prefersReducedMotion();
    if (reduced) {
      stopLoop();
      renderFrame(0, performance.now());
    } else if (!ctrl.paused && !document.hidden) {
      startLoop();
    }
  };

  window.addEventListener('resize', onResize, { passive: true });
  window.addEventListener('pointermove', onPointerMove, { passive: true });
  window.addEventListener('pointerleave', onPointerLeave, { passive: true });
  document.addEventListener('visibilitychange', onVisibility);
  document.addEventListener('input', onTyping, { passive: true });
  if (mqReduced && typeof mqReduced.addEventListener === 'function') {
    mqReduced.addEventListener('change', onReducedChange);
  }

  function cleanupWebGL() {
    stopLoop();
    cancelAnimationFrame(resizeRaf);
    clearTimeout(typingTimer);
    if (ro) ro.disconnect();
    window.removeEventListener('resize', onResize);
    window.removeEventListener('pointermove', onPointerMove);
    window.removeEventListener('pointerleave', onPointerLeave);
    document.removeEventListener('visibilitychange', onVisibility);
    document.removeEventListener('input', onTyping);
    if (mqReduced && typeof mqReduced.removeEventListener === 'function') {
      mqReduced.removeEventListener('change', onReducedChange);
    }

    coreGeo.dispose();
    coreMat.dispose();
    graticule.geometry.dispose();
    graticule.material.dispose();
    landDots.points.geometry.dispose();
    landDots.points.material.dispose();
    cities.geometry.dispose();
    cities.material.dispose();
    atmo.outer.geometry.dispose();
    atmo.outer.material.dispose();
    atmo.inner.geometry.dispose();
    atmo.inner.material.dispose();
    arcPool.pulseGeo.dispose();
    arcPool.pulseMat.dispose();
    for (const slot of arcPool.slots) {
      slot.geo.dispose();
      slot.mat.dispose();
    }
    renderer.dispose();
    if (canvas.parentNode) canvas.parentNode.removeChild(canvas);
    el.classList.remove('is-canvas-ready');
  }

  ctrl.pauseImpl = () => stopLoop();
  ctrl.resumeImpl = () => startLoop();
  ctrl.disposeImpl = cleanupWebGL;

  applyLayoutSize();
  startLoop();
}

export async function init(el, options = {}) {
  if (!el) return null;
  dispose(el);
  lastHostEl = el;

  const ctrl = {
    el,
    cfg: DEFAULT_CFG,
    paused: false,
    disposed: false,
    pauseImpl: null,
    resumeImpl: null,
    disposeImpl: null
  };
  instances.set(el, ctrl);

  const cfg = await loadConfig(options.configPath, options);
  if (ctrl.disposed) return null;
  ctrl.cfg = cfg;

  const mode = String(cfg.mode || 'webgl').toLowerCase();
  if (mode === 'static') {
    setupStaticMode(ctrl);
    return ctrl;
  }

  if (mode === 'video') {
    if (isLowSpecOrSaveData()) {
      setupStaticMode(ctrl);
    } else {
      setupVideoMode(ctrl);
    }
    return ctrl;
  }

  // mode === 'webgl'
  if (isLowSpecOrSaveData() || !canUseWebGL()) {
    setupStaticMode(ctrl);
    return ctrl;
  }

  await setupWebGLMode(ctrl);
  return ctrl;
}

export function pause(el) {
  if (el) {
    const ctrl = instances.get(el);
    if (ctrl && !ctrl.disposed) {
      ctrl.paused = true;
      if (ctrl.pauseImpl) ctrl.pauseImpl();
    }
    return;
  }
  for (const ctrl of instances.values()) {
    if (!ctrl.disposed) {
      ctrl.paused = true;
      if (ctrl.pauseImpl) ctrl.pauseImpl();
    }
  }
}

export function resume(el) {
  if (el) {
    const ctrl = instances.get(el);
    if (ctrl && !ctrl.disposed) {
      ctrl.paused = false;
      if (ctrl.resumeImpl) ctrl.resumeImpl();
    }
    return;
  }
  for (const ctrl of instances.values()) {
    if (!ctrl.disposed) {
      ctrl.paused = false;
      if (ctrl.resumeImpl) ctrl.resumeImpl();
    }
  }
}

export function dispose(el) {
  const target = el || lastHostEl;
  if (!target) {
    for (const [k, ctrl] of instances.entries()) {
      ctrl.disposed = true;
      if (ctrl.disposeImpl) ctrl.disposeImpl();
      instances.delete(k);
    }
    return;
  }
  const ctrl = instances.get(target);
  if (!ctrl) return;
  ctrl.disposed = true;
  if (ctrl.disposeImpl) ctrl.disposeImpl();
  instances.delete(target);
  if (lastHostEl === target) lastHostEl = null;
}
