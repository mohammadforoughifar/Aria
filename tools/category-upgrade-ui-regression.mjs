import {randomUUID} from 'node:crypto';
import assert from 'node:assert/strict';
import {chromium} from '/home/user/.local/article-check/node_modules/playwright/index.mjs';
const base=process.env.BASE || 'http://127.0.0.1:5241';
if(!['127.0.0.1','localhost','::1'].includes(new URL(base).hostname))throw Error('local only');
async function call(method,path,body,token){if(path==="/api/v1/checkout" && body && !body.requestId) body={...body,requestId:randomUUID()};const r=await fetch(base+path,{method,headers:{...(body===undefined?{}:{'content-type':'application/json'}),...(token?{authorization:`Bearer ${token}`}:{})},body:body===undefined?undefined:JSON.stringify(body)});const t=await r.text();let data;try{data=JSON.parse(t)}catch{data=t}return {status:r.status,data};}
function ok(r,status,label){assert.equal(r.status,status,`${label}: ${JSON.stringify(r.data)}`);return r.data;}
const admin=ok(await call('POST','/api/v1/auth/login',{identifier:'admin@northwindsoft.example',password:'Password123!'}),200,'admin').token;
const cat=(await call('GET','/api/v1/categories')).data.find(x=>x.pricing.usersIncluded===30&&x.productCount>=2);assert.ok(cat,'run API regression first');
const product=(await call('GET','/api/v1/products?pageSize=100')).data.items.find(x=>x.categorySlug===cat.slug);
const b=await chromium.launch({headless:true,args:['--no-sandbox']});
try{for(const width of [1440,390]){
 const n=`${Date.now()}-${width}`, email=`upgrade-ui-${n}@example.com`, key=`guest-ui-${n}`;
 ok(await call('POST','/api/v1/admin/customers',{fullName:'خریدار تست',email,password:'Password123!',phone:'09121234567'},admin),201,'customer');
 const token=ok(await call('POST','/api/v1/auth/login',{identifier:email,password:'Password123!'}),200,'login').token;
 ok(await call('POST','/api/v1/cart/items',{sessionKey:key,productId:product.id,users:30},token),200,'add base');
 let cart=ok(await call('GET',`/api/v1/cart?sessionKey=${key}`,undefined,token),200,'cart');
 ok(await call('POST','/api/v1/checkout',{sessionKey:key,billingName:'خریدار تست',billingEmail:email,billingMobile:'09121234567',expectedTotalToman:cart.totalToman},token),201,'base checkout');
 const p=await b.newPage({viewport:{width,height:850},locale:'fa-IR'});const errors=[];p.on('pageerror',e=>errors.push(e.message));
 await p.addInitScript(({token,key})=>{localStorage.setItem('nw.v1.token',token);localStorage.setItem('nw.cart',key);},{token,key});
 await p.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));await p.route('https://**/*',r=>r.abort());
 await p.goto(base+'/dashboard/category-capacities');await p.getByRole('heading',{name:'کاربران دسته‌های من'}).waitFor({timeout:90000});
 const card=p.locator('section.card').filter({hasText:cat.name});await card.waitFor();await card.getByLabel('ظرفیت کل موردنیاز').fill('35');
 const put=p.waitForResponse(r=>r.url().includes('/cart/category-upgrades/')&&r.request().method()==='PUT');await card.getByRole('button',{name:'افزودن افزایش ظرفیت به سبد'}).click();assert.equal((await put).status(),200);await p.waitForURL('**/cart');
 await p.getByText(`افزایش کاربران · ${cat.name}`).waitFor({timeout:60000});assert.equal(await p.locator('.cart-item').count(),0);await p.getByRole('link',{name:'ادامه و تسویه'}).click();
 await p.getByRole('heading',{name:'اطلاعات صورتحساب'}).waitFor({timeout:60000});await p.getByLabel('نام و نام خانوادگی').fill('مریم تست');await p.getByLabel('ایمیل').first().fill(email);await p.getByLabel('شماره موبایل برای پیامک سفارش').fill('09123456789');
 await p.getByRole('button',{name:'ادامه'}).click();await p.getByRole('heading',{name:'روش پرداخت'}).waitFor();await p.getByRole('button',{name:'ادامه'}).click();await p.getByRole('heading',{name:'بازبینی نهایی'}).waitFor();
 const response=p.waitForResponse(r=>r.url().includes('/api/v1/checkout')&&r.request().method()==='POST');await p.getByRole('button',{name:/پرداختِ/}).click();const r=await response;assert.equal(r.status(),201,await r.text());const result=await r.json();assert.equal(result.order.items.length,0);assert.equal(result.order.categoryCapacities[0].additionalUsers,5);assert.equal(result.order.categoryCapacities[0].amountToman,500000);
 await p.getByRole('heading',{name:'سفارش شما ثبت شد'}).waitFor();assert.deepEqual(errors,[]);console.log(`PASS independent upgrade UI ${width}: no product, category fee, mock checkout`);await p.close();
}}finally{await b.close()}
