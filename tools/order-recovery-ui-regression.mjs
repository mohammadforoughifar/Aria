import assert from 'node:assert/strict';
import {chromium} from '/home/user/.local/article-check/node_modules/playwright/index.mjs';
const base=process.env.BASE||'http://127.0.0.1:5242';if(!['127.0.0.1','localhost','::1'].includes(new URL(base).hostname))throw Error('local only');
const cats=await (await fetch(base+'/api/v1/categories')).json();const cat=cats.find(x=>x.pricing.usersIncluded===30&&x.productCount>=2);const prod=(await (await fetch(base+'/api/v1/products?pageSize=100')).json()).items.find(x=>x.categorySlug===cat.slug);
const key='recovery-'+Date.now();let r=await fetch(base+'/api/v1/cart/items',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({sessionKey:key,productId:prod.id,users:35})});assert.equal(r.status,200);
const browser=await chromium.launch({headless:true,args:['--no-sandbox']});
try{
 const ctx=await browser.newContext({viewport:{width:390,height:844},locale:'fa-IR'});await ctx.addInitScript(key=>localStorage.setItem('nw.cart',key),key);await ctx.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));await ctx.route('https://**/*',r=>r.abort());const page=await ctx.newPage();let realId;
 await page.goto(base+'/checkout');await page.getByLabel('نام و نام خانوادگی').waitFor({timeout:90000});await page.getByLabel('نام و نام خانوادگی').fill('مریم تست');await page.getByLabel('ایمیل').first().fill(`lost-${Date.now()}@example.com`);await page.getByLabel('شماره موبایل برای پیامک سفارش').fill('09123456789');await page.getByRole('button',{name:'ادامه'}).click();await page.getByRole('button',{name:'ادامه'}).click();await page.getByRole('heading',{name:'بازبینی نهایی'}).waitFor();
 await page.route('**/api/v1/checkout',async route=>{const response=await route.fetch();assert.equal(response.status(),201,await response.text());realId=(await response.json()).order.id;await route.fulfill({status:503,contentType:'application/json',body:JSON.stringify({code:'connection_lost',message:'نتیجه به مرورگر نرسید'})});});
 await page.getByRole('button',{name:/پرداختِ/}).click();await page.getByText('نتیجه به مرورگر نرسید').first().waitFor({timeout:30000});assert.ok(realId);assert.ok(await page.evaluate(key=>localStorage.getItem('nw.checkout.attempt.'+key),key));
 await page.unroute('**/api/v1/checkout');await page.reload();await page.getByRole('heading',{name:'سفارش شما ثبت شد'}).waitFor({timeout:60000});assert.equal(await page.evaluate(key=>localStorage.getItem('nw.checkout.attempt.'+key),key),null);
 console.log('PASS browser: lost response after commit; reload recovers existing order without another checkout');
}finally{await browser.close()}
