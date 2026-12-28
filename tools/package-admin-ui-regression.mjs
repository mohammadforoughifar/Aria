// Run only on a local, explicitly memory-backed server; never on real data.
import assert from 'node:assert/strict';
const {chromium} = await import(process.env.PLAYWRIGHT_MODULE || 'playwright-core');
const base = process.env.BASE || 'http://127.0.0.1:5261';
if (!['127.0.0.1','localhost','::1'].includes(new URL(base).hostname)) throw new Error('local server only');
const browser = await chromium.launch({headless:true,executablePath:process.env.CHROME_PATH,args:['--no-sandbox']});
const page = await browser.newPage({viewport:{width:1440,height:950},locale:'fa-IR'});
const errors=[]; page.on('pageerror', e=>errors.push(e.message));
await page.route('**/appsettings.json', r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));
await page.route('https://**/*', r=>r.abort());
try {
 await page.goto(base+'/login',{waitUntil:'domcontentloaded'});
 await page.locator('#login-identifier').waitFor({timeout:90000});
 await page.locator('#login-identifier').fill('admin@northwindsoft.example');
 await page.locator('#login-password').fill('Password123!');
 await page.locator('button[type=submit]').click();
 await page.waitForURL('**/dashboard**',{timeout:60000});
 await page.goto(base+'/dashboard/admin/categories',{waitUntil:'domcontentloaded'});
 const card=page.locator('.admin-cat-card').first();
 await card.waitFor({timeout:60000});
 await card.locator('button[title="ویرایش"]').click();
 const modal=page.locator('.modal'); await modal.waitFor();
 assert.equal(await modal.getByText('سقفِ کاربر',{exact:true}).count(),0);
 const toggle=modal.getByRole('switch',{name:'تنظیم قیمت نسخه‌های بسته'});
 await toggle.locator("..").click();
 const pkg=modal.locator('section').filter({hasText:'قیمت پایه نسخه‌های بسته'});
 for (const [label,value] of [['وب / دسکتاپ','1100000'],['اندروید','2200000'],['iOS','3300000']]) {
   await pkg.locator('label.field').filter({hasText:label}).locator('input').fill(value);
 }
 const included=modal.locator('label.field').filter({hasText:'کاربرِ شاملِ قیمتِ پایه'}).locator('input');
 await included.fill('1500');
 const req=page.waitForResponse(r=>r.url().includes('/api/v1/categories/') && r.request().method()==='PUT');
 await modal.getByRole('button',{name:'ذخیره',exact:true}).click();
 const result=await req; assert.equal(result.status(),200,await result.text());
 const data=await result.json();
 assert.equal(data.pricing.packageWebPriceToman,1100000);
 assert.equal(data.pricing.packageAndroidPriceToman,2200000);
 assert.equal(data.pricing.packageIosPriceToman,3300000);
 assert.equal(data.pricing.usersIncluded,1500);
 await modal.waitFor({state:'detached'});
 await page.setViewportSize({width:390,height:850});
 await card.locator('button[title="ویرایش"]').click(); await modal.waitFor();
 assert.equal(await toggle.isChecked(),true);
 for (const [label,value] of [['وب / دسکتاپ','۱٬۱۰۰٬۰۰۰'],['اندروید','۲٬۲۰۰٬۰۰۰'],['iOS','۳٬۳۰۰٬۰۰۰']]) {
   const actual=await pkg.locator('label.field').filter({hasText:label}).locator('input').inputValue();
   assert.equal(actual,value);
 }
 assert.equal(await included.inputValue(),'1500');
 const bounds=await modal.boundingBox();assert.ok(bounds.x>=0 && bounds.x+bounds.width<=391,'mobile modal fits');
 assert.deepEqual(errors,[]);
 console.log('Admin category platform price save/reload, included users above old cap, mobile layout: PASS (InMemory)');
} finally { await browser.close(); }
