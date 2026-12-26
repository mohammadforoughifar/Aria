// Run against the local memory-backed development server; never point at production.
// Example: PLAYWRIGHT_MODULE=/path/to/playwright/index.mjs BASE=http://127.0.0.1:5232 node tools/admin-article-regression.mjs
import assert from 'node:assert/strict';
const { chromium } = await import(process.env.PLAYWRIGHT_MODULE || 'playwright-core');
const BASE = process.env.BASE || 'http://127.0.0.1:5232';
const host = new URL(BASE).hostname;
if (!['localhost', '127.0.0.1', '::1'].includes(host)) throw new Error('This test only runs against a local server.');
const browser = await chromium.launch({headless:true, args:['--no-sandbox']});
const page = await browser.newPage({viewport:{width:1440,height:950},locale:'fa-IR'});
const errors=[];let posts=0;
page.on('pageerror',e=>errors.push(e.message));
page.on('request',req=>{if(req.method()==='POST' && req.url().includes('/api/v1/admin/articles')) posts++;});
await page.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:JSON.stringify({ApiBaseUrl:''})}));
await page.route('https://**/*',r=>r.abort());
const title = 'مقاله فارسی آزمایشی ' + Date.now();
const titleInput=()=>page.locator('.modal input[placeholder="مثلاً چگونه طرحِ مناسب را انتخاب کنیم؟"]');
const excerpt=()=>page.locator('.modal input[placeholder="یک یا دو جمله که در فهرست نمایش داده می‌شود."]');
const body=()=>page.locator('.modal textarea');
const save=()=>page.locator('.modal button',{hasText:'ذخیره'});
const open=async()=>{await page.locator('button',{hasText:'مقالهٔ جدید'}).click();await page.locator('.modal').waitFor();};
const fill=async(text)=>{await titleInput().fill(text);await excerpt().fill('چکیدهٔ مناسب برای آزمون');await body().fill('متن کامل مقاله برای بررسی ثبت و انتشار فارسی.');};
const ok=(name)=>console.log('PASS:',name);
try {
 await page.goto(BASE+'/login',{waitUntil:'domcontentloaded',timeout:90000});
 await page.locator('#login-identifier').waitFor({timeout:90000});
 await page.locator('#login-identifier').fill('admin@northwindsoft.example');
 await page.locator('#login-password').fill('Password123!');
 await page.locator('button',{hasText:/ورود/}).first().click();
 await page.waitForURL('**/dashboard/admin',{timeout:90000});
 await page.goto(BASE+'/dashboard/admin/blog',{waitUntil:'domcontentloaded'});
 await page.locator('button',{hasText:'مقالهٔ جدید'}).waitFor({timeout:90000});

 await page.setViewportSize({width:320,height:850}); await open();
 let modal=await page.locator('.modal').boundingBox();
 assert.ok(modal.x>=0 && modal.x+modal.width<=321,'modal fits a 320px viewport');
 await titleInput().fill(title);await excerpt().fill('چکیدهٔ مناسب');
 const before=posts;await save().click();
 await page.locator('.modal [role="alert"]').waitFor();
 assert.match(await page.locator('.modal [role="alert"]').innerText(),/متنِ مقاله/);
 assert.equal(posts,before,'empty body is rejected before sending');ok('mobile layout and required body validation');
 await body().fill('متن کامل مقاله فارسی برای آزمایش ذخیره.');
 const responsePromise=page.waitForResponse(r=>r.url().includes('/api/v1/admin/articles')&&r.request().method()==='POST',{timeout:30000});
 await save().click(); const response=await responsePromise;
 assert.equal(response.status(),201,await response.text());
 const created=await response.json(), location=response.headers()['location'];
 assert.ok(location && /^[\x20-\x7E]+$/.test(location),'Location header is ASCII');
 assert.equal(decodeURIComponent(location.split('/').pop()),created.slug);
 assert.ok(created.slug.includes('مقاله'),'Persian slug preserved');
 await page.locator('.modal').waitFor({state:'detached'});
 const read=await page.request.get(BASE+location);assert.equal(read.status(),200);assert.equal((await read.json()).id,created.id);
 await page.locator('tr').filter({hasText:title}).first().waitFor();
 assert.equal(await page.locator('tr').filter({hasText:title}).count(),1,'one visible record');
 ok('Persian title: 201, encoded Location, retrievable exactly once');

 await page.setViewportSize({width:390,height:850});await open();modal=await page.locator('.modal').boundingBox();assert.ok(modal.x>=0 && modal.x+modal.width<=391);
 await fill('پیش نویس آزمایشی '+Date.now());await page.locator('.modal label.switch').click();assert.equal(await page.locator('.modal input[role="switch"]').isChecked(),false);
 let delayed=0;const handler=async r=>{if(r.request().method()==='POST'){delayed++;await new Promise(res=>setTimeout(res,1000));}await r.continue();};
 await page.route('**/api/v1/admin/articles',handler);
 const draftResponse=page.waitForResponse(r=>r.url().includes('/api/v1/admin/articles')&&r.request().method()==='POST');
 await save().click();await page.waitForTimeout(250);assert.equal(await save().isDisabled(),true,'save disabled during request');
 await save().evaluate(el=>el.click());const dr=await draftResponse;assert.equal(dr.status(),201);assert.equal((await dr.json()).isPublished,false);assert.equal(delayed,1,'only one request sent');await page.unroute('**/api/v1/admin/articles',handler);await page.locator('.modal').waitFor({state:'detached'});
 assert.match(await page.locator('body').innerText(),/پیش‌نویس ذخیره شد/);ok('draft save, single submission, 390px');

 await page.setViewportSize({width:1440,height:900});await open();await fill('فرم خطای ساختگی');
 const fail=async r=>{if(r.request().method()==='POST')await r.fulfill({status:503,contentType:'application/json',body:JSON.stringify({code:'server_error',message:'خطای آزمایشی ذخیره',status:503})});else await r.continue();};
 await page.route('**/api/v1/admin/articles',fail);await save().click();await page.locator('.modal [role="alert"]').waitFor();
 const alert=await page.locator('.modal [role="alert"]').innerText();assert.match(alert,/خطای آزمایشی/);assert.match(alert,/فهرست مقاله‌ها/);
 assert.equal(await titleInput().inputValue(),'فرم خطای ساختگی');assert.equal(await body().inputValue(),'متن کامل مقاله برای بررسی ثبت و انتشار فارسی.');
 await page.unroute('**/api/v1/admin/articles',fail);await page.locator('.modal button',{hasText:'انصراف'}).click();ok('server error preserves form and warns against duplicate creation');

 const longTitle='کسبوکار'.repeat(26)+' '+Date.now();
 const slugs=[];
 for(let i=0;i<2;i++){
  await open();await fill(longTitle);
  const waiting=page.waitForResponse(r=>r.url().includes('/api/v1/admin/articles')&&r.request().method()==='POST');
  await save().click();const result=await waiting;assert.equal(result.status(),201);const data=await result.json();slugs.push(data.slug);
  assert.ok(data.slug.length<=160,'generated slug fits database column');await page.locator('.modal').waitFor({state:'detached'});
 }
 assert.notEqual(slugs[0],slugs[1]);assert.match(slugs[1],/-2$/);ok('long Persian titles and duplicate slugs fit column');

 const row=page.locator('tr').filter({hasText:title}).first();await row.locator('button[title="ویرایش"]').click();await titleInput().fill(title+' ویرایش');
 const updateResponse=page.waitForResponse(r=>r.url().includes('/api/v1/admin/articles/')&&r.request().method()==='PUT');await save().click();const ur=await updateResponse;assert.equal(ur.status(),200);assert.equal((await ur.json()).title,title+' ویرایش');ok('edit existing article');
 assert.deepEqual(errors,[],'no uncaught page errors');
 console.log('PASS: article regression suite');
} finally { await browser.close(); }
