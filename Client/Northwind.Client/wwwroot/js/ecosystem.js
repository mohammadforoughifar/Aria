/* ============================================================================
   بخش «تمام فرایندهای سازمان شما، در یک سیستم یکپارچه»
   ----------------------------------------------------------------------------
   · چرخ‌دندهٔ بیضوی تعاملی ماژول‌ها (Rx = 150, Ry = 250, S = 27°, SP = 6°/s)
   · رسم خودکار خطوط اتصالِ SVG میان «ابزارهای پراکنده»، «سازمان شما» و
     ماژول‌های یکپارچه، همراه با حرکت نقطهٔ پالس طلایی روی مسیر ماژول فعال
   · انیمیشن ورودِ اسکرولی + چرخش نرم روی کلیک/کیبورد بدون نیاز به CDN خارجی
   ============================================================================ */

const SVG_NS = 'http://www.w3.org/2000/svg';

function mkSvg(tag, attrs) {
  const el = document.createElementNS(SVG_NS, tag);
  if (attrs) {
    for (const [k, v] of Object.entries(attrs)) {
      el.setAttribute(k, String(v));
    }
  }
  return el;
}

function translateXOf(el) {
  if (!el || !window.getComputedStyle) return 0;
  const tr = window.getComputedStyle(el).transform;
  if (!tr || tr === 'none') return 0;
  try {
    return new DOMMatrixReadOnly(tr).m41 || 0;
  } catch {
    const m = tr.match(/matrix\([^,]+,[^,]+,[^,]+,[^,]+,\s*([-\d.]+)/);
    return m ? parseFloat(m[1]) || 0 : 0;
  }
}

function easeInOutCubic(p) {
  return p < 0.5 ? 4 * p * p * p : 1 - Math.pow(-2 * p + 2, 3) / 2;
}

function easeInOutSine(p) {
  return -(Math.cos(Math.PI * p) - 1) / 2;
}

export function create(rootEl) {
  if (!rootEl) return { update() {}, destroy() {} };

  const stage = rootEl.querySelector('[data-us-stage]');
  const svg = rootEl.querySelector('[data-us-lines]');
  const bc = rootEl.querySelector('[data-us-bc]');
  const hub = rootEl.querySelector('[data-us-hub]');
  const wheel = rootEl.querySelector('[data-us-wheel]');

  if (!stage || !svg || !bc || !hub || !wheel) {
    return { update() {}, destroy() {} };
  }

  const lis = Array.from(wheel.querySelectorAll('.us-m'));
  const N = lis.length;
  if (N === 0) return { update() {}, destroy() {} };

  const S = 27;
  const T = S * N;
  const half = T / 2;
  const Rx = 150;
  const Ry = 250;
  const SP = 6; // درجه در ثانیه

  const wideQuery = window.matchMedia('(min-width: 900px)');
  const reduceQuery = window.matchMedia('(prefers-reduced-motion: reduce)');
  const reduce = !!reduceQuery.matches;

  const st = { b: 0 };
  let hov = false;
  let busy = false;
  let vis = true;
  let cur = -1;
  let G = null;
  let cons = [];
  let pulse = null;
  let destroyed = false;

  let mainRaf = null;
  let wheelTween = null;
  let pulseAnim = null;
  let lastTs = performance.now();

  if (reduce) {
    stage.classList.add('is-in');
  } else {
    stage.classList.add('has-anim');
  }

  function ang(i) {
    return ((st.b + i * S + half) % T + T) % T - half;
  }

  function clearMobileInline() {
    lis.forEach((li) => {
      li.style.transform = '';
      li.style.opacity = '';
      li.style.zIndex = '';
      li.style.pointerEvents = '';
    });
  }

  function triggerPulse(i) {
    pulseAnim = null;
    if (!pulse) return;
    const c = cons[i];
    if (!c || reduce || !wideQuery.matches || typeof c.getTotalLength !== 'function') {
      pulse.style.opacity = '0';
      return;
    }

    let len = 0;
    try {
      len = c.getTotalLength();
    } catch {
      len = 0;
    }
    if (!len) {
      pulse.style.opacity = '0';
      return;
    }

    pulse.style.opacity = '1';
    pulseAnim = {
      path: c,
      len,
      start: performance.now(),
      duration: 1100
    };
  }

  function setActive(i) {
    cur = i;
    lis.forEach((li, k) => {
      const active = k === i;
      li.classList.toggle('is-on', active);
      li.setAttribute('aria-current', active ? 'true' : 'false');
    });
    cons.forEach((c, k) => {
      c.classList.toggle('is-on', k === i);
    });
    triggerPulse(i);
  }

  function layout() {
    if (destroyed) return;
    if (!wideQuery.matches) return;

    let best = 0;
    let bd = 999;

    lis.forEach((li, i) => {
      const a = ang(i);
      const r = (a * Math.PI) / 180;
      const c = Math.max(0, Math.cos(r));
      const x = Rx * Math.cos(r);
      const y = Ry * Math.sin(r);
      const sc = 0.7 + 0.3 * c;

      li.style.transform = `translate3d(${x.toFixed(1)}px, calc(-50% + ${y.toFixed(1)}px), 0) scale(${sc.toFixed(3)})`;
      li.style.opacity = Math.pow(c, 1.5).toFixed(3);
      li.style.zIndex = String(Math.round(c * 10));
      li.style.pointerEvents = c < 0.3 ? 'none' : 'auto';

      if (Math.abs(a) < bd) {
        bd = Math.abs(a);
        best = i;
      }

      const cn = cons[i];
      if (cn && G) {
        const px = G.wl + x + 9;
        const py = G.wcy + y;
        const A = Math.atan2(py - G.hy, px - G.hx);
        const sx = G.hx + Math.cos(A) * 100;
        const sy = G.hy + Math.sin(A) * 100;
        cn.setAttribute(
          'd',
          `M${sx.toFixed(1)} ${sy.toFixed(1)} C${(sx + (px - sx) * 0.55).toFixed(1)} ${sy.toFixed(1)} ${(px - 70).toFixed(1)} ${py.toFixed(1)} ${px.toFixed(1)} ${py.toFixed(1)}`
        );
        cn.style.opacity = (Math.pow(c, 1.5) * (i === cur ? 1 : 0.45)).toFixed(3);
      }
    });

    if (best !== cur) {
      setActive(best);
    }
  }

  function build() {
    if (destroyed) return;
    cons = [];
    pulse = null;
    pulseAnim = null;

    if (!wideQuery.matches) {
      svg.textContent = '';
      clearMobileInline();
      // در موبایل اولین آیتم یا آیتم فعال برجسته بماند
      if (cur < 0) setActive(0);
      return;
    }

    const sr = stage.getBoundingClientRect();
    const h = hub.getBoundingClientRect();
    const w = wheel.getBoundingClientRect();
    const b = bc.getBoundingClientRect();

    if (sr.width <= 0 || sr.height <= 0) return;

    G = {
      hx: h.left + h.width / 2 - sr.left,
      hy: h.top + h.height / 2 - sr.top,
      wl: w.left - sr.left - translateXOf(wheel),
      wcy: w.top + w.height / 2 - sr.top,
      bx: b.right - sr.left - translateXOf(bc),
      by: b.top + b.height / 2 - sr.top
    };

    svg.setAttribute('viewBox', `0 0 ${sr.width} ${sr.height}`);
    svg.textContent = '';

    const frag = document.createDocumentFragment();
    const R = 100;

    for (let k = -2; k <= 2; k++) {
      frag.appendChild(
        mkSvg('path', {
          class: 'us-dl',
          d: `M${G.bx.toFixed(1)} ${(G.by + k * 34).toFixed(1)} L${(G.hx - R - 6).toFixed(1)} ${(G.hy + k * 9).toFixed(1)}`
        })
      );
    }

    const ax = G.wl + 9;
    frag.appendChild(
      mkSvg('path', {
        class: 'us-arc',
        d: `M${ax.toFixed(1)} ${(G.wcy - Ry).toFixed(1)} A${Rx} ${Ry} 0 0 1 ${ax.toFixed(1)} ${(G.wcy + Ry).toFixed(1)}`
      })
    );

    cons = lis.map(() => {
      const p = mkSvg('path', { class: 'us-cn' });
      frag.appendChild(p);
      return p;
    });

    pulse = mkSvg('circle', { class: 'us-pulse', r: '5', cx: '0', cy: '0' });
    pulse.style.opacity = '0';
    frag.appendChild(pulse);

    svg.appendChild(frag);
    layout();
  }

  function selectModule(i) {
    if (!wideQuery.matches || destroyed) return;
    const a = ang(i);
    if (reduce) {
      st.b -= a;
      wheelTween = null;
      busy = false;
      layout();
      return;
    }

    busy = true;
    wheelTween = {
      from: st.b,
      to: st.b - a,
      start: performance.now(),
      duration: 900
    };
  }

  function frame(ts) {
    if (destroyed) return;
    mainRaf = requestAnimationFrame(frame);

    const dt = Math.min(0.05, Math.max(0, (ts - lastTs) / 1000));
    lastTs = ts;

    if (wheelTween) {
      const p = Math.min(1, (ts - wheelTween.start) / wheelTween.duration);
      const eased = easeInOutCubic(p);
      st.b = wheelTween.from + (wheelTween.to - wheelTween.from) * eased;
      if (p >= 1) {
        st.b = wheelTween.to;
        wheelTween = null;
        busy = false;
      }
      layout();
    } else if (vis && wideQuery.matches) {
      if (!hov && !busy && !reduce) {
        st.b -= SP * dt;
      }
      layout();
    }

    if (pulseAnim && pulse) {
      const p = Math.min(1, (ts - pulseAnim.start) / pulseAnim.duration);
      const eased = easeInOutSine(p);
      try {
        const pt = pulseAnim.path.getPointAtLength(eased * pulseAnim.len);
        pulse.setAttribute('cx', pt.x.toFixed(1));
        pulse.setAttribute('cy', pt.y.toFixed(1));
      } catch {
        pulse.style.opacity = '0';
        pulseAnim = null;
      }
      if (p >= 1 && pulseAnim) {
        pulse.style.opacity = '0';
        pulseAnim = null;
      }
    }
  }

  /* ---------------- رویدادها و دیده‌بان‌ها ---------------- */

  const clickHandlers = lis.map((li, i) => {
    const onClick = () => selectModule(i);
    const onKey = (e) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        selectModule(i);
      }
    };
    li.addEventListener('click', onClick);
    li.addEventListener('keydown', onKey);
    return { li, onClick, onKey };
  });

  const onPointerEnter = (e) => {
    if (e.pointerType === 'mouse' || !e.pointerType) hov = true;
  };
  const onPointerLeave = () => {
    hov = false;
  };
  wheel.addEventListener('pointerenter', onPointerEnter);
  wheel.addEventListener('pointerleave', onPointerLeave);

  const onResize = () => build();
  window.addEventListener('resize', onResize);

  const onWideChange = () => build();
  if (typeof wideQuery.addEventListener === 'function') {
    wideQuery.addEventListener('change', onWideChange);
  }

  const onStageTransitionEnd = (e) => {
    if (e.target === bc || e.target === wheel || e.target === hub) {
      build();
    }
  };
  stage.addEventListener('transitionend', onStageTransitionEnd);

  let revealIo = null;
  let visIo = null;

  if ('IntersectionObserver' in window) {
    if (!reduce) {
      const checkReveal = () => {
        const rect = stage.getBoundingClientRect();
        if (rect.top <= (window.innerHeight || 900) * 0.88) {
          stage.classList.add('is-in');
          if (revealIo) {
            revealIo.disconnect();
            revealIo = null;
          }
          return true;
        }
        return false;
      };

      if (!checkReveal()) {
        revealIo = new IntersectionObserver(
          (entries) => {
            const entry = entries[0];
            if ((entry && entry.isIntersecting) || checkReveal()) {
              stage.classList.add('is-in');
              if (revealIo) {
                revealIo.disconnect();
                revealIo = null;
              }
            }
          },
          { rootMargin: '0px 0px -15% 0px', threshold: 0.01 }
        );
        revealIo.observe(stage);
      }
    }

    visIo = new IntersectionObserver((entries) => {
      vis = !!entries[0]?.isIntersecting;
    });
    visIo.observe(stage);
  } else {
    stage.classList.add('is-in');
  }

  let ro = null;
  if ('ResizeObserver' in window) {
    ro = new ResizeObserver(() => build());
    ro.observe(stage);
  }

  let bootTimer = null;
  const start = () => {
    if (destroyed) return;
    build();
    lastTs = performance.now();
    mainRaf = requestAnimationFrame(frame);
  };

  if (document.fonts && document.fonts.ready) {
    document.fonts.ready.then(() => {
      if (destroyed) return;
      bootTimer = window.setTimeout(start, 60);
    });
  } else {
    bootTimer = window.setTimeout(start, 60);
  }

  return {
    update() {
      build();
    },
    destroy() {
      destroyed = true;
      if (bootTimer !== null) window.clearTimeout(bootTimer);
      if (mainRaf !== null) cancelAnimationFrame(mainRaf);
      mainRaf = null;
      clickHandlers.forEach(({ li, onClick, onKey }) => {
        li.removeEventListener('click', onClick);
        li.removeEventListener('keydown', onKey);
      });
      wheel.removeEventListener('pointerenter', onPointerEnter);
      wheel.removeEventListener('pointerleave', onPointerLeave);
      window.removeEventListener('resize', onResize);
      if (typeof wideQuery.removeEventListener === 'function') {
        wideQuery.removeEventListener('change', onWideChange);
      }
      stage.removeEventListener('transitionend', onStageTransitionEnd);
      if (revealIo) revealIo.disconnect();
      if (visIo) visIo.disconnect();
      if (ro) ro.disconnect();
      svg.textContent = '';
    }
  };
}
