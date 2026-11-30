/* ============================================================================
   product-video-cover.js — کاور تعاملی موشن برای ویدیوی معرفی محصول
   ----------------------------------------------------------------------------
   - مرجع حرکتی: ذرات فضایی کم‌نور + دکمه مرکزی + دو دستِ رو‌به‌رو هم که
     انگشت اشاره را به‌سمت مرکز دراز می‌کنند، مکث/لرزش ظریف دارند و عقب می‌کشند.
   - پالت اختصاصی سایت: آبی نیمه‌شب (#060D1E / #0B1F3A)، دست خطی آبی روشن
     (#60A5FA)، دست سایه‌روشن آبی سرمه‌ای (#1E3A8A / #3B82F6)، تأکید طلایی (#F59E0B).
   - مسیر A (پیش‌فرض): Three.js + GLTFLoader + مدل‌های محلی دست MIT + GSAP
   - مسیر B (پشتیبان): Canvas 2D ذرات + دو دست SVG خطی/سایه‌روشن بدون WebGL
   - حالت reduced-motion: پوستر ایستای تمیز بدون انیمیشن
   ============================================================================ */

const DEFAULT_CFG = {
  cycleDurationSec: 7.2,
  fadeOutMs: 400,
  desktopParticles: 240,
  mobileParticles: 90,
  liteDesktopParticles: 70,
  liteMobileParticles: 38,
  maxDpr: 2,
  models: {
    left: 'models/hands/left.glb',
    right: 'models/hands/right.glb'
  },
  palette: {
    bgTop: '#060D1E',
    bgBottom: '#0B1F3A',
    wireBlue: '#60A5FA',
    wireHighlight: '#BAE6FD',
    solidBase: '#162F66',
    solidRim: '#3B82F6',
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

  const cores = Number(navigator.hardwareConcurrency || 4);
  const mem = Number(navigator.deviceMemory || 4);
  const isMobile = /Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent || '') || window.innerWidth < 768;

  if (cores <= 2 || mem <= 2 || (isMobile && cores <= 4 && mem <= 2)) {
    return 'lite';
  }

  try {
    const testCanvas = document.createElement('canvas');
    const gl = testCanvas.getContext('webgl2', {
      powerPreference: 'high-performance',
      failIfMajorPerformanceCaveat: true
    });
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

  // حداکثر یک کاور در هر زمان بالای صفحه فعال باشد: نزدیک‌ترین به بالای دید با بیشترین دید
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
   ابزار هندسهٔ دست GLB: تشخیص لبه‌های کواد + بازسازی اسکلت + پوزینگ
   ============================================================================ */

function buildQuadNonIndexedGeometry(THREE, srcGeo, tipModelPos) {
  const posAttr = srcGeo.attributes.position;
  const indexAttr = srcGeo.index;
  const edgeTris = new Map();

  if (indexAttr) {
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
        const i0 = pairs[k][0];
        const i1 = pairs[k][1];
        const key = i0 < i1 ? `${i0}_${i1}` : `${i1}_${i0}`;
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
      if (dot <= 0.88) continue;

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
          if ((p0 === e0 && p1 === e1) || (p0 === e1 && p1 === e0)) continue;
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
    const metaArr = new Float32Array(vertCount * 2); // x: tipGlow, y: wristFade

    const keepKey = (i0, i1) => {
      const k = i0 < i1 ? `${i0}_${i1}` : `${i1}_${i0}`;
      return diagEdges.has(k) ? 0.0 : 1.0;
    };

    for (let t = 0; t < triCount; t++) {
      const a = idxArr[t * 3];
      const b = idxArr[t * 3 + 1];
      const c = idxArr[t * 3 + 2];
      // opposite edges: v0->edge(b,c), v1->edge(c,a), v2->edge(a,b)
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
        // محو شدن نرم انتهای ساعد/مچ (mچ حول +0.056 تا +0.078)
        const wristFade = Math.max(0.04, Math.min(1, (0.076 - vy) / 0.062));
        metaArr[vi * 2] = tipGlow;
        metaArr[vi * 2 + 1] = wristFade;
      }
    }

    nonIdx.setAttribute('aBary', new THREE.BufferAttribute(baryArr, 3));
    nonIdx.setAttribute('aEdgeMask', new THREE.BufferAttribute(maskArr, 3));
    nonIdx.setAttribute('aHandMeta', new THREE.BufferAttribute(metaArr, 2));
    return nonIdx;
  }

  return srcGeo.clone();
}

function poseHandSkeleton(THREE, rootScene, isLeft) {
  rootScene.updateMatrixWorld(true);
  const byName = new Map();
  let skinnedMesh = null;

  rootScene.traverse((obj) => {
    if (obj.isBone && obj.name) byName.set(obj.name, obj);
    if (obj.isSkinnedMesh && !skinnedMesh) skinnedMesh = obj;
  });

  // اتصال سلسله‌مراتبی واقعی استخوان‌ها (در فایل اصلی زیر Armature هم‌سطح‌اند)
  const fingerDefs = [
    { prefix: 'thumb', chain: ['wrist', 'thumb-metacarpal', 'thumb-phalanx-proximal', 'thumb-phalanx-distal', 'thumb-tip'] },
    { prefix: 'index', chain: ['wrist', 'index-finger-metacarpal', 'index-finger-phalanx-proximal', 'index-finger-phalanx-intermediate', 'index-finger-phalanx-distal', 'index-finger-tip'] },
    { prefix: 'middle', chain: ['wrist', 'middle-finger-metacarpal', 'middle-finger-phalanx-proximal', 'middle-finger-phalanx-intermediate', 'middle-finger-phalanx-distal', 'middle-finger-tip'] },
    { prefix: 'ring', chain: ['wrist', 'ring-finger-metacarpal', 'ring-finger-phalanx-proximal', 'ring-finger-phalanx-intermediate', 'ring-finger-phalanx-distal', 'ring-finger-tip'] },
    { prefix: 'pinky', chain: ['wrist', 'pinky-finger-metacarpal', 'pinky-finger-phalanx-proximal', 'pinky-finger-phalanx-intermediate', 'pinky-finger-phalanx-distal', 'pinky-finger-tip'] }
  ];

  for (const { chain } of fingerDefs) {
    for (let i = 0; i < chain.length - 1; i++) {
      const parent = byName.get(chain[i]);
      const child = byName.get(chain[i + 1]);
      if (parent && child && child.parent !== parent) {
        parent.attach(child);
      }
    }
  }
  rootScene.updateMatrixWorld(true);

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
  // شست به آرامی به سمت داخل کف دست جمع می‌شود تا سیلوئت مثل مرجع تمیز باشد
  rotateInModelSpace('thumb-metacarpal', [0.05 * s, 0.85 * s, 0.45 * s], 0.56);
  rotateInModelSpace('thumb-phalanx-proximal', [0.1 * s, 0.2 * s, s], 0.38);
  rotateInModelSpace('thumb-phalanx-distal', [0, 0, s], 0.34);

  // انگشت اشاره: کشیده و کمی آمادهٔ لمس
  rotateInModelSpace('index-finger-phalanx-proximal', [0, 0, s], -0.10);
  rotateInModelSpace('index-finger-phalanx-intermediate', [0, 0, s], 0.05);
  rotateInModelSpace('index-finger-phalanx-distal', [0, 0, s], 0.04);

  // سه انگشت دیگر با انحنای طبیعی رو به کف دست
  rotateInModelSpace('middle-finger-phalanx-proximal', [0, 0, s], 0.56);
  rotateInModelSpace('middle-finger-phalanx-intermediate', [0, 0, s], 0.66);
  rotateInModelSpace('middle-finger-phalanx-distal', [0, 0, s], 0.38);

  rotateInModelSpace('ring-finger-phalanx-proximal', [0, 0, s], 0.76);
  rotateInModelSpace('ring-finger-phalanx-intermediate', [0, 0, s], 0.84);
  rotateInModelSpace('ring-finger-phalanx-distal', [0, 0, s], 0.48);

  rotateInModelSpace('pinky-finger-phalanx-proximal', [0, 0, s], 0.90);
  rotateInModelSpace('pinky-finger-phalanx-intermediate', [0, 0, s], 0.92);
  rotateInModelSpace('pinky-finger-phalanx-distal', [0, 0, s], 0.54);

  rootScene.updateMatrixWorld(true);

  const tipBone = byName.get('index-finger-tip');
  const tipWorld = new THREE.Vector3(0, -0.114, -0.011);
  if (tipBone) tipBone.getWorldPosition(tipWorld);

  // موقعیت نوک در فضای مدل اولیه برای گرادیانت حرارتی نوک انگشت
  const tipBindApprox = new THREE.Vector3(isLeft ? -0.025 : 0.027, -0.114, -0.011);

  return { skinnedMesh, tipInRoot: tipWorld, tipBindApprox };
}

function buildHandBasisQuaternion(THREE, isLeft, fingersDirArr, backHintArr) {
  const f = new THREE.Vector3(...fingersDirArr).normalize();
  const Y = f.clone().negate();
  const backHint = new THREE.Vector3(...backHintArr);
  const bOrth = backHint.sub(Y.clone().multiplyScalar(backHint.dot(Y))).normalize();
  const X = isLeft ? bOrth.clone().negate() : bOrth.clone();
  const Z = new THREE.Vector3().crossVectors(X, Y).normalize();
  const m = new THREE.Matrix4().makeBasis(X, Y, Z);
  return new THREE.Quaternion().setFromRotationMatrix(m);
}

function createWireframeQuadMaterial(THREE, uniforms) {
  const mat = new THREE.MeshStandardMaterial({
    color: new THREE.Color('#091632'),
    emissive: new THREE.Color('#060D1E'),
    roughness: 0.5,
    metalness: 0.1,
    transparent: true,
    depthWrite: false,
    side: THREE.DoubleSide
  });

  mat.onBeforeCompile = (shader) => {
    shader.uniforms.uTouchGlow = uniforms.uTouchGlow;
    shader.uniforms.uWireOpacity = uniforms.uWireOpacity;
    shader.uniforms.uLineThickness = uniforms.uLineThickness;
    shader.uniforms.uWireColor = uniforms.uWireColor;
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
        uniform vec3 uWireColor;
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
        float facing = gl_FrontFacing ? 1.0 : 0.24;
        float wrist = vHandMeta.y;
        float tip = vHandMeta.x * uTouchGlow;
        vec3 lineCol = mix(uWireColor, uGoldColor, clamp(tip * 0.85, 0.0, 1.0));
        float fillAlpha = gl_FrontFacing ? 0.06 * wrist : 0.0;
        float lineAlpha = edge * uWireOpacity * facing * wrist;
        gl_FragColor.rgb = mix(gl_FragColor.rgb * 0.45, lineCol * (1.0 + tip * 0.45), clamp(edge, 0.0, 1.0));
        gl_FragColor.a = max(fillAlpha, lineAlpha);`
      );
  };
  return mat;
}

function createSolidHandMaterial(THREE, uniforms) {
  const mat = new THREE.MeshStandardMaterial({
    color: new THREE.Color('#1B3B7B'),
    emissive: new THREE.Color('#091738'),
    emissiveIntensity: 0.65,
    roughness: 0.42,
    metalness: 0.16,
    transparent: true,
    depthWrite: true,
    side: THREE.FrontSide
  });

  mat.onBeforeCompile = (shader) => {
    shader.uniforms.uTouchGlow = uniforms.uTouchGlow;
    shader.uniforms.uSolidWireColor = uniforms.uSolidWireColor;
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
        uniform vec3 uSolidWireColor;
        uniform vec3 uGoldColor;
        varying vec3 vBary;
        varying vec3 vEdgeMask;
        varying vec2 vHandMeta;`
      )
      .replace(
        '#include <dithering_fragment>',
        `#include <dithering_fragment>
        vec3 dB = fwidth(vBary);
        vec3 a3 = smoothstep(vec3(0.0), max(dB * 1.15, vec3(0.0005)), vBary);
        vec3 masked = mix(vec3(1.0), a3, vEdgeMask);
        float edge = 1.0 - min(min(masked.x, masked.y), masked.z);
        float wrist = vHandMeta.y;
        float tip = vHandMeta.x;
        // سایه‌روشن نرم همراه با شبکه بسیار لطیف و درخشش طلایی هنگام تماس
        vec3 glowCol = mix(uSolidWireColor, uGoldColor, clamp(tip * uTouchGlow * 0.95, 0.0, 1.0));
        gl_FragColor.rgb = mix(gl_FragColor.rgb, glowCol, edge * (0.22 + 0.35 * tip * uTouchGlow));
        gl_FragColor.rgb += uGoldColor * (tip * uTouchGlow * 0.38);
        gl_FragColor.a = wrist;`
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
   مسیر A: WebGL2 Three.js + مدل دست سه‌بعدی + GSAP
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
  renderer.toneMappingExposure = 1.15;

  const scene = new THREE.Scene();
  scene.fog = new THREE.FogExp2(DEFAULT_CFG.palette.bgTop, 0.065);

  const width = Math.max(el.clientWidth || 720, 300);
  const height = Math.max(el.clientHeight || 405, 169);
  const camera = new THREE.PerspectiveCamera(36, width / height, 0.1, 40);
  camera.position.set(0, 0, 5.2);
  renderer.setSize(width, height, false);

  // نورپردازی نرم و سینمایی در طیف آبی و طلایی
  const ambient = new THREE.AmbientLight('#476CA8', 0.85);
  const keyLight = new THREE.DirectionalLight('#DCEBFF', 1.65);
  keyLight.position.set(2.2, 3.4, 3.8);
  const rimLight = new THREE.DirectionalLight('#60A5FA', 1.35);
  rimLight.position.set(-3.2, -1.6, -1.5);
  const centerGoldLight = new THREE.PointLight(DEFAULT_CFG.palette.accentGold, 0.4, 3.6, 2);
  centerGoldLight.position.set(0, 0, 0.35);
  scene.add(ambient, keyLight, rimLight, centerGoldLight);

  // ذرات ریز و کم‌نور ستاره‌مانند (THREE.Points)
  const particleTotal = isMobile ? DEFAULT_CFG.mobileParticles : DEFAULT_CFG.desktopParticles;
  const pPos = new Float32Array(particleTotal * 3);
  const pCol = new Float32Array(particleTotal * 3);
  const pVel = new Float32Array(particleTotal * 2);
  const cWhiteBlue = new THREE.Color('#DBEAFE');
  const cSoftBlue = new THREE.Color('#60A5FA');
  const cWarmStar = new THREE.Color('#FDE68A');

  for (let i = 0; i < particleTotal; i++) {
    pPos[i * 3] = (Math.random() - 0.5) * 8.2;
    pPos[i * 3 + 1] = (Math.random() - 0.5) * 4.8;
    pPos[i * 3 + 2] = -0.6 - Math.random() * 6.0;
    pVel[i * 2] = (Math.random() - 0.5) * 0.025;
    pVel[i * 2 + 1] = 0.015 + Math.random() * 0.032;

    const r = Math.random();
    const c = r > 0.88 ? cWarmStar : (r > 0.45 ? cWhiteBlue : cSoftBlue);
    const dim = 0.42 + Math.random() * 0.58;
    pCol[i * 3] = c.r * dim;
    pCol[i * 3 + 1] = c.g * dim;
    pCol[i * 3 + 2] = c.b * dim;
  }

  const particleGeo = new THREE.BufferGeometry();
  particleGeo.setAttribute('position', new THREE.BufferAttribute(pPos, 3));
  particleGeo.setAttribute('color', new THREE.BufferAttribute(pCol, 3));
  const starTex = createStarSpriteTexture(THREE);
  const particleMat = new THREE.PointsMaterial({
    size: isMobile ? 0.082 : 0.068,
    map: starTex,
    vertexColors: true,
    transparent: true,
    opacity: 0.72,
    depthWrite: false,
    blending: THREE.AdditiveBlending
  });
  const stars = new THREE.Points(particleGeo, particleMat);
  scene.add(stars);

  // حلقهٔ نوری زرد/طلایی ظریف در محل تماس نزدیک دکمه
  const ringGeo = new THREE.RingGeometry(0.24, 0.275, 48);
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
    uLineThickness: { value: isMobile ? 1.45 : 1.25 },
    uWireColor: { value: new THREE.Color(DEFAULT_CFG.palette.wireBlue) },
    uSolidWireColor: { value: new THREE.Color(DEFAULT_CFG.palette.solidRim) },
    uGoldColor: { value: new THREE.Color(DEFAULT_CFG.palette.accentGold) }
  };

  // آماده‌سازی دست بالا-چپ (خطی سیمی آبی روشن)
  const leftRoot = freshLeft.scene;
  const leftPose = poseHandSkeleton(THREE, leftRoot, true);
  if (leftPose.skinnedMesh) {
    const oldGeo = leftPose.skinnedMesh.geometry;
    leftPose.skinnedMesh.geometry = buildQuadNonIndexedGeometry(THREE, oldGeo, leftPose.tipBindApprox);
    oldGeo.dispose();
    leftPose.skinnedMesh.material = createWireframeQuadMaterial(THREE, uniforms);
    leftPose.skinnedMesh.frustumCulled = false;
  }

  // آماده‌سازی دست پایین-راست (سایه‌روشن نرم + مش ظریف)
  const rightRoot = freshRight.scene;
  const rightPose = poseHandSkeleton(THREE, rightRoot, false);
  if (rightPose.skinnedMesh) {
    const oldGeo = rightPose.skinnedMesh.geometry;
    rightPose.skinnedMesh.geometry = buildQuadNonIndexedGeometry(THREE, oldGeo, rightPose.tipBindApprox);
    oldGeo.dispose();
    rightPose.skinnedMesh.material = createSolidHandMaterial(THREE, uniforms);
    rightPose.skinnedMesh.frustumCulled = false;
  }

  const leftAnchor = new THREE.Group();
  const rightAnchor = new THREE.Group();
  leftAnchor.add(leftRoot);
  rightAnchor.add(rightRoot);
  scene.add(leftAnchor, rightAnchor);

  const computeHandLayout = (w, h) => {
    const asp = w / Math.max(h, 1);
    const narrow = w < 600 || asp < 1.5;
    const scale = narrow ? 13.8 : 16.5;

    leftRoot.scale.setScalar(scale);
    rightRoot.scale.setScalar(scale);

    // جهت‌گیری دقیق: دست بالا-چپ رو به پایین-راست، دست پایین-راست رو به بالا-چپ
    const leftQ = buildHandBasisQuaternion(THREE, true, [0.90, -0.44, 0.08], [0.35, 0.86, 0.42]);
    const rightQ = buildHandBasisQuaternion(THREE, false, [-0.88, 0.47, 0.08], [0.35, 0.86, 0.42]);
    leftRoot.quaternion.copy(leftQ);
    rightRoot.quaternion.copy(rightQ);
    leftRoot.position.set(0, 0, 0);
    rightRoot.position.set(0, 0, 0);
    leftRoot.updateMatrixWorld(true);
    rightRoot.updateMatrixWorld(true);

    // محاسبه offset تا مرکز دست همیشه بر مبنای نوک انگشت اشاره تراز شود (مستقل از position لنگر)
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

    const restDistX = narrow ? 0.92 : 1.05;
    const restDistY = narrow ? 0.42 : 0.46;
    const nearDistX = narrow ? 0.34 : 0.36;
    const nearDistY = narrow ? 0.14 : 0.15;
    const touchDistX = narrow ? 0.25 : 0.27;
    const touchDistY = narrow ? 0.10 : 0.11;

    return { restDistX, restDistY, nearDistX, nearDistY, touchDistX, touchDistY };
  };

  let layout = computeHandLayout(width, height);

  // وضعیت متحرک‌سازی‌شده توسط GSAP + تعامل هاور
  const motion = {
    reach: 0,       // 0 = استراحت در کنار، 1 = آستانه تماس، 1.15 = لمس کلیک
    tremble: 0,     // نوسان ظریف لحظه تماس
    touchGlow: 0,
    rippleScale: 1,
    rippleAlpha: 0,
    hoverReach: 0,
    mouseX: 0,
    mouseY: 0,
    smoothMouseX: 0,
    smoothMouseY: 0
  };

  const applyFrameState = (dt) => {
    const reachTotal = Math.min(1.22, motion.reach + motion.hoverReach * 0.14);
    const lx = -layout.restDistX + (layout.restDistX - layout.nearDistX) * Math.min(1, reachTotal)
      + (reachTotal > 1 ? (reachTotal - 1) * (layout.nearDistX - layout.touchDistX) / 0.2 : 0);
    const ly = layout.restDistY - (layout.restDistY - layout.nearDistY) * Math.min(1, reachTotal)
      - (reachTotal > 1 ? (reachTotal - 1) * (layout.nearDistY - layout.touchDistY) / 0.2 : 0);

    const rx = layout.restDistX - (layout.restDistX - layout.nearDistX) * Math.min(1, reachTotal)
      - (reachTotal > 1 ? (reachTotal - 1) * (layout.nearDistX - layout.touchDistX) / 0.2 : 0);
    const ry = -layout.restDistY + (layout.restDistY - layout.nearDistY) * Math.min(1, reachTotal)
      + (reachTotal > 1 ? (reachTotal - 1) * (layout.nearDistY - layout.touchDistY) / 0.2 : 0);

    // نوسان میکروسکوپی + پارالاکس ماوس
    motion.smoothMouseX += (motion.mouseX - motion.smoothMouseX) * Math.min(1, dt * 6);
    motion.smoothMouseY += (motion.mouseY - motion.smoothMouseY) * Math.min(1, dt * 6);

    const t = performance.now() * 0.001;
    const jitX = Math.sin(t * 17.3) * 0.009 * motion.tremble;
    const jitY = Math.cos(t * 21.7) * 0.009 * motion.tremble;
    const floatY = Math.sin(t * 1.1) * 0.018;

    leftAnchor.position.set(
      lx + jitX + motion.smoothMouseX * 0.09,
      ly + jitY + floatY + motion.smoothMouseY * 0.07,
      0
    );
    rightAnchor.position.set(
      rx - jitX * 0.8 + motion.smoothMouseX * 0.11,
      ry - jitY * 0.8 - floatY * 0.8 + motion.smoothMouseY * 0.08,
      0.08
    );

    leftAnchor.rotation.z = -0.04 * (1 - Math.min(1, reachTotal)) + motion.smoothMouseX * 0.03;
    rightAnchor.rotation.z = -0.04 * (1 - Math.min(1, reachTotal)) - motion.smoothMouseX * 0.03;

    // حرکت بسیار کم دوربین
    camera.position.x = Math.sin(t * 0.42) * 0.045 + motion.smoothMouseX * 0.10;
    camera.position.y = Math.cos(t * 0.36) * 0.035 + motion.smoothMouseY * 0.08;
    camera.lookAt(0, 0, 0);

    // به‌روزرسانی ذرات شناور
    const posArr = particleGeo.attributes.position.array;
    for (let i = 0; i < particleTotal; i++) {
      posArr[i * 3] += pVel[i * 2] * dt;
      posArr[i * 3 + 1] += pVel[i * 2 + 1] * dt;
      if (posArr[i * 3 + 1] > 2.5) posArr[i * 3 + 1] = -2.5;
      if (posArr[i * 3] > 4.2) posArr[i * 3] = -4.2;
      if (posArr[i * 3] < -4.2) posArr[i * 3] = 4.2;
    }
    particleGeo.attributes.position.needsUpdate = true;
    stars.rotation.z = t * 0.008;

    uniforms.uTouchGlow.value = motion.touchGlow;
    centerGoldLight.intensity = 0.35 + motion.touchGlow * 1.8;
    rippleMesh.scale.setScalar(motion.rippleScale);
    ringMat.opacity = motion.rippleAlpha;
  };

  // تایم‌لاین سینمایی GSAP (~7.2 ثانیه، تکرار بی‌نهایت)
  let tl = null;
  if (gsap) {
    tl = gsap.timeline({ repeat: -1 });
    tl.to(motion, { reach: 1.0, duration: 2.35, ease: 'power2.inOut' }, 0)
      .to(motion, { tremble: 1.0, touchGlow: 0.9, duration: 0.45, ease: 'sine.inOut' }, 2.15)
      .fromTo(motion, { rippleScale: 1.0, rippleAlpha: 0 }, { rippleScale: 2.4, rippleAlpha: 0.65, duration: 0.65, ease: 'power2.out' }, 2.45)
      .to(motion, { rippleAlpha: 0, duration: 0.7, ease: 'power1.out' }, 3.1)
      .to(motion, { tremble: 0, touchGlow: 0, duration: 0.5, ease: 'sine.out' }, 3.85)
      .to(motion, { reach: 0.0, duration: 2.35, ease: 'power2.inOut' }, 4.25)
      .to({}, { duration: 0.6 });
  }

  // هاور دسکتاپ (پارالاکس ملایم + نزدیک‌تر شدن دست‌ها)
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
    gsap.to(motion, { hoverReach: 1, duration: 0.4, ease: 'power2.out' });
  };
  const onPointerLeave = () => {
    if (touch || inst.clicked || !gsap) return;
    gsap.to(motion, { hoverReach: 0, mouseX: 0, mouseY: 0, duration: 0.5, ease: 'power2.out' });
  };

  if (!touch) {
    stageContainer.addEventListener('pointermove', onPointerMove, { passive: true });
    stageContainer.addEventListener('pointerenter', onPointerEnter, { passive: true });
    stageContainer.addEventListener('pointerleave', onPointerLeave, { passive: true });
  }

  // ResizeObserver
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

  // حلقه رندر + پایش افت فریم خودکار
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
        // افت مداوم به <30fps -> سوییچ خودکار به مسیر B سبک
        inst.cleanupRender();
        inst.tier = 'lite';
        mountLiteCover(inst);
        return;
      }
    } else if (slowFrames > 0) {
      slowFrames = Math.max(0, slowFrames - 1);
    }

    if (!gsap) {
      // fallback اگر GSAP به هر دلیل لود نشد
      const cyc = ((now * 0.001) % DEFAULT_CFG.cycleDurationSec) / DEFAULT_CFG.cycleDurationSec;
      const wave = 0.5 - 0.5 * Math.cos(cyc * Math.PI * 2);
      motion.reach = wave;
      motion.touchGlow = wave > 0.85 ? (wave - 0.85) / 0.15 : 0;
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
   مسیر B و Reduced-Motion: دو دست SVG خطی/سایه‌روشن + ذرات Canvas 2D سبک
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
  const gGold = `pvcTipGold-${uid}`;

  svg.innerHTML = `
    <defs>
      <linearGradient id="${gWire}" x1="0%" y1="0%" x2="100%" y2="100%">
        <stop offset="0%" stop-color="#60A5FA" stop-opacity="0.06"/>
        <stop offset="30%" stop-color="#60A5FA" stop-opacity="0.78"/>
        <stop offset="100%" stop-color="#BAE6FD" stop-opacity="0.96"/>
      </linearGradient>
      <linearGradient id="${gSolid}" x1="100%" y1="100%" x2="0%" y2="0%">
        <stop offset="0%" stop-color="#0B1F3A" stop-opacity="0.25"/>
        <stop offset="38%" stop-color="#1E3A8A" stop-opacity="0.92"/>
        <stop offset="100%" stop-color="#3B82F6" stop-opacity="0.96"/>
      </linearGradient>
      <radialGradient id="${gGold}" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stop-color="#FDE68A" stop-opacity="0.95"/>
        <stop offset="55%" stop-color="#F59E0B" stop-opacity="0.45"/>
        <stop offset="100%" stop-color="#F59E0B" stop-opacity="0"/>
      </radialGradient>
    </defs>

    <!-- دست بالا-چپ: سیمی خطی در طیف آبی روشن -->
    <g class="pvc-svg-hand pvc-svg-hand--left" transform="translate(${isStatic ? 24 : 0}, ${isStatic ? 12 : 0})">
      <g fill="none" stroke="url(#${gWire})" stroke-width="1.35" stroke-linecap="round" stroke-linejoin="round">
        <!-- طرح مچ، کف دست و انگشت اشاره کشیده -->
        <path d="M-24 28 C58 58, 128 84, 186 112 C232 134, 274 162, 326 196 C334 202, 328 212, 316 208 C272 191, 228 175, 192 178 C178 194, 170 218, 152 224 C140 227, 134 214, 140 198 C120 214, 100 224, 86 214 C75 206, 86 184, 96 172 C52 178, 12 162, -26 130 Z"/>
        <!-- انگشت شست جمع‌شده -->
        <path d="M134 176 C122 198, 92 222, 66 226 C52 228, 48 214, 62 200 C80 184, 98 168, 114 156"/>
        <!-- خطوط عرضی کواد روی ساعد و کف دست -->
        <path d="M22 46 Q12 88 18 148" opacity="0.55"/>
        <path d="M56 58 Q46 102 52 162" opacity="0.68"/>
        <path d="M92 72 Q82 114 88 172" opacity="0.78"/>
        <path d="M128 86 Q118 128 124 176" opacity="0.86"/>
        <path d="M164 102 Q156 142 162 178" opacity="0.9"/>
        <path d="M204 122 Q198 152 204 178" opacity="0.92"/>
        <path d="M246 146 Q240 168 246 186" opacity="0.94"/>
        <path d="M286 171 Q282 186 286 198" opacity="0.96"/>
        <!-- خطوط طولی مش -->
        <path d="M-8 56 C74 88, 158 124, 294 188" opacity="0.72"/>
        <path d="M-12 84 C68 116, 148 148, 258 186" opacity="0.62"/>
        <path d="M-14 112 C56 138, 118 160, 178 176" opacity="0.5"/>
      </g>
      <circle class="pvc-svg-tip-glow" cx="326" cy="202" r="18" fill="url(#${gGold})" opacity="${isStatic ? 0.55 : 0}"/>
    </g>

    <!-- دست پایین-راست: سایه‌روشن نرم سرمه‌ای-آبی با خط ظریف -->
    <g class="pvc-svg-hand pvc-svg-hand--right" transform="translate(${isStatic ? -24 : 0}, ${isStatic ? -12 : 0})">
      <path d="M824 416 C742 384, 672 356, 614 328 C568 306, 526 278, 474 244 C466 238, 472 228, 484 232 C528 249, 572 265, 608 262 C622 246, 630 222, 648 216 C660 213, 666 226, 660 242 C680 226, 700 216, 714 226 C725 234, 714 256, 704 268 C748 262, 788 278, 826 310 Z"
            fill="url(#${gSolid})" stroke="#60A5FA" stroke-opacity="0.34" stroke-width="1.2"/>
      <path d="M666 264 C678 242, 708 218, 734 214 C748 212, 752 226, 738 240 C720 256, 702 272, 686 284"
            fill="none" stroke="#93C5FD" stroke-opacity="0.35" stroke-width="1.2"/>
      <circle class="pvc-svg-tip-glow" cx="474" cy="238" r="18" fill="url(#${gGold})" opacity="${isStatic ? 0.55 : 0}"/>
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
  const tipGlows = svg.querySelectorAll('.pvc-svg-tip-glow');
  const stageContainer = el.closest('.pvc-stage') || el;
  const touch = isTouchDevice();

  let tl = null;
  if (gsap && leftHand && rightHand) {
    tl = gsap.timeline({ repeat: -1 });
    tl.to(leftHand, { x: 46, y: 24, duration: 2.35, ease: 'power2.inOut' }, 0)
      .to(rightHand, { x: -46, y: -24, duration: 2.35, ease: 'power2.inOut' }, 0)
      .to(tipGlows, { attr: { opacity: 0.9 }, duration: 0.45, ease: 'sine.inOut' }, 2.15)
      .to(leftHand, { x: 48, y: 25, duration: 0.14, repeat: 6, yoyo: true, ease: 'sine.inOut' }, 2.45)
      .to(rightHand, { x: -48, y: -25, duration: 0.14, repeat: 6, yoyo: true, ease: 'sine.inOut' }, 2.45)
      .to(tipGlows, { attr: { opacity: 0 }, duration: 0.45 }, 3.85)
      .to(leftHand, { x: 0, y: 0, duration: 2.35, ease: 'power2.inOut' }, 4.25)
      .to(rightHand, { x: 0, y: 0, duration: 2.35, ease: 'power2.inOut' }, 4.25)
      .to({}, { duration: 0.6 });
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
    if (gsap && leftHand && rightHand) {
      gsap.to(leftHand, { x: 56, y: 30, duration: 0.16, ease: 'power2.out' });
      gsap.to(rightHand, { x: -56, y: -30, duration: 0.16, ease: 'power2.out' });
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
   رابط عمومی (C# JS Interop)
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

  inst.frameEl = frameEl;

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
