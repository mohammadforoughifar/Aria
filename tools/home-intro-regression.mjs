// Browser regression: API demo server must be running; PLAYWRIGHT_MODULE supplies Playwright.
import assert from 'node:assert/strict';
const { chromium } = await import(process.env.PLAYWRIGHT_MODULE || 'playwright');
const base = process.env.ARIA_TEST_URL || 'http://127.0.0.1:5233';
const browser = await chromium.launch({headless:true,args:['--no-sandbox']});
const info = page => page.evaluate(() => {
 const v=document.querySelector('#heroSection video'), h=document.querySelector('.site-header'), m=document.querySelector('#modulesSection'), o=document.querySelector('.im-overlay');
 return { y:scrollY, video:v&&{paused:v.paused,top:v.getBoundingClientRect().top,bottom:v.getBoundingClientRect().bottom}, header:h?.getBoundingClientRect().height, modules:m?.getBoundingClientRect().top, overlay:o&&{display:getComputedStyle(o).display,opacity:getComputedStyle(o).opacity}, cards:document.querySelectorAll('[data-module-id]').length, gsap:!!window.gsap };
});
async function run(width,height) {
 const page=await browser.newPage({viewport:{width,height},locale:'fa-IR'});const errs=[];page.on('pageerror',e=>errs.push(e.message));
 await page.goto(base+'/',{waitUntil:'domcontentloaded'});
 await page.locator('.im-overlay.is-ready').waitFor({state:'visible',timeout:90000});await page.locator('#heroSection video').waitFor();
 assert.equal(await page.locator('#heroSection video').evaluate(v=>v.paused),true,'video paused during intro');
 await page.waitForFunction(()=>!!window.gsap,{timeout:15000});
 await page.waitForFunction(()=>{const o=document.querySelector('.im-overlay'); return o && getComputedStyle(o).display==='none';},null,{timeout:30000});
 await page.waitForTimeout(1500);let x=await info(page);console.log('handoff',width,JSON.stringify(x));assert.ok(x.y>100);assert.ok(Math.abs(x.modules-x.header)<5, 'modules aligned under header');assert.ok(x.video.paused,'video paused out of view');assert.ok(x.cards>0);assert.equal(await page.getByRole('button',{name:/پخش مجدد/}).count(),0,'home has no replay button after intro');
 await page.evaluate(()=>window.scrollTo({top:0,behavior:'instant'}));await page.waitForFunction(()=>scrollY<1 && !document.querySelector('#heroSection video').paused,null,{timeout:15000});
 x=await info(page);assert.equal(x.y,0);assert.equal(x.video.paused,false);console.log('scroll-up video plays',width);
 await page.reload({waitUntil:'domcontentloaded'});await page.locator('.im-overlay.is-ready').waitFor({state:'visible',timeout:90000});assert.equal(await page.locator('#heroSection video').evaluate(v=>v.paused),true);console.log('refresh replays intro',width);
 await page.locator('.im-skip').click();await page.waitForFunction(()=>getComputedStyle(document.querySelector('.im-overlay')).display==='none',null,{timeout:10000});await page.waitForTimeout(1000);assert.ok((await info(page)).y>100,'skip handoff');
 // Navigate internally via Blazor, then back through an actual same-origin anchor.
 await page.evaluate(()=>{const a=document.createElement('a');a.href='/catalog';a.textContent='test catalog';document.body.append(a);a.click()});await page.waitForURL('**/catalog',{timeout:15000});
 await page.evaluate(()=>{const a=document.createElement('a');a.href='/';a.textContent='test home';document.body.append(a);a.click()});await page.waitForURL(base+'/',{timeout:15000});await page.locator('#heroSection video').waitFor({timeout:30000});await page.waitForTimeout(1000);x=await info(page);assert.equal(x.overlay.display,'none','internal navigation does not replay');assert.deepEqual(errs,[]);console.log('internal return no intro',width);await page.close();
}
try { await run(1440,900);await run(390,844);
 const p=await browser.newPage({viewport:{width:1440,height:900},reducedMotion:'reduce'});await p.goto(base+'/',{waitUntil:'domcontentloaded'});await p.locator('#heroSection video').waitFor({timeout:90000});await p.waitForFunction(()=>{let o=document.querySelector('.im-overlay');return o&&getComputedStyle(o).display==='none'},null,{timeout:15000});await p.waitForTimeout(300);let x=await info(p);assert.ok(x.y>100);await p.evaluate(()=>scrollTo(0,0));await p.waitForTimeout(500);assert.equal(await p.locator('#heroSection video').evaluate(v=>v.paused),true);console.log('reduced motion respected');await p.close();
 const q=await browser.newPage();await q.goto(base+'/?intro=skip',{waitUntil:'domcontentloaded'});await q.locator('#heroSection video').waitFor({timeout:90000});await q.waitForTimeout(700);let y=await info(q);assert.equal(y.overlay.display,'none');assert.ok(y.y<5);console.log('skip query respected');await q.close();
} finally {await browser.close()}
