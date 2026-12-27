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
assert.match(home, /<HomeMotionHero PauseForIntro="@\(!introRevealed\)"\s*\/>/);
assert.match(home, /_shouldPlayIntro\s*=\s*IntroState\.TryConsumeInitialPlay/);
assert.doesNotMatch(home, /پخش مجدد معرفی|ReplayIntroAsync/, 'home does not show the replay button');
assert.match(index, /isHome\s*&&\s*!skipIntro/);
assert.match(component, /href="#demo"/);
assert.match(component, /href="\/catalog"/);
assert.match(component, /preload="metadata"/);
assert.match(component, /<video[^>]*muted loop playsinline/s);
assert.doesNotMatch(component, /\bcontrols\b|تمام‌صفحه|توقف پخش/);
assert.match(css, /object-fit:\s*cover/);
assert.doesNotMatch(component, /class="wrap home-motion__inner"/);
assert.match(css, /@media\s*\(max-width:\s*790px\)/);
assert.match(css, /@media\s*\(max-width:\s*380px\)/);
for (const asset of ['Client/Northwind.Client/wwwroot/videos/forough-aria-home-hd-v2.webm', 'Client/Northwind.Client/wwwroot/images/forough-aria-home-poster-hd-v2.jpg']) {
  assert.ok((await readFile(new URL(asset, root))).length > 1000, `${asset} exists`);
}
const js = await import('data:text/javascript;base64,' + Buffer.from(code).toString('base64'));
class FakeVideo {
  constructor() { this.paused=true;this.error=null;this.plays=0;this.pauses=0; }
  play() { this.paused=false;this.plays++;return Promise.resolve(); }
  pause() { this.paused=true;this.pauses++; }
}
let observer;
class FakeObserver {
  constructor(cb) { this.cb=cb;observer=this; }
  observe(video) { this.video=video; }
  show(visible) { this.cb([{target:this.video,isIntersecting:visible,intersectionRatio:visible ? 1 : 0}]); }
  disconnect() { this.disconnected=true; }
}
globalThis.window = { matchMedia: () => ({ matches: false }), IntersectionObserver: FakeObserver };
globalThis.IntersectionObserver = FakeObserver;
globalThis.document = { hidden:false, querySelector:()=>null, addEventListener(){}, removeEventListener(){} };
{
  const v=new FakeVideo();js.mount(v,true);observer.show(true);assert.equal(v.plays,0,'intro blocks playback');
  observer.show(false);js.setBlocked(v,false);assert.equal(v.plays,0,'off-screen hero stays paused');
  observer.show(true);assert.equal(v.plays,1,'visible hero starts');assert.equal(v.muted,true);assert.equal(v.controls,false);
  js.mount(v);assert.equal(v.plays,1,'mount is idempotent');observer.show(false);assert.equal(v.paused,true);
  js.unmount(v);assert.equal(observer.disconnected,true);
}
{
  globalThis.window.matchMedia=()=>({matches:true});const v=new FakeVideo();js.mount(v);observer.show(true);
  assert.equal(v.plays,0,'reduced motion avoids autoplay');js.unmount(v);
}
{
  globalThis.window.matchMedia=()=>({matches:false});const v=new FakeVideo();v.error={};js.mount(v);observer.show(true);
  assert.equal(v.plays,0,'media errors retain static poster');js.unmount(v);
}
console.log('PASS: intro gating, visible playback, links, reduced motion, fallback and cleanup.');
