/* ============================================================================
   product-video-cover.js — کاور تعاملی موشن برای ویدیوی معرفی محصول
   ----------------------------------------------------------------------------
   - الهام دقیق حرکتی از ویدیوی مرجع (pinterest-video57.mp4):
     · ذرات ریزِ ستاره‌مانند و آرام در پس‌زمینهٔ سرمه‌ای عمیق
     · دکمهٔ مرکزی پخش
     · دو دستِ رو‌به‌رو هم از گوشهٔ بالا-چپ (خطی سیمیِ کوادِ تمیز با پنهان‌کردن
       خطوط پشت) و گوشهٔ پایین-راست (سه‌بعدیِ نرم با نورپردازی لبه):
       در حالت استراحت با مچِ خم و انگشت‌های رها در لبهٔ کادر نفس می‌کشند؛
       هنگام پیشروی یا هاور موس، هم‌زمان مچ صاف شده، انگشت اشاره کشیده و
       روبه‌روی لبه‌های دکمهٔ Play قرار می‌گیرد و سپس به حالت استراحت برمی‌گردد.
   - مسیر A (پیش‌فرض): Three.js + GLTFLoader + مدل‌های محلی دست MIT + GSAP
     (با امتداد ساعد تا لبهٔ کادر، حذف قطرهای کواد با جوش مختصات، و انیمیشن
     مستقیم استخوان‌های اسکلت در هر فریم)
   - مسیر B (پشتیبان): Canvas 2D ذرات + دو دست SVG متحرک با انگشتِ بازشونده
   - حالت reduced-motion: پوستر ایستای تمیز بدون انیمیشن
   ============================================================================ */

const DEFAULT_CFG = {
  cycleDurationSec: 7.4,
  fadeOutMs: 400,
  desktopParticles: 240,
  mobileParticles: 95,
  liteDesktopParticles: 80,
  liteMobileParticles: 40,
  maxDpr: 2,
  models: {
    left: 'models/hands/left.glb',
    right: 'models/hands/right.glb'
  },
  palette: {
    bgTop: '#0B0D12',
    bgFill: '#0B0D12',
    bgBottom: '#07080B',
    wireCoral: '#DF8370',
    wireHighlight: '#F6B29E',
    solidSkin: '#A3614B',
    solidSkinShadow: '#160B09',
    solidRim: '#FFE6D2',
    accentGold: '#F59E0B',
    accentBright: '#FDE68A'
  }
};

const instances = new Map(); // el -> controller
let nextUid = 1;
let cachedThreePromise = null;
let cachedGsapPromise = null;
let cachedModelBuffersPromise = null;
let globalVisibilityBound = false;

function assetUrl(rel) {
  const clean = String(rel || '').replace(/^\/+/, '');
  const base = (typeof document !== 'undefined' && document.baseURI)
    || (typeof window !== 'undefined' && window.location && window.location.href)
    || new URL('../', import.meta.url).href;
  return new URL(clean, base).href;
}

function isReducedMotion() {
  return typeof window !== 'undefined'
    && !!window.matchMedia
    && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

function isTouchDevice() {
  return typeof window !== 'undefined'
    && ((window.matchMedia && window.matchMedia('(pointer: coarse)').matches)
      || ('ontouchstart' in window && (navigator.maxTouchPoints || 0) > 0 && window.innerWidth < 1024));
}

function detectTier() {
  if (isReducedMotion()) return 'reduced';
  if (typeof window === 'undefined' || typeof document === 'undefined') return 'reduced';

  const nav = typeof navigator !== 'undefined' ? navigator : {};
  const cores = Number(nav.hardwareConcurrency || 4);
  const mem = Number(nav.deviceMemory || 4);
  if (cores <= 1 || mem <= 1) {
    return 'lite';
  }

  try {
    const testCanvas = document.createElement('canvas');
    const gl = testCanvas.getContext('webgl2', { powerPreference: 'high-performance' })
      || testCanvas.getContext('webgl', { powerPreference: 'high-performance' });
    if (!gl) return 'lite';
    const lose = gl.getExtension('WEBGL_lose_context');
    if (lose) lose.loseContext();
    return 'webgl';
  } catch {
    return 'lite';
  }
}

function loadThreeOnce() {
  if (cachedThreePromise) return cachedThreePromise;
  cachedThreePromise = import(assetUrl('lib/three/three.cover.min.js?v=20261130-6'))
    .catch((err) => {
      cachedThreePromise = null;
      throw err;
    });
  return cachedThreePromise;
}

function loadGsapOnce(timeoutMs = 5000) {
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

    const existing = typeof document.querySelector === 'function'
      ? document.querySelector(`script[src*="gsap.min.js"]`)
      : null;
    if (existing) {
      if (window.gsap) return done(window.gsap);
      existing.addEventListener('load', () => done(window.gsap || null), { once: true });
      existing.addEventListener('error', () => done(null), { once: true });
      return;
    }

    if (!document.head || typeof document.head.appendChild !== 'function') {
      return done(null);
    }
    const s = document.createElement('script');
    s.src = src;
    s.async = true;
    s.dataset = s.dataset || {};
    s.dataset.pvcLib = 'gsap';
    s.onload = () => done(window.gsap || null);
    s.onerror = () => done(null);
    document.head.appendChild(s);
  });
  return cachedGsapPromise;
}

function ensureGlobalVisibilityListener() {
  if (globalVisibilityBound || typeof document === 'undefined') return;
  globalVisibilityBound = true;
  document.addEventListener('visibilitychange', () => reconcileActiveCovers());
  window.addEventListener('resize', () => reconcileActiveCovers(), { passive: true });
}

function reconcileActiveCovers() {
  const hidden = typeof document !== 'undefined' && document.hidden;
  const visibleEntries = [];

  for (const inst of instances.values()) {
    if (inst.disposed || inst.clicked) continue;
    if (hidden || !inst.inView) {
      inst.setPaused(true);
      continue;
    }
    const rect = inst.el.getBoundingClientRect();
    inst.lastTop = rect.top;
    visibleEntries.push(inst);
  }

  if (!visibleEntries.length) return;

  // حداکثر یک کاور در هر زمان بالای صفحه فعال باشد
  visibleEntries.sort((a, b) => {
    const aAboveFold = a.lastTop >= -a.el.clientHeight * 0.4 ? 0 : 1;
    const bAboveFold = b.lastTop >= -b.el.clientHeight * 0.4 ? 0 : 1;
    if (aAboveFold !== bAboveFold) return aAboveFold - bAboveFold;
    return Math.abs(a.lastTop - 120) - Math.abs(b.lastTop - 120);
  });

  visibleEntries.forEach((inst, idx) => {
    if (idx === 0) {
      inst.activate();
    } else {
      inst.setPaused(true);
    }
  });
}

/* ============================================================================
   ابزار هندسهٔ دست GLB: امتداد ساعد + حذف قطرهای کواد + انیمیشن استخوان
   ============================================================================ */

function buildSpatialVertexMap(posAttr) {
  const vertCount = posAttr.count;
  const uniqueMap = new Map();
  const vertToUnique = new Int32Array(vertCount);
  for (let i = 0; i < vertCount; i++) {
    const rx = Math.round(posAttr.getX(i) * 100000);
    const ry = Math.round(posAttr.getY(i) * 100000);
    const rz = Math.round(posAttr.getZ(i) * 100000);
    const key = `${rx}_${ry}_${rz}`;
    let u = uniqueMap.get(key);
    if (u === undefined) {
      u = i;
      uniqueMap.set(key, i);
    }
    vertToUnique[i] = u;
  }
  return vertToUnique;
}

/**
 * نرمال‌های هموار را با جوش‌دادن راس‌های هم‌مکان روی درزهای UV محاسبه می‌کند
 * تا سطح دست سه‌بعدی کاملاً نرم و عاری از لبه‌های چندضلعی دیده شود.
 */
function computeWeldedSmoothNormals(THREE, geo) {
  const posAttr = geo.attributes.position;
  const indexAttr = geo.index;
  const v2u = buildSpatialVertexMap(posAttr);
  const vertCount = posAttr.count;
  const accum = new Float32Array(vertCount * 3);

  const pA = new THREE.Vector3();
  const pB = new THREE.Vector3();
  const pC = new THREE.Vector3();
  const e1 = new THREE.Vector3();
  const e2 = new THREE.Vector3();
  const fn = new THREE.Vector3();

  if (indexAttr) {
    const idx = indexAttr.array;
    for (let t = 0; t < idx.length; t += 3) {
      const a = idx[t];
      const b = idx[t + 1];
      const c = idx[t + 2];
      pA.fromBufferAttribute(posAttr, a);
      pB.fromBufferAttribute(posAttr, b);
      pC.fromBufferAttribute(posAttr, c);
      e1.subVectors(pB, pA);
      e2.subVectors(pC, pA);
      fn.crossVectors(e1, e2);
      for (const vi of [a, b, c]) {
        const u = v2u[vi];
        accum[u * 3] += fn.x;
        accum[u * 3 + 1] += fn.y;
        accum[u * 3 + 2] += fn.z;
      }
    }
  }

  const norms = new Float32Array(vertCount * 3);
  for (let i = 0; i < vertCount; i++) {
    const u = v2u[i];
    let nx = accum[u * 3];
    let ny = accum[u * 3 + 1];
    let nz = accum[u * 3 + 2];
    const len = Math.sqrt(nx * nx + ny * ny + nz * nz);
    if (len > 1e-9) {
      nx /= len;
      ny /= len;
      nz /= len;
    } else {
      nx = 0;
      ny = 1;
      nz = 0;
    }
    norms[i * 3] = nx;
    norms[i * 3 + 1] = ny;
    norms[i * 3 + 2] = nz;
  }
  geo.setAttribute('normal', new THREE.BufferAttribute(norms, 3));
}

/**
 * یک مرحله تقسیم زیرسطحی Loop روی هندسهٔ اسکین‌شده و جوش‌خورده انجام می‌دهد
 * تا دست سه‌بعدی راست همانند تصویر مرجع کاملاً صاف و مخملی رندر شود.
 */
function subdivideLoopSkinned(THREE, srcGeo) {
  const posAttr = srcGeo.attributes.position;
  const sIdxAttr = srcGeo.attributes.skinIndex;
  const sWgtAttr = srcGeo.attributes.skinWeight;
  const idxAttr = srcGeo.index;
  if (!posAttr || !sIdxAttr || !sWgtAttr || !idxAttr) {
    return srcGeo.clone();
  }

  const v2u = buildSpatialVertexMap(posAttr);
  const origVertCount = posAttr.count;
  const idxArr = idxAttr.array;
  const triCount = (idxArr.length / 3) | 0;

  const uniqueVerts = [];
  const uToCompact = new Map();
  for (let i = 0; i < origVertCount; i++) {
    const u = v2u[i];
    if (!uToCompact.has(u)) {
      uToCompact.set(u, uniqueVerts.length);
      uniqueVerts.push(u);
    }
  }
  const uCount = uniqueVerts.length;
  const neighbors = Array.from({ length: uCount }, () => new Set());
  const edgeMap = new Map();
  const getC = (vi) => uToCompact.get(v2u[vi]);

  for (let t = 0; t < triCount; t++) {
    const ia = idxArr[t * 3];
    const ib = idxArr[t * 3 + 1];
    const ic = idxArr[t * 3 + 2];
    const ca = getC(ia);
    const cb = getC(ib);
    const cc = getC(ic);
    neighbors[ca].add(cb); neighbors[ca].add(cc);
    neighbors[cb].add(ca); neighbors[cb].add(cc);
    neighbors[cc].add(ca); neighbors[cc].add(cb);

    for (const [e0, e1, opp] of [[ca, cb, cc], [cb, cc, ca], [cc, ca, cb]]) {
      const k = e0 < e1 ? `${e0}_${e1}` : `${e1}_${e0}`;
      let rec = edgeMap.get(k);
      if (!rec) {
        rec = { a: Math.min(e0, e1), b: Math.max(e0, e1), opp: [] };
        edgeMap.set(k, rec);
      }
      rec.opp.push(opp);
    }
  }

  const newEvenPos = new Float32Array(uCount * 3);
  for (let cu = 0; cu < uCount; cu++) {
    const u = uniqueVerts[cu];
    const px = posAttr.getX(u);
    const py = posAttr.getY(u);
    const pz = posAttr.getZ(u);
    const boundaryNeighbors = [];
    for (const nb of neighbors[cu]) {
      const k = cu < nb ? `${cu}_${nb}` : `${nb}_${cu}`;
      const rec = edgeMap.get(k);
      if (rec && rec.opp.length < 2) boundaryNeighbors.push(nb);
    }
    if (boundaryNeighbors.length >= 2) {
      const b0 = uniqueVerts[boundaryNeighbors[0]];
      const b1 = uniqueVerts[boundaryNeighbors[1]];
      newEvenPos[cu * 3] = 0.75 * px + 0.125 * (posAttr.getX(b0) + posAttr.getX(b1));
      newEvenPos[cu * 3 + 1] = 0.75 * py + 0.125 * (posAttr.getY(b0) + posAttr.getY(b1));
      newEvenPos[cu * 3 + 2] = 0.75 * pz + 0.125 * (posAttr.getZ(b0) + posAttr.getZ(b1));
    } else {
      const n = neighbors[cu].size;
      const beta = n === 3
        ? 3 / 16
        : (n > 3 ? (5 / 8 - Math.pow(3 / 8 + 0.25 * Math.cos((2 * Math.PI) / n), 2)) / n : 0);
      let sx = 0;
      let sy = 0;
      let sz = 0;
      for (const nb of neighbors[cu]) {
        const nu = uniqueVerts[nb];
        sx += posAttr.getX(nu);
        sy += posAttr.getY(nu);
        sz += posAttr.getZ(nu);
      }
      const wSelf = 1 - n * beta;
      newEvenPos[cu * 3] = wSelf * px + beta * sx;
      newEvenPos[cu * 3 + 1] = wSelf * py + beta * sy;
      newEvenPos[cu * 3 + 2] = wSelf * pz + beta * sz;
    }
  }

  const edgeVertIdx = new Map();
  const oddPos = [];
  const oddSIdx = [];
  const oddSWgt = [];

  for (const [k, rec] of edgeMap.entries()) {
    const ua = uniqueVerts[rec.a];
    const ub = uniqueVerts[rec.b];
    let x;
    let y;
    let z;
    if (rec.opp.length === 2) {
      const uc = uniqueVerts[rec.opp[0]];
      const ud = uniqueVerts[rec.opp[1]];
      x = 0.375 * (posAttr.getX(ua) + posAttr.getX(ub)) + 0.125 * (posAttr.getX(uc) + posAttr.getX(ud));
      y = 0.375 * (posAttr.getY(ua) + posAttr.getY(ub)) + 0.125 * (posAttr.getY(uc) + posAttr.getY(ud));
      z = 0.375 * (posAttr.getZ(ua) + posAttr.getZ(ub)) + 0.125 * (posAttr.getZ(uc) + posAttr.getZ(ud));
    } else {
      x = 0.5 * (posAttr.getX(ua) + posAttr.getX(ub));
      y = 0.5 * (posAttr.getY(ua) + posAttr.getY(ub));
      z = 0.5 * (posAttr.getZ(ua) + posAttr.getZ(ub));
    }
    const newVi = uCount + oddPos.length / 3;
    edgeVertIdx.set(k, newVi);
    oddPos.push(x, y, z);

    const wMap = new Map();
    for (const srcV of [ua, ub]) {
      const idxs = [sIdxAttr.getX(srcV), sIdxAttr.getY(srcV), sIdxAttr.getZ(srcV), sIdxAttr.getW(srcV)];
      const wgts = [sWgtAttr.getX(srcV), sWgtAttr.getY(srcV), sWgtAttr.getZ(srcV), sWgtAttr.getW(srcV)];
      for (let j = 0; j < 4; j++) {
        const w = wgts[j] * 0.5;
        if (w > 1e-6) wMap.set(idxs[j], (wMap.get(idxs[j]) || 0) + w);
      }
    }
    const pairs = [...wMap.entries()].sort((a, b) => b[1] - a[1]).slice(0, 4);
    const wSum = pairs.reduce((s, p) => s + p[1], 0) || 1;
    for (let j = 0; j < 4; j++) {
      oddSIdx.push(pairs[j] ? pairs[j][0] : 0);
      oddSWgt.push(pairs[j] ? pairs[j][1] / wSum : 0);
    }
  }

  const totalVerts = uCount + oddPos.length / 3;
  const outPos = new Float32Array(totalVerts * 3);
  const outSIdx = new Uint16Array(totalVerts * 4);
  const outSWgt = new Float32Array(totalVerts * 4);
  outPos.set(newEvenPos, 0);
  outPos.set(oddPos, uCount * 3);

  for (let cu = 0; cu < uCount; cu++) {
    const u = uniqueVerts[cu];
    outSIdx[cu * 4] = sIdxAttr.getX(u);
    outSIdx[cu * 4 + 1] = sIdxAttr.getY(u);
    outSIdx[cu * 4 + 2] = sIdxAttr.getZ(u);
    outSIdx[cu * 4 + 3] = sIdxAttr.getW(u);
    outSWgt[cu * 4] = sWgtAttr.getX(u);
    outSWgt[cu * 4 + 1] = sWgtAttr.getY(u);
    outSWgt[cu * 4 + 2] = sWgtAttr.getZ(u);
    outSWgt[cu * 4 + 3] = sWgtAttr.getW(u);
  }
  outSIdx.set(oddSIdx, uCount * 4);
  outSWgt.set(oddSWgt, uCount * 4);

  const outIdx = new Uint32Array(triCount * 4 * 3);
  let wp = 0;
  for (let t = 0; t < triCount; t++) {
    const a = getC(idxArr[t * 3]);
    const b = getC(idxArr[t * 3 + 1]);
    const c = getC(idxArr[t * 3 + 2]);
    const eab = edgeVertIdx.get(a < b ? `${a}_${b}` : `${b}_${a}`);
    const ebc = edgeVertIdx.get(b < c ? `${b}_${c}` : `${c}_${b}`);
    const eca = edgeVertIdx.get(c < a ? `${c}_${a}` : `${a}_${c}`);
    outIdx[wp++] = a; outIdx[wp++] = eab; outIdx[wp++] = eca;
    outIdx[wp++] = eab; outIdx[wp++] = b; outIdx[wp++] = ebc;
    outIdx[wp++] = eca; outIdx[wp++] = ebc; outIdx[wp++] = c;
    outIdx[wp++] = eab; outIdx[wp++] = ebc; outIdx[wp++] = eca;
  }

  const outGeo = new THREE.BufferGeometry();
  outGeo.setAttribute('position', new THREE.BufferAttribute(outPos, 3));
  outGeo.setAttribute('skinIndex', new THREE.BufferAttribute(outSIdx, 4));
  outGeo.setAttribute('skinWeight', new THREE.BufferAttribute(outSWgt, 4));
  outGeo.setIndex(new THREE.BufferAttribute(outIdx, 1));
  computeWeldedSmoothNormals(THREE, outGeo);
  return outGeo;
}

/**
 * درپوشِ بالاییِ مچ (۱۸ مثلثِ انتهایی) را حذف کرده و ۱۴ حلقهٔ کوادِ پیوسته
 * را هم‌راستا با شیب مچ اکسترود می‌کند تا ساعد بدون پله از لبه‌های کادر خارج شود.
 */
function extendForearmGeometry(THREE, srcGeo, wristSkinIndex, tiltX = 0) {
  const posAttr = srcGeo.attributes.position;
  const indexAttr = srcGeo.index;
  const skinIdxAttr = srcGeo.attributes.skinIndex;
  const skinWgtAttr = srcGeo.attributes.skinWeight;
  const uvAttr = srcGeo.attributes.uv;

  if (!indexAttr || !posAttr || !skinIdxAttr || !skinWgtAttr) {
    return srcGeo.clone();
  }

  const v2u = buildSpatialVertexMap(posAttr);
  const idxArr = indexAttr.array;
  const triCount = (idxArr.length / 3) | 0;

  const pA = new THREE.Vector3();
  const pB = new THREE.Vector3();
  const pC = new THREE.Vector3();
  const e1 = new THREE.Vector3();
  const e2 = new THREE.Vector3();
  const fn = new THREE.Vector3();

  const keptIndices = [];
  const edgeCounts = new Map();
  const edgeHalf = new Map();

  for (let t = 0; t < triCount; t++) {
    const a = idxArr[t * 3];
    const b = idxArr[t * 3 + 1];
    const c = idxArr[t * 3 + 2];

    pA.fromBufferAttribute(posAttr, a);
    pB.fromBufferAttribute(posAttr, b);
    pC.fromBufferAttribute(posAttr, c);
    e1.subVectors(pB, pA);
    e2.subVectors(pC, pA);
    fn.crossVectors(e1, e2);
    const len = fn.length();
    const minY = Math.min(pA.y, pB.y, pC.y);
    const ny = len > 1e-9 ? fn.y / len : 0;

    // ۱۸ مثلثِ درپوشِ صاف روی سر مچ را حذف کن
    if (ny > 0.72 && minY > 0.062) {
      continue;
    }

    keptIndices.push(a, b, c);
    const pairs = [[a, b], [b, c], [c, a]];
    for (let k = 0; k < 3; k++) {
      const u0 = v2u[pairs[k][0]];
      const u1 = v2u[pairs[k][1]];
      const key = u0 < u1 ? `${u0}_${u1}` : `${u1}_${u0}`;
      edgeCounts.set(key, (edgeCounts.get(key) || 0) + 1);
      edgeHalf.set(key, [u0, u1]);
    }
  }

  const nextMap = new Map();
  let startVert = -1;
  for (const [key, cnt] of edgeCounts.entries()) {
    if (cnt === 1) {
      const [u0, u1] = edgeHalf.get(key);
      // جهت معکوسِ نصف‌البهٔ بدنه تا پیچش مثلث‌های جدید با بدنه هم‌جهت شود
      nextMap.set(u1, u0);
      if (startVert < 0) startVert = u1;
    }
  }

  const ring = [];
  if (startVert >= 0) {
    let cur = startVert;
    const seen = new Set();
    while (cur !== undefined && !seen.has(cur) && ring.length < 64) {
      seen.add(cur);
      ring.push(cur);
      cur = nextMap.get(cur);
    }
  }

  // کپی آرایه‌های پایه و افزودن ۱۴ حلقهٔ منظمِ ساعد
  const origVertCount = posAttr.count;
  const ringLen = ring.length;
  const ringsSpec = [];
  for (let i = 1; i <= 14; i++) {
    const t = i / 14;
    ringsSpec.push({
      dy: 0.017 * i + 0.0011 * i * i,
      yFlat: Math.min(1.0, i * 0.35),
      sc: 1.0 + t * 0.25
    });
  }

  const extraVertCount = ringLen >= 3 ? ringsSpec.length * ringLen : 0;
  const totalVerts = origVertCount + extraVertCount;

  const newPos = new Float32Array(totalVerts * 3);
  const newSkinIdx = new Uint16Array(totalVerts * 4);
  const newSkinWgt = new Float32Array(totalVerts * 4);
  const newUv = uvAttr ? new Float32Array(totalVerts * 2) : null;

  for (let i = 0; i < origVertCount; i++) {
    newPos[i * 3] = posAttr.getX(i);
    newPos[i * 3 + 1] = posAttr.getY(i);
    newPos[i * 3 + 2] = posAttr.getZ(i);

    newSkinIdx[i * 4] = skinIdxAttr.getX(i);
    newSkinIdx[i * 4 + 1] = skinIdxAttr.getY(i);
    newSkinIdx[i * 4 + 2] = skinIdxAttr.getZ(i);
    newSkinIdx[i * 4 + 3] = skinIdxAttr.getW(i);

    newSkinWgt[i * 4] = skinWgtAttr.getX(i);
    newSkinWgt[i * 4 + 1] = skinWgtAttr.getY(i);
    newSkinWgt[i * 4 + 2] = skinWgtAttr.getZ(i);
    newSkinWgt[i * 4 + 3] = skinWgtAttr.getW(i);

    if (newUv && uvAttr) {
      newUv[i * 2] = uvAttr.getX(i);
      newUv[i * 2 + 1] = uvAttr.getY(i);
    }
  }

  if (extraVertCount > 0) {
    let cx = 0;
    let cy = 0;
    let cz = 0;
    for (let k = 0; k < ringLen; k++) {
      const vi = ring[k];
      cx += posAttr.getX(vi);
      cy += posAttr.getY(vi);
      cz += posAttr.getZ(vi);
    }
    cx /= ringLen;
    cy /= ringLen;
    cz /= ringLen;

    // هموارسازی ملایم حلقهٔ پایه تا مچ بدون پله به ساعدِ استوانه‌ای تبدیل شود
    let sm = ring.map((vi) => [posAttr.getX(vi), posAttr.getY(vi), posAttr.getZ(vi)]);
    for (let pass = 0; pass < 3; pass++) {
      sm = sm.map((p, k) => {
        const a = sm[(k - 1 + ringLen) % ringLen];
        const b = sm[(k + 1) % ringLen];
        return [
          0.5 * p[0] + 0.25 * (a[0] + b[0]),
          0.5 * p[1] + 0.25 * (a[1] + b[1]),
          0.5 * p[2] + 0.25 * (a[2] + b[2])
        ];
      });
    }

    let prevRing = ring.slice();
    let writeCursor = origVertCount;

    for (let r = 0; r < ringsSpec.length; r++) {
      const { dy, yFlat, sc } = ringsSpec[r];
      const dxShift = tiltX * dy;
      const blend = Math.min(1, (r + 1) / 3);
      const nextRing = new Array(ringLen);

      for (let k = 0; k < ringLen; k++) {
        const baseIdx = ring[k];
        const x0 = posAttr.getX(baseIdx) * (1 - blend) + sm[k][0] * blend;
        const y0 = posAttr.getY(baseIdx) * (1 - blend) + sm[k][1] * blend;
        const z0 = posAttr.getZ(baseIdx) * (1 - blend) + sm[k][2] * blend;

        const ni = writeCursor++;
        newPos[ni * 3] = cx + (x0 - cx) * sc + dxShift;
        newPos[ni * 3 + 1] = y0 * (1 - yFlat) + cy * yFlat + dy;
        newPos[ni * 3 + 2] = cz + (z0 - cz) * sc;

        newSkinIdx[ni * 4] = wristSkinIndex;
        newSkinIdx[ni * 4 + 1] = 0;
        newSkinIdx[ni * 4 + 2] = 0;
        newSkinIdx[ni * 4 + 3] = 0;

        newSkinWgt[ni * 4] = 1.0;
        newSkinWgt[ni * 4 + 1] = 0;
        newSkinWgt[ni * 4 + 2] = 0;
        newSkinWgt[ni * 4 + 3] = 0;

        if (newUv && uvAttr) {
          newUv[ni * 2] = uvAttr.getX(baseIdx);
          newUv[ni * 2 + 1] = uvAttr.getY(baseIdx);
        }
        nextRing[k] = ni;
      }

      for (let k = 0; k < ringLen; k++) {
        const a0 = prevRing[k];
        const b0 = prevRing[(k + 1) % ringLen];
        const a1 = nextRing[k];
        const b1 = nextRing[(k + 1) % ringLen];
        keptIndices.push(a0, b0, b1, a0, b1, a1);
      }
      prevRing = nextRing;
    }
  }

  const outGeo = new THREE.BufferGeometry();
  outGeo.setAttribute('position', new THREE.BufferAttribute(newPos, 3));
  outGeo.setAttribute('skinIndex', new THREE.BufferAttribute(newSkinIdx, 4));
  outGeo.setAttribute('skinWeight', new THREE.BufferAttribute(newSkinWgt, 4));
  if (newUv) outGeo.setAttribute('uv', new THREE.BufferAttribute(newUv, 2));
  outGeo.setIndex(keptIndices);
  computeWeldedSmoothNormals(THREE, outGeo);
  return outGeo;
}

function buildQuadNonIndexedGeometry(THREE, srcGeo, tipModelPos) {
  const posAttr = srcGeo.attributes.position;
  const indexAttr = srcGeo.index;
  const edgeTris = new Map();

  if (indexAttr) {
    const v2u = buildSpatialVertexMap(posAttr);
    const idxArr = indexAttr.array;
    const triCount = (idxArr.length / 3) | 0;
    const normals = new Float32Array(triCount * 3);

    const pA = new THREE.Vector3();
    const pB = new THREE.Vector3();
    const pC = new THREE.Vector3();
    const u = new THREE.Vector3();
    const v = new THREE.Vector3();
    const n = new THREE.Vector3();

    for (let t = 0; t < triCount; t++) {
      const a = idxArr[t * 3];
      const b = idxArr[t * 3 + 1];
      const c = idxArr[t * 3 + 2];
      pA.fromBufferAttribute(posAttr, a);
      pB.fromBufferAttribute(posAttr, b);
      pC.fromBufferAttribute(posAttr, c);
      u.subVectors(pB, pA);
      v.subVectors(pC, pA);
      n.crossVectors(u, v).normalize();
      normals[t * 3] = n.x;
      normals[t * 3 + 1] = n.y;
      normals[t * 3 + 2] = n.z;

      const pairs = [[a, b], [b, c], [c, a]];
      for (let k = 0; k < 3; k++) {
        const u0 = v2u[pairs[k][0]];
        const u1 = v2u[pairs[k][1]];
        const key = u0 < u1 ? `${u0}_${u1}` : `${u1}_${u0}`;
        let list = edgeTris.get(key);
        if (!list) {
          list = [];
          edgeTris.set(key, list);
        }
        list.push(t);
      }
    }

    const diagEdges = new Set();
    const dist = (i0, i1) => {
      const dx = posAttr.getX(i0) - posAttr.getX(i1);
      const dy = posAttr.getY(i0) - posAttr.getY(i1);
      const dz = posAttr.getZ(i0) - posAttr.getZ(i1);
      return Math.sqrt(dx * dx + dy * dy + dz * dz);
    };

    for (const [key, tris] of edgeTris.entries()) {
      if (tris.length !== 2) continue;
      const t0 = tris[0];
      const t1 = tris[1];
      const dot = normals[t0 * 3] * normals[t1 * 3]
        + normals[t0 * 3 + 1] * normals[t1 * 3 + 1]
        + normals[t0 * 3 + 2] * normals[t1 * 3 + 2];
      if (dot <= 0.72) continue;

      const sep = key.indexOf('_');
      const e0 = Number(key.slice(0, sep));
      const e1 = Number(key.slice(sep + 1));
      const el = dist(e0, e1);

      let outerSum = 0;
      let outerCount = 0;
      for (const t of tris) {
        const a = idxArr[t * 3];
        const b = idxArr[t * 3 + 1];
        const c = idxArr[t * 3 + 2];
        const pairs = [[a, b], [b, c], [c, a]];
        for (const [p0, p1] of pairs) {
          const u0 = v2u[p0];
          const u1 = v2u[p1];
          const k2 = u0 < u1 ? `${u0}_${u1}` : `${u1}_${u0}`;
          if (k2 === key) continue;
          outerSum += dist(p0, p1);
          outerCount++;
        }
      }
      if (outerCount > 0 && el > (outerSum / outerCount) * 1.12) {
        diagEdges.add(key);
      }
    }

    const nonIdx = srcGeo.toNonIndexed();
    const nPos = nonIdx.attributes.position;
    const vertCount = nPos.count;
    const baryArr = new Float32Array(vertCount * 3);
    const maskArr = new Float32Array(vertCount * 3);
    const metaArr = new Float32Array(vertCount * 2); // x: tipGlow, y: armFade

    const keepKey = (i0, i1) => {
      const u0 = v2u[i0];
      const u1 = v2u[i1];
      const k = u0 < u1 ? `${u0}_${u1}` : `${u1}_${u0}`;
      return diagEdges.has(k) ? 0.0 : 1.0;
    };

    for (let t = 0; t < triCount; t++) {
      const a = idxArr[t * 3];
      const b = idxArr[t * 3 + 1];
      const c = idxArr[t * 3 + 2];
      // اضلاع روبه‌رو: v0->(b,c), v1->(c,a), v2->(a,b)
      const m0 = keepKey(b, c);
      const m1 = keepKey(c, a);
      const m2 = keepKey(a, b);

      for (let k = 0; k < 3; k++) {
        const vi = t * 3 + k;
        baryArr[vi * 3] = k === 0 ? 1 : 0;
        baryArr[vi * 3 + 1] = k === 1 ? 1 : 0;
        baryArr[vi * 3 + 2] = k === 2 ? 1 : 0;

        maskArr[vi * 3] = m0;
        maskArr[vi * 3 + 1] = m1;
        maskArr[vi * 3 + 2] = m2;

        const vx = nPos.getX(vi);
        const vy = nPos.getY(vi);
        const vz = nPos.getZ(vi);
        const dx = vx - tipModelPos.x;
        const dy = vy - tipModelPos.y;
        const dz = vz - tipModelPos.z;
        const dTip = Math.sqrt(dx * dx + dy * dy + dz * dz);
        const tipGlow = Math.max(0, Math.min(1, 1 - dTip / 0.052));
        // محوشدن بسیار نرم فقط در انتهای دورِ ساعد بیرون از کادر
        const armFade = vy < 0.24 ? 1.0 : Math.max(0.05, Math.min(1, (0.45 - vy) / 0.21));
        metaArr[vi * 2] = tipGlow;
        metaArr[vi * 2 + 1] = armFade;
      }
    }

    nonIdx.setAttribute('aBary', new THREE.BufferAttribute(baryArr, 3));
    nonIdx.setAttribute('aEdgeMask', new THREE.BufferAttribute(maskArr, 3));
    nonIdx.setAttribute('aHandMeta', new THREE.BufferAttribute(metaArr, 2));
    return nonIdx;
  }

  return srcGeo.clone();
}

/**
 * ویژگی aHandMeta را بدون شکستن ایندکس‌ها روی هندسهٔ نرم‌شدهٔ دست راست قرار می‌دهد
 * تا سایه‌زنی مخملی با نرمال‌های جوش‌خورده کاملاً حفظ شود.
 */
function attachHandMetaAttributes(THREE, geo, tipModelPos) {
  const pos = geo.attributes.position;
  const vertCount = pos.count;
  const metaArr = new Float32Array(vertCount * 2);
  for (let i = 0; i < vertCount; i++) {
    const vx = pos.getX(i);
    const vy = pos.getY(i);
    const vz = pos.getZ(i);
    const dx = vx - tipModelPos.x;
    const dy = vy - tipModelPos.y;
    const dz = vz - tipModelPos.z;
    const dTip = Math.sqrt(dx * dx + dy * dy + dz * dz);
    const tipGlow = Math.max(0, Math.min(1, 1 - dTip / 0.068));
    const armFade = vy < 0.02 ? 1.0 : Math.max(0.08, Math.min(1, (0.36 - vy) / 0.34));
    metaArr[i * 2] = tipGlow;
    metaArr[i * 2 + 1] = armFade;
  }
  geo.setAttribute('aHandMeta', new THREE.BufferAttribute(metaArr, 2));
  return geo;
}

/**
 * سلسله‌مراتب واقعی استخوان‌های دست را می‌سازد و دو حالت دقیق
 * استراحت (انگشتان خم و آویزان) و کشش (انگشت اشاره صاف به سمت دکمه)
 * را محاسبه می‌کند تا در هر فریم با slerp پویا درون‌یابی شوند.
 */
function setupHandSkeletonAnimator(THREE, rootScene, isLeft) {
  rootScene.updateMatrixWorld(true);
  const byName = new Map();
  let skinnedMesh = null;

  rootScene.traverse((obj) => {
    if (obj.isBone && obj.name) byName.set(obj.name, obj);
    if (obj.isSkinnedMesh && !skinnedMesh) skinnedMesh = obj;
  });

  const fingerDefs = [
    ['wrist', 'thumb-metacarpal', 'thumb-phalanx-proximal', 'thumb-phalanx-distal', 'thumb-tip'],
    ['wrist', 'index-finger-metacarpal', 'index-finger-phalanx-proximal', 'index-finger-phalanx-intermediate', 'index-finger-phalanx-distal', 'index-finger-tip'],
    ['wrist', 'middle-finger-metacarpal', 'middle-finger-phalanx-proximal', 'middle-finger-phalanx-intermediate', 'middle-finger-phalanx-distal', 'middle-finger-tip'],
    ['wrist', 'ring-finger-metacarpal', 'ring-finger-phalanx-proximal', 'ring-finger-phalanx-intermediate', 'ring-finger-phalanx-distal', 'ring-finger-tip'],
    ['wrist', 'pinky-finger-metacarpal', 'pinky-finger-phalanx-proximal', 'pinky-finger-phalanx-intermediate', 'pinky-finger-phalanx-distal', 'pinky-finger-tip']
  ];

  for (const chain of fingerDefs) {
    for (let i = 0; i < chain.length - 1; i++) {
      const parent = byName.get(chain[i]);
      const child = byName.get(chain[i + 1]);
      if (parent && child && child.parent !== parent) {
        parent.attach(child);
      }
    }
  }
  rootScene.updateMatrixWorld(true);

  const wristBone = byName.get('wrist');
  let wristSkinIndex = 0;
  if (skinnedMesh && skinnedMesh.skeleton && wristBone) {
    const idx = skinnedMesh.skeleton.bones.indexOf(wristBone);
    if (idx >= 0) wristSkinIndex = idx;
  }

  // ذخیره کواترنیون پایه پیش از پوزینگ
  const animBoneNames = [];
  const bindQuats = new Map();
  for (const chain of fingerDefs) {
    for (let i = 1; i < chain.length - 1; i++) {
      const bn = chain[i];
      const b = byName.get(bn);
      if (b && !bindQuats.has(bn)) {
        animBoneNames.push(bn);
        bindQuats.set(bn, b.quaternion.clone());
      }
    }
  }

  const resetToBind = () => {
    for (const bn of animBoneNames) {
      const b = byName.get(bn);
      if (b) b.quaternion.copy(bindQuats.get(bn));
    }
    rootScene.updateMatrixWorld(true);
  };

  const rotateInModelSpace = (boneName, axisArr, angle) => {
    const bone = byName.get(boneName);
    if (!bone || !bone.parent || Math.abs(angle) < 1e-5) return;
    rootScene.updateMatrixWorld(true);
    const parentWorldQ = new THREE.Quaternion();
    const handWorldQ = new THREE.Quaternion();
    bone.parent.getWorldQuaternion(parentWorldQ);
    rootScene.getWorldQuaternion(handWorldQ);

    const axisWorld = new THREE.Vector3(axisArr[0], axisArr[1], axisArr[2])
      .normalize()
      .applyQuaternion(handWorldQ);
    const axisLocal = axisWorld.applyQuaternion(parentWorldQ.invert()).normalize();
    const dq = new THREE.Quaternion().setFromAxisAngle(axisLocal, angle);
    bone.quaternion.premultiply(dq);
  };

  const s = isLeft ? 1 : -1;

  // پوز ۱: حالت استراحت (تمام انگشتانِ دست چپ آزادانه خم رو به پایین در لبه کادر)
  resetToBind();
  if (isLeft) {
    rotateInModelSpace('thumb-metacarpal', [1, 0, 0], -0.45);
    rotateInModelSpace('thumb-metacarpal', [0, 1, 0], -0.25);
    rotateInModelSpace('thumb-phalanx-proximal', [0.1, 0.4, 0.9], 0.40);
    rotateInModelSpace('thumb-phalanx-distal', [0, 0.3, 0.95], 0.40);
    rotateInModelSpace('index-finger-phalanx-proximal', [0, 0, s], 0.56);
    rotateInModelSpace('index-finger-phalanx-intermediate', [0, 0, s], 0.65);
    rotateInModelSpace('index-finger-phalanx-distal', [0, 0, s], 0.38);
    rotateInModelSpace('middle-finger-phalanx-proximal', [0, 0, s], 0.66);
    rotateInModelSpace('middle-finger-phalanx-intermediate', [0, 0, s], 0.76);
    rotateInModelSpace('middle-finger-phalanx-distal', [0, 0, s], 0.44);
    rotateInModelSpace('ring-finger-phalanx-proximal', [0, 0, s], 0.75);
    rotateInModelSpace('ring-finger-phalanx-intermediate', [0, 0, s], 0.84);
    rotateInModelSpace('ring-finger-phalanx-distal', [0, 0, s], 0.48);
    rotateInModelSpace('pinky-finger-phalanx-proximal', [0, 0, s], 0.84);
    rotateInModelSpace('pinky-finger-phalanx-intermediate', [0, 0, s], 0.88);
    rotateInModelSpace('pinky-finger-phalanx-distal', [0, 0, s], 0.50);
  } else {
    rotateInModelSpace('thumb-metacarpal', [1, 0, 0], -0.82);
    rotateInModelSpace('thumb-metacarpal', [0, -1, 0], 0.58);
    rotateInModelSpace('thumb-phalanx-proximal', [0, -0.4, -0.9], 0.95);
    rotateInModelSpace('thumb-phalanx-distal', [0, -0.25, -0.95], 0.85);
    rotateInModelSpace('index-finger-phalanx-proximal', [0, 0, s], 0.34);
    rotateInModelSpace('index-finger-phalanx-intermediate', [0, 0, s], 0.45);
    rotateInModelSpace('index-finger-phalanx-distal', [0, 0, s], 0.30);
    rotateInModelSpace('middle-finger-phalanx-proximal', [0, 0, s], 0.85);
    rotateInModelSpace('middle-finger-phalanx-intermediate', [0, 0, s], 0.98);
    rotateInModelSpace('middle-finger-phalanx-distal', [0, 0, s], 0.60);
    rotateInModelSpace('ring-finger-phalanx-proximal', [0, 0, s], 1.25);
    rotateInModelSpace('ring-finger-phalanx-intermediate', [0, 0, s], 1.35);
    rotateInModelSpace('ring-finger-phalanx-distal', [0, 0, s], 0.80);
    rotateInModelSpace('pinky-finger-phalanx-proximal', [0, 0, s], 1.35);
    rotateInModelSpace('pinky-finger-phalanx-intermediate', [0, 0, s], 1.38);
    rotateInModelSpace('pinky-finger-phalanx-distal', [0, 0, s], 0.85);
  }
  rootScene.updateMatrixWorld(true);
  const restQuats = new Map();
  for (const bn of animBoneNames) {
    restQuats.set(bn, byName.get(bn).quaternion.clone());
  }

  // پوز ۲: حالت کشش دقیق مطابق تصویر مرجع (شست با قوس C در چپ، اشاره صاف به مرکز)
  resetToBind();
  if (isLeft) {
    rotateInModelSpace('thumb-metacarpal', [1, 0, 0], -0.58);
    rotateInModelSpace('thumb-metacarpal', [0, 1, 0], -0.35);
    rotateInModelSpace('thumb-metacarpal', [0, 0, 1], 0.16);
    rotateInModelSpace('thumb-phalanx-proximal', [0.1, 0.4, 0.9], 0.46);
    rotateInModelSpace('thumb-phalanx-distal', [0, 0.3, 0.95], 0.56);

    rotateInModelSpace('index-finger-metacarpal', [0, 0, s], -0.04);
    rotateInModelSpace('index-finger-phalanx-proximal', [0, 0, s], 0.03);
    rotateInModelSpace('index-finger-phalanx-intermediate', [0, 0, s], 0.14);
    rotateInModelSpace('index-finger-phalanx-distal', [0, 0, s], 0.11);

    rotateInModelSpace('middle-finger-phalanx-proximal', [0, 0, s], 0.72);
    rotateInModelSpace('middle-finger-phalanx-intermediate', [0, 0, s], 0.95);
    rotateInModelSpace('middle-finger-phalanx-distal', [0, 0, s], 0.54);

    rotateInModelSpace('ring-finger-phalanx-proximal', [0, 0, s], 0.90);
    rotateInModelSpace('ring-finger-phalanx-intermediate', [0, 0, s], 1.04);
    rotateInModelSpace('ring-finger-phalanx-distal', [0, 0, s], 0.60);

    rotateInModelSpace('pinky-finger-phalanx-proximal', [0, 0, s], 1.02);
    rotateInModelSpace('pinky-finger-phalanx-intermediate', [0, 0, s], 1.08);
    rotateInModelSpace('pinky-finger-phalanx-distal', [0, 0, s], 0.62);
  } else {
    rotateInModelSpace('thumb-metacarpal', [1, 0, 0], -0.78);
    rotateInModelSpace('thumb-metacarpal', [0, -1, 0], 0.58);
    rotateInModelSpace('thumb-phalanx-proximal', [0, -0.4, -0.9], 0.98);
    rotateInModelSpace('thumb-phalanx-distal', [0, -0.25, -0.95], 0.88);

    rotateInModelSpace('index-finger-metacarpal', [0, 0, s], -0.05);
    rotateInModelSpace('index-finger-phalanx-proximal', [0, 0, s], -0.05);
    rotateInModelSpace('index-finger-phalanx-intermediate', [0, 0, s], 0.04);
    rotateInModelSpace('index-finger-phalanx-distal', [0, 0, s], 0.04);

    rotateInModelSpace('middle-finger-phalanx-proximal', [0, 0, s], 0.68);
    rotateInModelSpace('middle-finger-phalanx-intermediate', [0, 0, s], 0.88);
    rotateInModelSpace('middle-finger-phalanx-distal', [0, 0, s], 0.52);

    rotateInModelSpace('ring-finger-phalanx-proximal', [0, 0, s], 1.28);
    rotateInModelSpace('ring-finger-phalanx-intermediate', [0, 0, s], 1.38);
    rotateInModelSpace('ring-finger-phalanx-distal', [0, 0, s], 0.82);

    rotateInModelSpace('pinky-finger-phalanx-proximal', [0, 0, s], 1.38);
    rotateInModelSpace('pinky-finger-phalanx-intermediate', [0, 0, s], 1.40);
    rotateInModelSpace('pinky-finger-phalanx-distal', [0, 0, s], 0.85);
  }
  rootScene.updateMatrixWorld(true);
  const reachQuats = new Map();
  for (const bn of animBoneNames) {
    reachQuats.set(bn, byName.get(bn).quaternion.clone());
  }

  const tipBindApprox = new THREE.Vector3(isLeft ? -0.025 : 0.027, -0.114, -0.011);

  const applyPoseFactor = (t) => {
    const k = Math.max(0, Math.min(1, t));
    for (const bn of animBoneNames) {
      const b = byName.get(bn);
      if (b) b.quaternion.slerpQuaternions(restQuats.get(bn), reachQuats.get(bn), k);
    }
    rootScene.updateMatrixWorld(true);
  };

  // آغاز در حالت کشش کامل برای محاسبه دقیق لنگر نوک انگشت اشاره
  applyPoseFactor(1);

  return { skinnedMesh, wristSkinIndex, tipBindApprox, applyPoseFactor };
}

function buildHandBasisQuaternion(THREE, isLeft, fingersDirArr, backHintArr, rollRad = 0) {
  const f = new THREE.Vector3(...fingersDirArr).normalize();
  const Y = f.clone().negate();
  const backHint = new THREE.Vector3(...backHintArr);
  const bOrth = backHint.sub(Y.clone().multiplyScalar(backHint.dot(Y))).normalize();
  const X = isLeft ? bOrth.clone().negate() : bOrth.clone();
  const Z = new THREE.Vector3().crossVectors(X, Y).normalize();
  const m = new THREE.Matrix4().makeBasis(X, Y, Z);
  const q = new THREE.Quaternion().setFromRotationMatrix(m);
  if (Math.abs(rollRad) > 1e-5) {
    const qRoll = new THREE.Quaternion().setFromAxisAngle(Y, rollRad);
    q.premultiply(qRoll);
  }
  return q;
}

function createWireframeQuadMaterial(THREE, uniforms) {
  const mat = new THREE.MeshStandardMaterial({
    color: new THREE.Color(DEFAULT_CFG.palette.bgFill),
    emissive: new THREE.Color(DEFAULT_CFG.palette.bgTop),
    roughness: 0.92,
    metalness: 0.0,
    transparent: true,
    depthWrite: true,
    side: THREE.FrontSide
  });

  mat.onBeforeCompile = (shader) => {
    shader.uniforms.uTouchGlow = uniforms.uTouchGlow;
    shader.uniforms.uWireOpacity = uniforms.uWireOpacity;
    shader.uniforms.uLineThickness = uniforms.uLineThickness;
    shader.uniforms.uBgColor = uniforms.uBgColor;
    shader.uniforms.uWireColor = uniforms.uWireColor;
    shader.uniforms.uWireHighlight = uniforms.uWireHighlight;
    shader.uniforms.uGoldColor = uniforms.uGoldColor;

    shader.vertexShader = shader.vertexShader
      .replace(
        '#include <common>',
        `#include <common>
        attribute vec3 aBary;
        attribute vec3 aEdgeMask;
        attribute vec2 aHandMeta;
        varying vec3 vBary;
        varying vec3 vEdgeMask;
        varying vec2 vHandMeta;`
      )
      .replace(
        '#include <begin_vertex>',
        `#include <begin_vertex>
        vBary = aBary;
        vEdgeMask = aEdgeMask;
        vHandMeta = aHandMeta;`
      );

    shader.fragmentShader = shader.fragmentShader
      .replace(
        '#include <common>',
        `#include <common>
        uniform float uTouchGlow;
        uniform float uWireOpacity;
        uniform float uLineThickness;
        uniform vec3 uBgColor;
        uniform vec3 uWireColor;
        uniform vec3 uWireHighlight;
        uniform vec3 uGoldColor;
        varying vec3 vBary;
        varying vec3 vEdgeMask;
        varying vec2 vHandMeta;`
      )
      .replace(
        '#include <dithering_fragment>',
        `#include <dithering_fragment>
        vec3 dB = fwidth(vBary);
        vec3 a3 = smoothstep(vec3(0.0), max(dB * uLineThickness, vec3(0.0005)), vBary);
        vec3 masked = mix(vec3(1.0), a3, vEdgeMask);
        float edge = 1.0 - min(min(masked.x, masked.y), masked.z);
        float arm = vHandMeta.y;
        float tip = vHandMeta.x * uTouchGlow;
        vec3 baseWire = mix(uWireColor, uWireHighlight, clamp(vHandMeta.x * 0.45 + 0.12, 0.0, 1.0));
        vec3 lineCol = mix(baseWire, uGoldColor, clamp(tip * 0.72, 0.0, 1.0));
        vec3 occludeFill = uBgColor;
        float lineStrength = clamp(edge * uWireOpacity * arm, 0.0, 1.0);
        gl_FragColor.rgb = mix(occludeFill, lineCol * (1.0 + tip * 0.35), lineStrength);
        gl_FragColor.a = arm;`
      );
  };
  return mat;
}

function createSolidHandMaterial(THREE, uniforms) {
  // دست سه‌بعدی نرم و مخملی با رنگ طبیعی پوست و نورپردازی روشن بالای انگشت اشاره
  const mat = new THREE.MeshStandardMaterial({
    color: new THREE.Color(DEFAULT_CFG.palette.solidSkin),
    emissive: new THREE.Color(DEFAULT_CFG.palette.solidSkinShadow),
    emissiveIntensity: 0.45,
    roughness: 0.54,
    metalness: 0.04,
    transparent: true,
    depthWrite: true,
    side: THREE.FrontSide
  });

  mat.onBeforeCompile = (shader) => {
    shader.uniforms.uTouchGlow = uniforms.uTouchGlow;
    shader.uniforms.uBgColor = uniforms.uBgColor;
    shader.uniforms.uSolidRimColor = uniforms.uSolidRimColor;
    shader.uniforms.uGoldColor = uniforms.uGoldColor;

    shader.vertexShader = shader.vertexShader
      .replace(
        '#include <common>',
        `#include <common>
        attribute vec2 aHandMeta;
        varying vec2 vHandMeta;`
      )
      .replace(
        '#include <begin_vertex>',
        `#include <begin_vertex>
        vHandMeta = aHandMeta;`
      );

    shader.fragmentShader = shader.fragmentShader
      .replace(
        '#include <common>',
        `#include <common>
        uniform float uTouchGlow;
        uniform vec3 uBgColor;
        uniform vec3 uSolidRimColor;
        uniform vec3 uGoldColor;
        varying vec2 vHandMeta;`
      )
      .replace(
        '#include <dithering_fragment>',
        `#include <dithering_fragment>
        float arm = vHandMeta.y;
        float tip = vHandMeta.x;
        vec3 normalView = normalize(vNormal);
        float topLit = smoothstep(-0.05, 0.85, normalView.y);
        float rim = pow(clamp(1.0 - max(normalView.z, 0.0), 0.0, 1.0), 2.1) * topLit;
        // برجستگی روشن و سفید-گرم روی لبه بالایی و نوک انگشت اشاره مثل مرجع
        vec3 hiWarm = mix(uSolidRimColor, uGoldColor, uTouchGlow * 0.45);
        gl_FragColor.rgb += uSolidRimColor * (rim * 0.44 * arm);
        gl_FragColor.rgb += hiWarm * (tip * topLit * (0.48 + 0.42 * uTouchGlow));
        // محوشدن تدریجی و طبیعی انتهای ساعد در تاریکی پس‌زمینه
        gl_FragColor.rgb = mix(uBgColor, gl_FragColor.rgb, smoothstep(0.05, 0.92, arm));
        gl_FragColor.a = 1.0;`
      );
  };
  return mat;
}

function createStarSpriteTexture(THREE) {
  const c = document.createElement('canvas');
  c.width = 32;
  c.height = 32;
  const ctx = c.getContext('2d');
  const grad = ctx.createRadialGradient(16, 16, 0, 16, 16, 16);
  grad.addColorStop(0, 'rgba(255,255,255,1)');
  grad.addColorStop(0.35, 'rgba(219,234,254,0.72)');
  grad.addColorStop(1, 'rgba(96,165,250,0)');
  ctx.fillStyle = grad;
  ctx.fillRect(0, 0, 32, 32);
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}

async function loadModelBuffersOnce() {
  if (cachedModelBuffersPromise) return cachedModelBuffersPromise;
  cachedModelBuffersPromise = (async () => {
    const [leftRes, rightRes] = await Promise.all([
      fetch(assetUrl(DEFAULT_CFG.models.left)),
      fetch(assetUrl(DEFAULT_CFG.models.right))
    ]);
    if (!leftRes.ok || !rightRes.ok) {
      throw new Error('Failed to fetch 3D hand models');
    }
    const [leftBuf, rightBuf] = await Promise.all([
      leftRes.arrayBuffer(),
      rightRes.arrayBuffer()
    ]);
    return { leftBuf, rightBuf };
  })().catch((err) => {
    cachedModelBuffersPromise = null;
    throw err;
  });
  return cachedModelBuffersPromise;
}

/* ============================================================================
   مسیر A: WebGL2 Three.js + مدل دست سه‌بعدی + امتداد ساعد + GSAP
   ============================================================================ */

async function mountWebGLCover(inst) {
  const { el } = inst;
  const [THREE, gsap, modelBufs] = await Promise.all([
    loadThreeOnce(),
    loadGsapOnce(),
    loadModelBuffersOnce()
  ]);
  if (inst.disposed || inst.clicked) return false;

  const loader = new THREE.GLTFLoader();
  const [freshLeft, freshRight] = await Promise.all([
    loader.parseAsync(modelBufs.leftBuf.slice(0), assetUrl('models/hands/')),
    loader.parseAsync(modelBufs.rightBuf.slice(0), assetUrl('models/hands/'))
  ]);
  if (inst.disposed || inst.clicked) return false;

  const isMobile = /Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent || '') || (el.clientWidth || window.innerWidth) < 640;
  const canvas = document.createElement('canvas');
  canvas.className = 'pvc-canvas';
  canvas.setAttribute('aria-hidden', 'true');
  el.innerHTML = '';
  el.appendChild(canvas);

  const renderer = new THREE.WebGLRenderer({
    canvas,
    antialias: !isMobile,
    alpha: true,
    powerPreference: 'high-performance'
  });
  let currentDpr = Math.min(window.devicePixelRatio || 1, isMobile ? 1.5 : DEFAULT_CFG.maxDpr);
  renderer.setPixelRatio(currentDpr);
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.18;

  const scene = new THREE.Scene();
  scene.fog = new THREE.FogExp2(DEFAULT_CFG.palette.bgTop, 0.055);

  const width = Math.max(el.clientWidth || 720, 300);
  const height = Math.max(el.clientHeight || 405, 169);
  const camera = new THREE.PerspectiveCamera(36, width / height, 0.1, 40);
  camera.position.set(0, 0, 5.2);
  renderer.setSize(width, height, false);

  // نورپردازی سینمایی: نور کلید گرم از بالا روی پشت انگشت اشاره دست راست + سایه عمیق زیر کف
  const ambient = new THREE.AmbientLight('#4C3A38', 0.62);
  const keyLight = new THREE.DirectionalLight('#FFF5EC', 2.55);
  keyLight.position.set(-0.8, 3.6, 1.8);
  const fillLight = new THREE.DirectionalLight('#4F3833', 0.55);
  fillLight.position.set(2.4, -1.8, 1.6);
  const rimLight = new THREE.DirectionalLight('#FFE0C8', 1.20);
  rimLight.position.set(-2.5, 1.8, -1.6);
  const centerGoldLight = new THREE.PointLight(DEFAULT_CFG.palette.accentBright, 0.45, 3.5, 2);
  centerGoldLight.position.set(0, 0.15, 0.45);
  scene.add(ambient, keyLight, fillLight, rimLight, centerGoldLight);

  // ذرات ریزِ ستاره‌مانند (THREE.Points)
  const particleTotal = isMobile ? DEFAULT_CFG.mobileParticles : DEFAULT_CFG.desktopParticles;
  const pPos = new Float32Array(particleTotal * 3);
  const pCol = new Float32Array(particleTotal * 3);
  const pVel = new Float32Array(particleTotal * 2);
  const cWhiteStar = new THREE.Color('#F8FAFC');
  const cSoftSlate = new THREE.Color('#94A3B8');
  const cWarmStar = new THREE.Color('#FDE68A');

  for (let i = 0; i < particleTotal; i++) {
    pPos[i * 3] = (Math.random() - 0.5) * 8.4;
    pPos[i * 3 + 1] = (Math.random() - 0.5) * 4.8;
    pPos[i * 3 + 2] = -0.6 - Math.random() * 6.0;
    pVel[i * 2] = (Math.random() - 0.5) * 0.018;
    pVel[i * 2 + 1] = 0.010 + Math.random() * 0.022;

    const r = Math.random();
    const c = r > 0.90 ? cWarmStar : (r > 0.38 ? cWhiteStar : cSoftSlate);
    const dim = 0.30 + Math.random() * 0.55;
    pCol[i * 3] = c.r * dim;
    pCol[i * 3 + 1] = c.g * dim;
    pCol[i * 3 + 2] = c.b * dim;
  }

  const particleGeo = new THREE.BufferGeometry();
  particleGeo.setAttribute('position', new THREE.BufferAttribute(pPos, 3));
  particleGeo.setAttribute('color', new THREE.BufferAttribute(pCol, 3));
  const starTex = createStarSpriteTexture(THREE);
  const particleMat = new THREE.PointsMaterial({
    size: isMobile ? 0.068 : 0.052,
    map: starTex,
    vertexColors: true,
    transparent: true,
    opacity: 0.65,
    depthWrite: false,
    blending: THREE.AdditiveBlending
  });
  const stars = new THREE.Points(particleGeo, particleMat);
  scene.add(stars);

  // حلقهٔ نوری ظریف دور دکمهٔ مرکزی هنگام کشیده شدن
  const ringGeo = new THREE.RingGeometry(0.24, 0.272, 48);
  const ringMat = new THREE.MeshBasicMaterial({
    color: DEFAULT_CFG.palette.accentGold,
    transparent: true,
    opacity: 0,
    blending: THREE.AdditiveBlending,
    depthWrite: false
  });
  const rippleMesh = new THREE.Mesh(ringGeo, ringMat);
  rippleMesh.position.set(0, 0, -0.05);
  scene.add(rippleMesh);

  const uniforms = {
    uTouchGlow: { value: 0 },
    uWireOpacity: { value: 0.92 },
    uLineThickness: { value: isMobile ? 1.15 : 0.92 },
    uBgColor: { value: new THREE.Color(DEFAULT_CFG.palette.bgFill) },
    uWireColor: { value: new THREE.Color(DEFAULT_CFG.palette.wireCoral) },
    uWireHighlight: { value: new THREE.Color(DEFAULT_CFG.palette.wireHighlight) },
    uSolidRimColor: { value: new THREE.Color(DEFAULT_CFG.palette.solidRim) },
    uGoldColor: { value: new THREE.Color(DEFAULT_CFG.palette.accentGold) }
  };

  // دست بالا-چپ (وایرفریم کواد مرجانیِ تمیز با پنهان‌کردن خطوط پشت و ۱۴ حلقه ساعد هم‌راستا)
  const leftRoot = freshLeft.scene;
  const leftAnim = setupHandSkeletonAnimator(THREE, leftRoot, true);
  if (leftAnim.skinnedMesh) {
    const baseGeo = leftAnim.skinnedMesh.geometry;
    const armGeo = extendForearmGeometry(THREE, baseGeo, leftAnim.wristSkinIndex, -0.10);
    baseGeo.dispose();
    leftAnim.skinnedMesh.geometry = buildQuadNonIndexedGeometry(THREE, armGeo, leftAnim.tipBindApprox);
    armGeo.dispose();
    leftAnim.skinnedMesh.material = createWireframeQuadMaterial(THREE, uniforms);
    leftAnim.skinnedMesh.frustumCulled = false;
    leftAnim.skinnedMesh.renderOrder = 1;
  }

  // دست پایین-راست (تقسیم زیرسطحی Loop + نرمال جوش‌خورده برای صافیِ پوست بدون چندضلعی)
  const rightRoot = freshRight.scene;
  const rightAnim = setupHandSkeletonAnimator(THREE, rightRoot, false);
  if (rightAnim.skinnedMesh) {
    const baseGeo = rightAnim.skinnedMesh.geometry;
    const armGeo = extendForearmGeometry(THREE, baseGeo, rightAnim.wristSkinIndex, 0.10);
    baseGeo.dispose();
    const smoothGeo = subdivideLoopSkinned(THREE, armGeo);
    armGeo.dispose();
    rightAnim.skinnedMesh.geometry = attachHandMetaAttributes(THREE, smoothGeo, rightAnim.tipBindApprox);
    rightAnim.skinnedMesh.material = createSolidHandMaterial(THREE, uniforms);
    rightAnim.skinnedMesh.frustumCulled = false;
    rightAnim.skinnedMesh.renderOrder = 2;
  }

  const leftAnchor = new THREE.Group();
  const rightAnchor = new THREE.Group();
  leftAnchor.add(leftRoot);
  rightAnchor.add(rightRoot);
  scene.add(leftAnchor, rightAnchor);

  const leftReachQ = buildHandBasisQuaternion(THREE, true, [0.90, -0.35, 0.08], [0.22, 0.88, 0.42], 0.52);
  const leftRestQ = buildHandBasisQuaternion(THREE, true, [0.85, -0.76, 0.08], [0.22, 0.88, 0.42], 0.42);

  const rightReachQ = buildHandBasisQuaternion(THREE, false, [-0.82, 0.48, 0.12], [-0.50, 0.80, 0.32], 0.48);
  const rightRestQ = buildHandBasisQuaternion(THREE, false, [-0.85, 0.22, 0.12], [-0.50, 0.80, 0.32], 0.44);

  const computeHandLayout = (w, h) => {
    const asp = w / Math.max(h, 1);
    const narrow = w < 600 || asp < 1.5;
    const lScale = narrow ? 14.0 : 16.2;
    const rScale = narrow ? 15.6 : 18.2;

    leftRoot.scale.setScalar(lScale);
    rightRoot.scale.setScalar(rScale);

    // کالیبره‌کردن افست بر مبنای حالت کشش کامل تا نوک انگشت دقیق به لبه دکمه برسد
    leftAnim.applyPoseFactor(1);
    rightAnim.applyPoseFactor(1);
    leftRoot.quaternion.copy(leftReachQ);
    rightRoot.quaternion.copy(rightReachQ);
    leftRoot.position.set(0, 0, 0);
    rightRoot.position.set(0, 0, 0);
    leftRoot.updateMatrixWorld(true);
    rightRoot.updateMatrixWorld(true);

    const lTipPos = new THREE.Vector3();
    const rTipPos = new THREE.Vector3();
    const lTipBone = leftRoot.getObjectByName('index-finger-tip');
    const rTipBone = rightRoot.getObjectByName('index-finger-tip');
    if (lTipBone) {
      lTipBone.getWorldPosition(lTipPos);
      leftAnchor.worldToLocal(lTipPos);
    }
    if (rTipBone) {
      rTipBone.getWorldPosition(rTipPos);
      rightAnchor.worldToLocal(rTipPos);
    }

    leftRoot.position.sub(lTipPos);
    rightRoot.position.sub(rTipPos);

    return {
      leftRestX: narrow ? -1.24 : -1.38,
      leftRestY: narrow ? -0.28 : -0.32,
      leftNearX: narrow ? -0.26 : -0.28,
      leftNearY: narrow ? 0.17 : 0.19,
      leftTouchX: narrow ? -0.20 : -0.22,
      leftTouchY: narrow ? 0.13 : 0.15,

      rightRestX: narrow ? 0.56 : 0.62,
      rightRestY: narrow ? -1.04 : -1.16,
      rightNearX: narrow ? 0.23 : 0.25,
      rightNearY: narrow ? -0.15 : -0.17,
      rightTouchX: narrow ? 0.18 : 0.19,
      rightTouchY: narrow ? -0.12 : -0.13
    };
  };

  let layout = computeHandLayout(width, height);

  const motion = {
    reach: 0,       // 0 = استراحت خمیده در لبه کادر، 1 = کشش تا دکمه، 1.18 = تماس کلیک
    tremble: 0,
    touchGlow: 0,
    rippleScale: 1,
    rippleAlpha: 0,
    hoverReach: 0,
    mouseX: 0,
    mouseY: 0,
    smoothMouseX: 0,
    smoothMouseY: 0
  };

  const lerpNum = (a, b, t) => a + (b - a) * t;

  const applyFrameState = (dt) => {
    const reachTotal = Math.min(1.22, Math.max(0, motion.reach + motion.hoverReach * (1 - Math.min(1, motion.reach)) * 0.92 + motion.hoverReach * 0.08));
    const baseReach = Math.min(1, reachTotal);
    const overReach = Math.max(0, reachTotal - 1) / 0.22;

    // به‌روزرسانی پوز استخوان‌ها (انگشت اشاره هم‌زمان باز می‌شود!)
    leftAnim.applyPoseFactor(baseReach);
    rightAnim.applyPoseFactor(baseReach);

    leftRoot.quaternion.slerpQuaternions(leftRestQ, leftReachQ, baseReach);
    rightRoot.quaternion.slerpQuaternions(rightRestQ, rightReachQ, baseReach);

    const lx = lerpNum(layout.leftRestX, layout.leftNearX, baseReach) + (layout.leftTouchX - layout.leftNearX) * overReach;
    const ly = lerpNum(layout.leftRestY, layout.leftNearY, baseReach) + (layout.leftTouchY - layout.leftNearY) * overReach;
    const rx = lerpNum(layout.rightRestX, layout.rightNearX, baseReach) + (layout.rightTouchX - layout.rightNearX) * overReach;
    const ry = lerpNum(layout.rightRestY, layout.rightNearY, baseReach) + (layout.rightTouchY - layout.rightNearY) * overReach;

    motion.smoothMouseX += (motion.mouseX - motion.smoothMouseX) * Math.min(1, dt * 6);
    motion.smoothMouseY += (motion.mouseY - motion.smoothMouseY) * Math.min(1, dt * 6);

    const t = performance.now() * 0.001;
    const jitX = Math.sin(t * 17.3) * 0.007 * motion.tremble;
    const jitY = Math.cos(t * 21.7) * 0.007 * motion.tremble;
    const floatY = Math.sin(t * 1.15) * 0.016;

    leftAnchor.position.set(
      lx + jitX + motion.smoothMouseX * 0.07,
      ly + jitY + floatY + motion.smoothMouseY * 0.05,
      0
    );
    rightAnchor.position.set(
      rx - jitX * 0.8 + motion.smoothMouseX * 0.09,
      ry - jitY * 0.8 - floatY * 0.8 + motion.smoothMouseY * 0.06,
      0.12
    );

    camera.position.x = Math.sin(t * 0.42) * 0.035 + motion.smoothMouseX * 0.08;
    camera.position.y = Math.cos(t * 0.36) * 0.025 + motion.smoothMouseY * 0.06;
    camera.lookAt(0, 0, 0);

    const posArr = particleGeo.attributes.position.array;
    for (let i = 0; i < particleTotal; i++) {
      posArr[i * 3] += pVel[i * 2] * dt;
      posArr[i * 3 + 1] += pVel[i * 2 + 1] * dt;
      if (posArr[i * 3 + 1] > 2.5) posArr[i * 3 + 1] = -2.5;
      if (posArr[i * 3] > 4.2) posArr[i * 3] = -4.2;
      if (posArr[i * 3] < -4.2) posArr[i * 3] = 4.2;
    }
    particleGeo.attributes.position.needsUpdate = true;
    stars.rotation.z = t * 0.007;

    const effectiveGlow = Math.max(motion.touchGlow, motion.hoverReach * 0.65);
    uniforms.uTouchGlow.value = effectiveGlow;
    centerGoldLight.intensity = 0.45 + effectiveGlow * 1.65;
    rippleMesh.scale.setScalar(motion.rippleScale);
    ringMat.opacity = motion.rippleAlpha;
  };

  // چرخهٔ سینمایی ۷.۴ ثانیه‌ای: استراحت خمیده -> کشش به دکمه -> مکث -> بازگشت نرم
  let tl = null;
  if (gsap) {
    tl = gsap.timeline({ repeat: -1 });
    tl.to({}, { duration: 0.7 })
      .to(motion, { reach: 1.0, duration: 1.85, ease: 'power2.inOut' }, 0.7)
      .to(motion, { tremble: 1.0, touchGlow: 0.85, duration: 0.45, ease: 'sine.inOut' }, 2.35)
      .fromTo(motion, { rippleScale: 1.0, rippleAlpha: 0 }, { rippleScale: 2.35, rippleAlpha: 0.58, duration: 0.65, ease: 'power2.out' }, 2.6)
      .to(motion, { rippleAlpha: 0, duration: 0.65, ease: 'power1.out' }, 3.25)
      .to(motion, { tremble: 0, touchGlow: 0, duration: 0.5, ease: 'sine.out' }, 4.25)
      .to(motion, { reach: 0.0, duration: 1.95, ease: 'power2.inOut' }, 4.55)
      .to({}, { duration: 0.9 });
  }

  // هاور دسکتاپ: مثل ویدیوی مرجع دست‌ها با حضور موس روی کادر به دکمه نزدیک می‌شوند
  const stageContainer = el.closest('.pvc-stage') || el;
  const touch = isTouchDevice();
  const onPointerMove = (e) => {
    if (touch || inst.paused || inst.clicked) return;
    const r = stageContainer.getBoundingClientRect();
    if (!r.width || !r.height) return;
    motion.mouseX = ((e.clientX - r.left) / r.width - 0.5) * 2;
    motion.mouseY = -((e.clientY - r.top) / r.height - 0.5) * 2;
  };
  const onPointerEnter = () => {
    if (touch || inst.clicked || !gsap) return;
    gsap.to(motion, { hoverReach: 1, duration: 0.55, ease: 'power2.out' });
  };
  const onPointerLeave = () => {
    if (touch || inst.clicked || !gsap) return;
    gsap.to(motion, { hoverReach: 0, mouseX: 0, mouseY: 0, duration: 0.65, ease: 'power2.out' });
  };

  if (!touch) {
    stageContainer.addEventListener('pointermove', onPointerMove, { passive: true });
    stageContainer.addEventListener('pointerenter', onPointerEnter, { passive: true });
    stageContainer.addEventListener('pointerleave', onPointerLeave, { passive: true });
  }

  let resizeObs = null;
  if (typeof ResizeObserver === 'function') {
    resizeObs = new ResizeObserver(() => {
      if (inst.disposed || inst.clicked) return;
      const nw = el.clientWidth;
      const nh = el.clientHeight;
      if (!nw || !nh) return;
      camera.aspect = nw / nh;
      camera.updateProjectionMatrix();
      renderer.setSize(nw, nh, false);
      layout = computeHandLayout(nw, nh);
    });
    resizeObs.observe(el);
  }

  let rafId = 0;
  let lastTime = performance.now();
  let slowFrames = 0;
  let qualityLevel = 0;

  const tick = (now) => {
    if (inst.disposed || inst.paused) {
      rafId = 0;
      return;
    }
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTime) * 0.001));
    const frameMs = now - lastTime;
    lastTime = now;

    if (frameMs > 30) {
      slowFrames++;
      if (slowFrames === 45 && qualityLevel === 0) {
        qualityLevel = 1;
        currentDpr = 1;
        renderer.setPixelRatio(1);
        particleGeo.setDrawRange(0, Math.floor(particleTotal * 0.5));
        slowFrames = 0;
      } else if (slowFrames === 60 && qualityLevel === 1) {
        inst.cleanupRender();
        inst.tier = 'lite';
        mountLiteCover(inst);
        return;
      }
    } else if (slowFrames > 0) {
      slowFrames = Math.max(0, slowFrames - 1);
    }

    if (!gsap) {
      const cyc = ((now * 0.001) % DEFAULT_CFG.cycleDurationSec) / DEFAULT_CFG.cycleDurationSec;
      const wave = 0.5 - 0.5 * Math.cos(cyc * Math.PI * 2);
      motion.reach = wave;
      motion.touchGlow = wave > 0.82 ? (wave - 0.82) / 0.18 : 0;
      motion.tremble = motion.touchGlow;
    }

    applyFrameState(dt);
    renderer.render(scene, camera);
    rafId = requestAnimationFrame(tick);
  };

  inst.pauseRender = () => {
    if (rafId) {
      cancelAnimationFrame(rafId);
      rafId = 0;
    }
    if (tl) tl.pause();
  };

  inst.resumeRender = () => {
    if (inst.disposed || inst.clicked) return;
    if (tl) tl.resume();
    if (!rafId) {
      lastTime = performance.now();
      rafId = requestAnimationFrame(tick);
    }
  };

  inst.playClickPulse = () => new Promise((resolve) => {
    if (tl) tl.pause();
    if (gsap) {
      gsap.to(motion, {
        reach: 1.18,
        touchGlow: 1.0,
        rippleScale: 3.1,
        rippleAlpha: 0.85,
        duration: 0.18,
        ease: 'power2.out',
        onComplete: resolve
      });
    } else {
      motion.reach = 1.18;
      motion.touchGlow = 1.0;
      applyFrameState(0.016);
      renderer.render(scene, camera);
      resolve();
    }
  });

  inst.cleanupRender = () => {
    if (rafId) {
      cancelAnimationFrame(rafId);
      rafId = 0;
    }
    if (tl) {
      tl.kill();
      tl = null;
    }
    if (resizeObs) {
      resizeObs.disconnect();
      resizeObs = null;
    }
    if (!touch) {
      stageContainer.removeEventListener('pointermove', onPointerMove);
      stageContainer.removeEventListener('pointerenter', onPointerEnter);
      stageContainer.removeEventListener('pointerleave', onPointerLeave);
    }
    scene.traverse((obj) => {
      if (obj.geometry) obj.geometry.dispose();
      if (obj.material) {
        const mats = Array.isArray(obj.material) ? obj.material : [obj.material];
        for (const m of mats) m.dispose();
      }
    });
    starTex.dispose();
    renderer.dispose();
    if (canvas.parentNode) canvas.remove();
  };

  inst.resumeRender();
  return true;
}

/* ============================================================================
   مسیر B و Reduced-Motion: دو دست SVG با ساعد بلند + انیمیشنِ کششِ انگشت اشاره
   ============================================================================ */

function createLiteHandsSvg(isStatic, uid = 1) {
  const ns = 'http://www.w3.org/2000/svg';
  const svg = document.createElementNS(ns, 'svg');
  svg.setAttribute('viewBox', '0 0 800 450');
  svg.setAttribute('preserveAspectRatio', 'xMidYMid slice');
  svg.setAttribute('class', isStatic ? 'pvc-lite-svg is-static' : 'pvc-lite-svg');
  svg.setAttribute('aria-hidden', 'true');

  const gWire = `pvcWireFade-${uid}`;
  const gSolid = `pvcSolidGrad-${uid}`;
  const gIndexHi = `pvcSolidHi-${uid}`;
  const gGold = `pvcTipGold-${uid}`;

  svg.innerHTML = `
    <defs>
      <linearGradient id="${gWire}" x1="0%" y1="0%" x2="100%" y2="100%">
        <stop offset="0%" stop-color="#DF8370" stop-opacity="0.45"/>
        <stop offset="45%" stop-color="#DF8370" stop-opacity="0.90"/>
        <stop offset="100%" stop-color="#F6B29E" stop-opacity="0.98"/>
      </linearGradient>
      <linearGradient id="${gSolid}" x1="100%" y1="100%" x2="0%" y2="0%">
        <stop offset="0%" stop-color="#1E100E"/>
        <stop offset="52%" stop-color="#7B4333"/>
        <stop offset="100%" stop-color="#B87158"/>
      </linearGradient>
      <linearGradient id="${gIndexHi}" x1="100%" y1="100%" x2="0%" y2="0%">
        <stop offset="0%" stop-color="#9A5944"/>
        <stop offset="68%" stop-color="#E4A387"/>
        <stop offset="100%" stop-color="#FFF0E3"/>
      </linearGradient>
      <radialGradient id="${gGold}" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stop-color="#FDE68A" stop-opacity="0.95"/>
        <stop offset="55%" stop-color="#F59E0B" stop-opacity="0.45"/>
        <stop offset="100%" stop-color="#F59E0B" stop-opacity="0"/>
      </radialGradient>
    </defs>

    <!-- دست بالا-چپ: ساعدِ بلند + کف دست وایرفریم کوادِ مات + انگشت اشارهٔ مفصل‌دار -->
    <g class="pvc-svg-hand pvc-svg-hand--left" transform="translate(${isStatic ? 0 : -118}, ${isStatic ? 0 : 12}) rotate(${isStatic ? 0 : -12} 40 60)">
      <!-- ساعد، مچ و انگشتان خمیده زیر دست (با پرکردن مات برای پنهان کردن پشت) -->
      <path d="M-40 -12 C34 18, 108 50, 174 82 C206 98, 232 114, 248 134 C252 146, 240 162, 224 166 C224 192, 206 232, 184 242 C172 246, 162 232, 170 212 C176 196, 184 180, 186 168 C170 190, 148 220, 128 218 C116 216, 118 196, 130 176 C140 162, 146 150, 148 140 C128 164, 104 202, 82 200 C68 198, 72 174, 88 150 C60 156, 24 148, -40 112 Z"
            fill="#0B0D12" stroke="url(#${gWire})" stroke-width="1.25" stroke-linejoin="round"/>
      <!-- خطوط شبکه کواد روی ساعد و کف دست -->
      <g fill="none" stroke="url(#${gWire})" stroke-width="1.0" stroke-linecap="round" opacity="0.84">
        <path d="M-8 10 Q-16 62 -10 120"/>
        <path d="M26 24 Q16 78 24 134"/>
        <path d="M60 40 Q48 92 56 146"/>
        <path d="M96 56 Q84 106 94 152"/>
        <path d="M132 72 Q122 118 134 154"/>
        <path d="M168 88 Q160 126 172 158"/>
        <path d="M204 106 Q198 134 210 158"/>
        <path d="M-32 22 C44 52, 124 88, 220 132"/>
        <path d="M-36 52 C38 82, 116 116, 198 148"/>
        <path d="M-38 82 C26 108, 88 134, 144 150"/>
      </g>
      <!-- انگشت اشاره مفصل‌دار: در حالت استراحت رو به پایین خم و در کشش رو به دکمه صاف می‌شود -->
      <g class="pvc-svg-index--left" transform="rotate(${isStatic ? 0 : 48} 226 128)">
        <path d="M214 114 C248 128, 294 152, 344 182 C354 188, 350 202, 336 200 C290 184, 246 164, 206 146 Z"
              fill="#0B0D12" stroke="#F6B29E" stroke-width="1.25" stroke-linejoin="round"/>
        <path d="M242 128 Q236 144 232 156 M268 142 Q262 156 258 168 M296 156 Q290 169 286 180 M322 170 Q316 182 312 191 M214 130 L338 190"
              fill="none" stroke="#DF8370" stroke-width="0.95" opacity="0.88"/>
        <circle class="pvc-svg-tip-glow" cx="348" cy="193" r="20" fill="url(#${gGold})" opacity="${isStatic ? 0.55 : 0}"/>
      </g>
    </g>

    <!-- دست پایین-راست: مجسمه سه‌بعدی نرم بدون خطوط شبکه با نور گرم بالای انگشت اشاره -->
    <g class="pvc-svg-hand pvc-svg-hand--right" transform="translate(${isStatic ? 0 : 88}, ${isStatic ? 0 : 124}) rotate(${isStatic ? 0 : -8} 760 410)">
      <path d="M840 344 C774 316, 704 290, 646 270 C618 260, 588 262, 566 278 C550 294, 540 326, 524 342 C514 352, 524 366, 540 356 C558 342, 574 322, 588 312 C580 334, 572 362, 564 378 C556 392, 572 400, 586 382 C598 364, 610 340, 620 324 C638 354, 658 394, 696 420 C744 446, 804 452, 846 436 Z"
            fill="url(#${gSolid})"/>
      <!-- انگشت اشاره مفصل‌دار با هایلایت لبهٔ بالایی -->
      <g class="pvc-svg-index--right" transform="rotate(${isStatic ? 0 : -40} 588 282)">
        <path d="M598 272 C558 260, 504 242, 456 226 C444 222, 442 238, 456 246 C504 268, 554 288, 594 302 Z"
              fill="url(#${gSolid})"/>
        <path d="M598 274 C558 262, 506 244, 458 228 C448 225, 446 230, 454 234 C504 252, 554 270, 592 282 Z"
              fill="url(#${gIndexHi})" opacity="0.90"/>
        <circle class="pvc-svg-tip-glow" cx="450" cy="234" r="20" fill="url(#${gGold})" opacity="${isStatic ? 0.55 : 0}"/>
      </g>
    </g>
  `;
  return svg;
}

async function mountLiteCover(inst) {
  const { el } = inst;
  const isStatic = inst.tier === 'reduced';
  el.innerHTML = '';

  const isMobile = (el.clientWidth || window.innerWidth) < 640;
  const canvas = document.createElement('canvas');
  canvas.className = 'pvc-canvas';
  canvas.setAttribute('aria-hidden', 'true');
  el.appendChild(canvas);

  const svg = createLiteHandsSvg(isStatic, inst.id);
  el.appendChild(svg);

  const ctx = canvas.getContext('2d');
  const count = isStatic
    ? (isMobile ? 28 : 55)
    : (isMobile ? DEFAULT_CFG.liteMobileParticles : DEFAULT_CFG.liteDesktopParticles);

  const stars = Array.from({ length: count }, () => ({
    x: Math.random(),
    y: Math.random(),
    r: 0.7 + Math.random() * 1.4,
    a: 0.2 + Math.random() * 0.55,
    vx: (Math.random() - 0.5) * 0.012,
    vy: -(0.008 + Math.random() * 0.016),
    gold: Math.random() > 0.86
  }));

  const drawStars = () => {
    const w = el.clientWidth || 720;
    const h = el.clientHeight || 405;
    const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    if (canvas.width !== Math.round(w * dpr) || canvas.height !== Math.round(h * dpr)) {
      canvas.width = Math.round(w * dpr);
      canvas.height = Math.round(h * dpr);
    }
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);
    for (const s of stars) {
      ctx.beginPath();
      ctx.arc(s.x * w, s.y * h, s.r, 0, Math.PI * 2);
      ctx.fillStyle = s.gold
        ? `rgba(253, 230, 138, ${s.a})`
        : `rgba(191, 219, 254, ${s.a})`;
      ctx.fill();
    }
  };

  drawStars();
  inst.cleanupRender = () => { el.innerHTML = ''; };
  if (isStatic) {
    inst.pauseRender = () => {};
    inst.resumeRender = () => {};
    inst.playClickPulse = () => Promise.resolve();
    return true;
  }

  const gsap = await loadGsapOnce().catch(() => null);
  if (inst.disposed || inst.clicked) {
    if (inst.disposed) el.innerHTML = '';
    return false;
  }

  const leftHand = svg.querySelector('.pvc-svg-hand--left');
  const rightHand = svg.querySelector('.pvc-svg-hand--right');
  const leftIndex = svg.querySelector('.pvc-svg-index--left');
  const rightIndex = svg.querySelector('.pvc-svg-index--right');
  const tipGlows = svg.querySelectorAll('.pvc-svg-tip-glow');
  const stageContainer = el.closest('.pvc-stage') || el;
  const touch = isTouchDevice();

  let tl = null;
  if (gsap && leftHand && rightHand && leftIndex && rightIndex) {
    tl = gsap.timeline({ repeat: -1 });
    tl.to({}, { duration: 0.7 })
      .to(leftHand, { x: 0, y: 0, rotation: 0, svgOrigin: '40 60', duration: 1.85, ease: 'power2.inOut' }, 0.7)
      .to(rightHand, { x: 0, y: 0, rotation: 0, svgOrigin: '760 410', duration: 1.85, ease: 'power2.inOut' }, 0.7)
      .to(leftIndex, { rotation: 0, svgOrigin: '226 128', duration: 1.75, ease: 'power2.inOut' }, 0.7)
      .to(rightIndex, { rotation: 0, svgOrigin: '588 282', duration: 1.75, ease: 'power2.inOut' }, 0.7)
      .to(tipGlows, { attr: { opacity: 0.9 }, duration: 0.45, ease: 'sine.inOut' }, 2.35)
      .to(tipGlows, { attr: { opacity: 0 }, duration: 0.45 }, 4.25)
      .to(leftHand, { x: -118, y: 12, rotation: -12, svgOrigin: '40 60', duration: 1.95, ease: 'power2.inOut' }, 4.55)
      .to(rightHand, { x: 88, y: 124, rotation: -8, svgOrigin: '760 410', duration: 1.95, ease: 'power2.inOut' }, 4.55)
      .to(leftIndex, { rotation: 48, svgOrigin: '226 128', duration: 1.85, ease: 'power2.inOut' }, 4.55)
      .to(rightIndex, { rotation: -40, svgOrigin: '588 282', duration: 1.85, ease: 'power2.inOut' }, 4.55)
      .to({}, { duration: 0.9 });
  }

  const onPointerMove = (e) => {
    if (touch || inst.paused || inst.clicked || !gsap) return;
    const r = stageContainer.getBoundingClientRect();
    if (!r.width || !r.height) return;
    const mx = ((e.clientX - r.left) / r.width - 0.5) * 14;
    const my = ((e.clientY - r.top) / r.height - 0.5) * 10;
    gsap.to(svg, { x: mx, y: my, duration: 0.4, ease: 'power2.out', overwrite: 'auto' });
  };
  const onPointerLeave = () => {
    if (touch || inst.clicked || !gsap) return;
    gsap.to(svg, { x: 0, y: 0, duration: 0.5, ease: 'power2.out', overwrite: 'auto' });
  };
  if (!touch) {
    stageContainer.addEventListener('pointermove', onPointerMove, { passive: true });
    stageContainer.addEventListener('pointerleave', onPointerLeave, { passive: true });
  }

  let rafId = 0;
  let last = performance.now();
  const tick = (now) => {
    if (inst.disposed || inst.paused) {
      rafId = 0;
      return;
    }
    const dt = Math.min(0.05, Math.max(0.001, (now - last) * 0.001));
    last = now;
    for (const s of stars) {
      s.x += s.vx * dt;
      s.y += s.vy * dt;
      if (s.y < 0) s.y = 1;
      if (s.x < 0) s.x = 1;
      if (s.x > 1) s.x = 0;
    }
    drawStars();
    rafId = requestAnimationFrame(tick);
  };

  inst.pauseRender = () => {
    if (rafId) { cancelAnimationFrame(rafId); rafId = 0; }
    if (tl) tl.pause();
  };
  inst.resumeRender = () => {
    if (inst.disposed || inst.clicked) return;
    if (tl) tl.resume();
    if (!rafId) { last = performance.now(); rafId = requestAnimationFrame(tick); }
  };
  inst.playClickPulse = () => new Promise((resolve) => {
    if (tl) tl.pause();
    if (gsap && leftHand && rightHand && leftIndex && rightIndex) {
      gsap.to(leftHand, { x: 14, y: 4, rotation: 0, duration: 0.16, ease: 'power2.out' });
      gsap.to(rightHand, { x: -14, y: -4, rotation: 0, duration: 0.16, ease: 'power2.out' });
      gsap.to([leftIndex, rightIndex], { rotation: 0, duration: 0.16, ease: 'power2.out' });
      gsap.to(tipGlows, { attr: { opacity: 1 }, duration: 0.16, onComplete: resolve });
    } else {
      resolve();
    }
  });
  inst.cleanupRender = () => {
    if (rafId) { cancelAnimationFrame(rafId); rafId = 0; }
    if (tl) { tl.kill(); tl = null; }
    if (!touch) {
      stageContainer.removeEventListener('pointermove', onPointerMove);
      stageContainer.removeEventListener('pointerleave', onPointerLeave);
    }
    el.innerHTML = '';
  };

  inst.resumeRender();
  return true;
}

/* ============================================================================
   رابط عمومی (C# JS Interop) + پخش فوری هم‌زمان در کلیک اول
   ============================================================================ */

function tryStartFrameVideo(frameEl) {
  if (!frameEl) return;
  frameEl.classList.add('is-playing');
  const video = typeof frameEl.querySelector === 'function'
    ? frameEl.querySelector('video.pvc-video')
    : null;
  if (!video || !video.paused) return;

  try {
    const p = video.play();
    if (p && typeof p.catch === 'function') {
      p.catch((err) => {
        if (err && err.name === 'NotAllowedError' && !video.muted) {
          video.muted = true;
          try {
            const p2 = video.play();
            if (p2 && typeof p2.catch === 'function') p2.catch(() => {});
          } catch { }
        }
      });
    }
  } catch { }
}

export function init(el, options = {}) {
  if (!el) return false;
  if (instances.has(el)) dispose(el);

  ensureGlobalVisibilityListener();
  const tier = detectTier();

  const stageEl = typeof el.closest === 'function' ? el.closest('.pvc-stage') : null;
  const frameEl = typeof el.closest === 'function' ? el.closest('.pvc-frame') : null;

  const inst = {
    id: nextUid++,
    el,
    frameEl,
    options,
    tier,
    inView: false,
    initialized: false,
    initializing: false,
    paused: true,
    clicked: false,
    disposed: false,
    lastTop: 0,
    io: null,
    pauseRender: null,
    resumeRender: null,
    playClickPulse: null,
    cleanupRender: null,
    detachInstantClick: null,
    setPaused(p) {
      if (this.paused === p) return;
      this.paused = p;
      if (p && this.pauseRender) this.pauseRender();
      if (!p && this.resumeRender && !this.clicked && !this.disposed) this.resumeRender();
    },
    async activate() {
      if (this.disposed || this.clicked) return;
      if (!this.initialized && !this.initializing) {
        this.initializing = true;
        try {
          let ok = false;
          if (this.tier === 'webgl') {
            ok = await mountWebGLCover(this).catch(() => false);
            if (!ok && !this.disposed && !this.clicked) {
              this.tier = 'lite';
              ok = await mountLiteCover(this);
            }
          } else {
            ok = await mountLiteCover(this);
          }
          this.initialized = !!ok;
        } finally {
          this.initializing = false;
        }
      }
      if (!this.disposed && !this.clicked && this.initialized) {
        this.setPaused(false);
      }
    }
  };

  if (stageEl && typeof stageEl.addEventListener === 'function') {
    const onInstantStageClick = () => {
      if (inst.disposed) return;
      tryStartFrameVideo(frameEl);
    };
    stageEl.addEventListener('click', onInstantStageClick, { capture: true });
    inst.detachInstantClick = () => {
      stageEl.removeEventListener('click', onInstantStageClick, { capture: true });
    };
  }

  instances.set(el, inst);

  if (typeof IntersectionObserver === 'function') {
    inst.io = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (entry.target !== el) continue;
        inst.inView = entry.isIntersecting && entry.intersectionRatio > 0.08;
      }
      reconcileActiveCovers();
    }, { threshold: [0, 0.08, 0.25, 0.6] });
    inst.io.observe(el);
  } else {
    inst.inView = true;
    reconcileActiveCovers();
  }

  return true;
}

export function pause(el) {
  const inst = instances.get(el);
  if (inst) inst.setPaused(true);
}

export function resume(el) {
  const inst = instances.get(el);
  if (inst && inst.inView && !inst.clicked && !inst.disposed) {
    inst.activate();
  }
}

export async function triggerClick(el) {
  const inst = instances.get(el);
  if (!inst || inst.disposed || inst.clicked) return;
  inst.clicked = true;
  tryStartFrameVideo(inst.frameEl);
  if (inst.playClickPulse) {
    try { await inst.playClickPulse(); } catch { }
  }
}

export function dispose(el) {
  if (!el) {
    for (const key of Array.from(instances.keys())) dispose(key);
    return;
  }
  const inst = instances.get(el);
  if (!inst) return;
  inst.disposed = true;
  if (inst.io) {
    inst.io.disconnect();
    inst.io = null;
  }
  if (inst.detachInstantClick) {
    try { inst.detachInstantClick(); } catch { }
    inst.detachInstantClick = null;
  }
  if (inst.cleanupRender) {
    try { inst.cleanupRender(); } catch { }
    inst.cleanupRender = null;
  }
  instances.delete(el);
  reconcileActiveCovers();
}
