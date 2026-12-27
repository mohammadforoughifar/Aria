import assert from 'node:assert/strict';
import {chromium} from '/home/user/.local/article-check/node_modules/playwright/index.mjs';
const base=process.env.BASE || 'http://127.0.0.1:5240';
if (!['127.0.0.1','localhost','::1'].includes(new URL(base).hostname)) throw Error('local only');
const cats=await (await fetch(base+'/api/v1/categories')).json(); const cat=cats.find(x=>x.pricing.usersIncluded===30&&x.productCount>=2); assert.ok(cat,'run API test first');
const list=(await (await fetch(base+'/api/v1/products?pageSize=100')).json()).items.filter(x=>x.categorySlug===cat.slug).slice(0,2);const key='guest-category-ui-'+Date.now();
for(const product of list){const r=await fetch(base+'/api/v1/cart/items',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({sessionKey:key,productId:product.id,users:35})});assert.equal(r.status,200,await r.text());}
const b=await chromium.launch({headless:true,args:['--no-sandbox']});
try{for(const width of [1440,390]){
const page=await b.newPage({viewport:{width,height:850},locale:'fa-IR'});const errors=[];page.on('pageerror',e=>errors.push(e.message));await page.addInitScript(key=>localStorage.setItem('nw.cart',key),key);await page.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));await page.route('https://**/*',r=>r.abort());
await page.goto(base+'/cart');await page.getByText('کاربران مشترک دسته').first().waitFor({timeout:90000});assert.equal(await page.getByText('کاربران مشترک دسته').count(),2);assert.equal(await page.getByText(`کاربران اضافهٔ ${cat.name}`).count(),1);
const response=page.waitForResponse(r=>r.url().includes('/configuration')&&r.request().method()==='PUT');await page.getByRole('button',{name:'افزایشِ کاربر'}).first().click();assert.equal((await response).status(),200);await page.waitForTimeout(500);const values=await page.locator('.cart-item').evaluateAll(es=>es.map(e=>e.innerText));assert.ok(values.every(x=>x.includes('۳۶')),JSON.stringify(values));
await page.goto(base+'/checkout');await page.getByRole('heading',{name:'اطلاعات صورتحساب'}).waitFor({timeout:90000});assert.deepEqual(errors,[]);console.log(`PASS UI viewport ${width}: one category fee, shared increment, checkout accessible`);await page.close();
// Reinitialize same cart to 35 between viewports.
const got=await (await fetch(base+`/api/v1/cart?sessionKey=${key}`)).json();await fetch(base+`/api/v1/cart/items/${got.items[0].id}/configuration?sessionKey=${key}`,{method:'PUT',headers:{'content-type':'application/json'},body:JSON.stringify({users:35})});
}} finally {await b.close();}
