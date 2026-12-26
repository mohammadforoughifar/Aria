// Offline smoke checks: hero wiring and browser-control lifecycle, no app/server required.
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
const root = new URL('../', import.meta.url);
const read = path => readFile(new URL(path, root), 'utf8');
const component = await read('Client/Northwind.Client/Components/Store/HomeMotionHero.razor');
const home = await read('Client/Northwind.Client/Pages/Store/Home.razor');
const index = await read('Client/Northwind.Client/wwwroot/index.html');
const css = await read('Client/Northwind.Client/Components/Store/HomeMotionHero.razor.css');
const code = await read('Client/Northwind.Client/wwwroot/js/home-motion-hero.js');
assert.match(home, /<HomeMotionHero\s*\/>/);
assert.match(home, /replayRequested\s*&&\s*IntroState\.TryConsumeInitialPlay/);
assert.match(index, /isHome\s*&&\s*replayIntro\s*&&\s*!skipIntro/);
assert.match(component, /href="#demo"/);
assert.match(component, /href="\/catalog"/);
assert.match(component, /preload="metadata"/);
assert.match(component, /<video[^>]*muted loop playsinline controls/s);
assert.match(css, /@media\s*\(max-width:\s*790px\)/);
assert.match(css, /@media\s*\(max-width:\s*380px\)/);
for (const asset of ['Client/Northwind.Client/wwwroot/videos/forough-aria-home-v1.webm', 'Client/Northwind.Client/wwwroot/images/forough-aria-home-poster-v1.jpg']) {
  assert.ok((await readFile(new URL(asset, root))).length > 1000, `${asset} exists`);
}
const js = await import('data:text/javascript;base64,' + Buffer.from(code).toString('base64'));
class FakeElement extends EventTarget {
  constructor() { super(); this.hidden = true; this.attrs = {}; this.textContent = ''; }
  setAttribute(key, value) { this.attrs[key] = value; }
  click() { this.dispatchEvent(new Event('click')); }
}
class FakeVideo extends FakeElement {
  constructor() { super(); this.paused = true; this.controls = true; this.error = null; this.plays = 0; this.pauses = 0; this.fullscreens = 0; }
  play() { this.paused = false; this.plays++; this.dispatchEvent(new Event('play')); return Promise.resolve(); }
  pause() { this.paused = true; this.pauses++; this.dispatchEvent(new Event('pause')); }
  requestFullscreen() { this.fullscreens++; return Promise.resolve(); }
}
function elements() { return [new FakeVideo(), new FakeElement(), new FakeElement(), new FakeElement()]; }
globalThis.window = { matchMedia: () => ({ matches: false }) };
{
  const [v, tools, toggle, fullscreen] = elements();
  js.mount(v, tools, toggle, fullscreen);
  assert.equal(v.plays, 1); assert.equal(v.controls, false); assert.equal(tools.hidden, false);
  assert.equal(toggle.textContent, 'توقف پخش');
  toggle.click(); assert.equal(v.paused, true); assert.equal(toggle.textContent, 'پخش ویدیو');
  toggle.click(); assert.equal(v.paused, false);
  fullscreen.click(); assert.equal(v.fullscreens, 1);
  js.unmount(v); assert.equal(v.paused, true);
  const plays = v.plays; toggle.click(); assert.equal(v.plays, plays, 'listeners removed after unmount');
}
{
  globalThis.window.matchMedia = () => ({ matches: true });
  const [v, tools, toggle, fullscreen] = elements();
  js.mount(v, tools, toggle, fullscreen); assert.equal(v.plays, 0, 'reduced motion avoids autoplay');
  toggle.click(); assert.equal(v.plays, 1, 'manual play is still possible');
  v.error = {}; v.dispatchEvent(new Event('error')); assert.equal(tools.hidden, true);
  js.unmount(v);
}
{
  const [v, tools, toggle, fullscreen] = elements(); v.error = {};
  js.mount(v, tools, toggle, fullscreen); assert.equal(tools.hidden, true, 'early media error keeps poster');
  js.unmount(v);
}
console.log('PASS: hero assets/links, explicit intro replay, motion controls, reduced-motion and cleanup.');
