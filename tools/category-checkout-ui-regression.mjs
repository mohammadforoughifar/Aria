import assert from 'node:assert/strict';
import {chromium} from '/home/user/.local/article-check/node_modules/playwright/index.mjs';
const base=process.env.BASE || 'http://127.0.0.1:5240';
if (!['127.0.0.1','localhost','::1'].includes(new URL(base).hostname)) throw Error('local only');
const cats=await (await fetch(base+'/api/v1/categories')).json();const cat=cats.find(x=>x.pricing.usersIncluded===30&&x.productCount>=2);assert.ok(cat);
const list=(await (await fetch(base+'/api/v1/products?pageSize=100')).json()).items.filter(x=>x.categorySlug===cat.slug).slice(0,2);const key='guest-category-checkout-'+Date.now();
for(const product of list){const r=await fetch(base+'/api/v1/cart/items',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({sessionKey:key,productId:product.id,users:35})});assert.equal(r.status,200,await r.text());}
const cart=await (await fetch(base+`/api/v1/cart?sessionKey=${key}`)).json();assert.equal(cart.categoryCapacities[0].amountToman,500000);
const b=await chromium.launch({headless:true,args:['--no-sandbox']});
try{const p=await b.newPage({viewport:{width:390,height:844},locale:'fa-IR'});const errors=[];p.on('pageerror',e=>errors.push(e.message));await p.addInitScript(key=>localStorage.setItem('nw.cart',key),key);await p.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));await p.route('https://**/*',r=>r.abort());
await p.goto(base+'/checkout');await p.getByRole('heading',{name:'اطلاعات صورتحساب'}).waitFor({timeout:90000});
await p.getByLabel('نام و نام خانوادگی').fill('مریم رضایی');await p.getByLabel('ایمیل').first().fill(`ui-${Date.now()}@example.com`);await p.getByLabel('شماره موبایل برای پیامک سفارش').fill('09123456789');await p.getByRole('button',{name:'ادامه'}).click();await p.getByRole('heading',{name:'روش پرداخت'}).waitFor();await p.getByRole('button',{name:'ادامه'}).click();await p.getByRole('heading',{name:'بازبینی نهایی'}).waitFor();await p.getByText(`کاربران اضافهٔ ${cat.name}`).first().waitFor();
const response=p.waitForResponse(r=>r.url().includes('/api/v1/checkout')&&r.request().method()==='POST');await p.getByRole('button',{name:/پرداختِ/}).click();const r=await response;assert.equal(r.status(),201,await r.text());const result=await r.json();assert.equal(result.order.totalToman,cart.totalToman);assert.equal(result.order.categoryCapacities[0].amountToman,500000);await p.getByRole('heading',{name:'سفارش شما ثبت شد'}).waitFor();assert.deepEqual(errors,[]);console.log('PASS mobile checkout UI: shared capacity visible, approved amount equals order, mock checkout succeeds');
}finally{await b.close()}
