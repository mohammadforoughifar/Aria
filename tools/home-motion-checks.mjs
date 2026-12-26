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
assert.match(component, /<video[^>]*muted loop playsinline/s);
assert.doesNotMatch(component, /\bcontrols\b|تمام‌صفحه|توقف پخش/);
assert.match(css, /object-fit:\s*cover/);
assert.doesNotMatch(component, /class="wrap home-motion__inner"/);
assert.match(css, /@media\s*\(max-width:\s*790px\)/);
assert.match(css, /@media\s*\(max-width:\s*380px\)/);
for (const asset of ['Client/Northwind.Client/wwwroot/videos/forough-aria-home-v1.webm', 'Client/Northwind.Client/wwwroot/images/forough-aria-home-poster-v1.jpg']) {
  assert.ok((await readFile(new URL(asset, root))).length > 1000, `${asset} exists`);
}
const js = await import('data:text/javascript;base64,' + Buffer.from(code).toString('base64'));
class FakeVideo {
  constructor() { this.paused=true;this.error=null;this.plays=0;this.pauses=0; }
  play() { this.paused=false;this.plays++;return Promise.resolve(); }
  pause() { this.paused=true;this.pauses++; }
}
globalThis.window = { matchMedia: () => ({ matches: false }) };
{
  const v=new FakeVideo();js.mount(v);assert.equal(v.plays,1);assert.equal(v.muted,true);assert.equal(v.controls,false);
  js.mount(v);assert.equal(v.plays,1,'mount is idempotent');js.unmount(v);assert.equal(v.paused,true);
}
{
  globalThis.window.matchMedia=()=>({matches:true});const v=new FakeVideo();js.mount(v);
  assert.equal(v.plays,0,'reduced motion avoids autoplay');js.unmount(v);
}
{
  globalThis.window.matchMedia=()=>({matches:false});const v=new FakeVideo();v.error={};js.mount(v);
  assert.equal(v.plays,0,'media errors retain static poster');js.unmount(v);
}
console.log('PASS: full-width hero, links, video fallback, reduced motion, and cleanup.');
