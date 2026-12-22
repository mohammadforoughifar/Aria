// Playwright regression: run against the local in-memory API only.
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
const base = process.env.BASE || 'http://127.0.0.1:5231';
const browser = await chromium.launch({headless:true, executablePath:process.env.CHROME_PATH,args:['--no-sandbox']});
async function context(viewport) {
 const c=await browser.newContext({viewport,locale:'fa-IR'});
 await c.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));
 await c.route('https://**/*',r=>r.abort()); return c;
}
async function popupBounds(p, scope='') {
 return p.evaluate(scope=>{
  const el=document.querySelector(scope+'.jdp__pop'), box=el.getBoundingClientRect(), field=el.closest('.jdp').getBoundingClientRect(), header=document.querySelector('.site-header, .topbar')?.getBoundingClientRect();
  return {left:box.left,right:box.right,top:box.top,bottom:box.bottom, fieldTop:field.top, fieldBottom:field.bottom,headerBottom:header?.bottom||0,width:innerWidth,height:innerHeight,scrollWidth:el.scrollWidth,clientWidth:el.clientWidth,headerHit:!!document.elementFromPoint(innerWidth/2,20)?.closest('.site-header,.topbar')};
 },scope);
}
try {
 for (const [width,height] of [[320,568],[390,844],[768,1024],[1440,900]]) {
  const c=await context({width,height}), p=await c.newPage(), errors=[];p.on('pageerror',e=>errors.push(e.message));
  await p.goto(base+'/training/request',{waitUntil:'domcontentloaded'});const trigger=p.locator('.jdp__trigger');await trigger.waitFor({timeout:60000});
  await trigger.evaluate(el=>el.scrollIntoView({block:'center'}));await trigger.click();
  let pop=p.locator('.jdp__pop');await pop.waitFor({timeout:10000});
  let r=await popupBounds(p);assert.ok(r.left>=0 && r.right<=width && r.top>=r.headerBottom && r.bottom<=height,JSON.stringify(r));
  assert.ok(r.scrollWidth<=r.clientWidth,JSON.stringify(r));assert.ok(r.headerHit,'calendar scrim covered header');
  await p.mouse.click(5,height/2);await pop.waitFor({state:'detached'});
  await trigger.click();await pop.waitFor();await pop.locator('button.jdp__cell:not(.jdp__cell--empty)').first().click();await pop.waitFor({state:'detached'});assert.notEqual(await p.locator('.jdp__input').inputValue(),'');
  await p.waitForTimeout(350);await trigger.click();await pop.waitFor();
  // Scroll the field towards the sticky header and verify the picker closes before overlap.
  await p.evaluate(()=>{const r=document.querySelector('.jdp').getBoundingClientRect(),h=document.querySelector('.site-header').getBoundingClientRect();window.scrollBy(0,r.top-h.bottom+4)});
  await pop.waitFor({state:'detached',timeout:10000});assert.ok(await p.evaluate(()=>!!document.elementFromPoint(innerWidth/2,20)?.closest('.site-header')));
  assert.deepEqual(errors,[]);await c.close();console.log(`PASS training ${width}x${height}`);
 }
 for (const [width,height] of [[320,568],[390,844],[1440,900]]) {
  const c=await context({width,height}),p=await c.newPage(),errors=[];p.on('pageerror',e=>errors.push(e.message));
  await p.goto(base+'/login',{waitUntil:'domcontentloaded'});await p.locator('#login-identifier').waitFor({timeout:60000});await p.locator('#login-identifier').fill('admin@northwindsoft.example');await p.locator('#login-password').fill('Password123!');await p.locator('button[type=submit]').dispatchEvent('click');await p.waitForURL('**/dashboard**',{timeout:30000});
  await p.goto(base+'/dashboard/admin/requests/installations',{waitUntil:'domcontentloaded'});const add=p.getByRole('button',{name:'ثبت درخواست نصب برای مشتری'});await add.waitFor({timeout:60000});await add.click();
  const modal=p.locator('.modal'),trigger=modal.locator('.jdp__trigger');await trigger.scrollIntoViewIfNeeded();await trigger.click();const pop=modal.locator('.jdp__pop');await pop.waitFor({timeout:10000});
  const r=await popupBounds(p,'.modal ');assert.ok(r.left>=0 && r.right<=width && r.top>=0 && r.bottom<=height,JSON.stringify(r));assert.ok(r.scrollWidth<=r.clientWidth,JSON.stringify(r));
  // Time, scrolling in the popup, selecting a day and reopening all work inside a modal.
  await pop.locator('select[aria-label="ساعت"]').selectOption('10');
  await pop.locator('select[aria-label="دقیقه"]').selectOption('15');
  await pop.locator('button.jdp__cell:not(.jdp__cell--empty)').first().click();await pop.waitFor({state:'detached'});assert.notEqual(await modal.locator('.jdp__input').inputValue(),'');
  await p.waitForTimeout(350);await trigger.click();await pop.waitFor();
  assert.equal(await pop.locator('select[aria-label="ساعت"]').inputValue(),'10');
  assert.equal(await pop.locator('select[aria-label="دقیقه"]').inputValue(),'15');
  await pop.evaluate(el=>el.scrollTop=el.scrollHeight);await p.waitForTimeout(100);await pop.getByRole('button',{name:'تأیید'}).click();await pop.waitFor({state:'detached'});
  await p.waitForTimeout(350);await trigger.click();await pop.waitFor();
  // Scrolling the modal until the field leaves its clipped body closes the popup.
  await modal.locator('.modal__body').evaluate(el=>{el.scrollTop=0});
  await p.waitForTimeout(350);
  const rect=await modal.locator('.jdp').evaluate(el=>window.nw.rect(el));
  const clipped=rect.top < Math.max(rect.safeTop,rect.clipTop)+6 || rect.top >= Math.min(rect.vh,rect.clipBottom)-36;
  if (clipped) await pop.waitFor({state:'detached',timeout:10000});
  else { await pop.waitFor(); const bounds=await popupBounds(p,'.modal '); assert.ok(bounds.top>=0 && bounds.bottom<=height,JSON.stringify(bounds)); }
  assert.deepEqual(errors,[]);await c.close();console.log(`PASS admin modal ${width}x${height}`);
 }
} finally { await browser.close(); }
