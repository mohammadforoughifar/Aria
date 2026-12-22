// Local in-memory server only; checks admin-created installations and authorization.
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
const base=process.env.BASE||'http://127.0.0.1:5231';
const browser=await chromium.launch({headless:true,executablePath:process.env.CHROME_PATH,args:['--no-sandbox']});
async function makeContext(){const c=await browser.newContext({viewport:{width:1500,height:1100},locale:'fa-IR'});await c.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));await c.route('https://**/*',r=>r.abort());return c;}
async function login(p,email){await p.goto(base+'/login',{waitUntil:'domcontentloaded'});await p.locator('#login-identifier').waitFor({timeout:60000});await p.locator('#login-identifier').fill(email);await p.locator('#login-password').fill('Password123!');await p.locator('button[type=submit]').dispatchEvent('click');await p.waitForURL('**/dashboard**',{timeout:30000});}
try {
 const c=await makeContext(), p=await c.newPage(), errors=[];p.on('pageerror',e=>errors.push(e.message));
 await login(p,'admin@northwindsoft.example');
 const data=await p.evaluate(async()=>{
   const h={Authorization:'Bearer '+localStorage.getItem('nw.v1.token')};
   const get=async u=>{const r=await fetch(u,{headers:h});return r.json()};
   const users=await get('/api/v1/admin/customers?role=Customer&search=casey.demo%40example.com&pageSize=20');
   const user=users.items.find(x=>x.email==='casey.demo@example.com');
   const owned=await get(`/api/v1/admin/customers/${user.id}/installable-products`);
   const products=await get('/api/v1/products?pageSize=100');
   return {user,owned,unowned:products.items.find(x=>!owned.some(y=>y.productId===x.id))};
 });
 const eligible=data.owned.find(x=>!['Pending','Scheduled','InProgress'].includes(x.lastRequestStatus));
 assert.ok(eligible,'Seeded customer needs one product without an open request');assert.ok(data.unowned);
 const checks=await p.evaluate(async({customerId,eligible,unowned})=>{
   const h={Authorization:'Bearer '+localStorage.getItem('nw.v1.token'),'Content-Type':'application/json'};
   async function post(body){const r=await fetch(`/api/v1/admin/customers/${customerId}/installations`,{method:'POST',headers:h,body:JSON.stringify(body)});return {status:r.status,body:await r.json()}}
   return {unowned:await post({productId:unowned,method:'Online'}),
           badMethod:await post({productId:eligible,method:999}),
           wrongOrder:await post({productId:eligible,method:'Online',orderId:'11111111-1111-1111-1111-111111111111'}),
           noAddress:await post({productId:eligible,method:'InPerson'})};
 },{customerId:data.user.id,eligible:eligible.productId,unowned:data.unowned.id});
 assert.equal(checks.unowned.body.code,'not_purchased');assert.equal(checks.badMethod.body.code,'invalid_installation_method');
 assert.equal(checks.wrongOrder.body.code,'invalid_order');assert.equal(checks.noAddress.body.code,'address_required');
 await p.goto(base+'/dashboard/admin/requests/installations',{waitUntil:'domcontentloaded'});
 const add=p.getByRole('button',{name:'ثبت درخواست نصب برای مشتری'});await add.waitFor({timeout:60000});await add.click();
 const modal=p.getByRole('dialog');await modal.waitFor();
 const search=modal.getByRole('textbox',{name:'جست‌وجوی مشتری'});await search.fill('casey.demo@example.com');
 const lookup=p.waitForResponse(r=>r.url().includes('/api/v1/admin/customers?') && new URL(r.url()).searchParams.get('search')==='casey.demo@example.com');
 await modal.getByRole('button',{name:'جست‌وجو',exact:true}).click();assert.equal((await lookup).status(),200);
 const customerSelect=modal.locator('select').nth(0);await customerSelect.locator(`option[value="${data.user.id}"]`).waitFor({state:"attached"});
 const productResponse=p.waitForResponse(r=>r.url().includes(`/customers/${data.user.id}/installable-products`));
 await customerSelect.selectOption(data.user.id);assert.equal((await productResponse).status(),200);
 const productSelect=modal.locator('select').nth(1);await productSelect.locator(`option[value="${eligible.productId}"]`).waitFor({state:"attached"});
 assert.equal(await productSelect.locator(`option[value="${data.unowned.id}"]`).count(),0);
 await productSelect.selectOption(eligible.productId);
 await modal.locator('select').nth(2).selectOption('InPerson');
 await modal.getByRole('button',{name:'ثبت درخواست',exact:true}).click();
 await modal.getByText('برای نصب حضوری، شهر و نشانی لازم است.').waitFor();
 await modal.locator('label').filter({hasText:'شهر'}).locator('input').fill('تهران');
 await modal.locator('label').filter({hasText:'نشانی'}).locator('input').fill('نشانی آزمون');
 await modal.locator('label').filter({hasText:'شماره تماس'}).locator('input').fill('09120000000');
 await modal.locator('label').filter({hasText:'توضیحات'}).locator('textarea').fill('درخواست آزمایشی مدیر برای مشتری');
 const saved=p.waitForResponse(r=>r.url().includes(`/customers/${data.user.id}/installations`) && r.request().method()==='POST');
 await modal.getByRole('button',{name:'ثبت درخواست',exact:true}).click();const savedRes=await saved;
 assert.equal(savedRes.status(),201,await savedRes.text());const created=await savedRes.json();
 assert.equal(created.productId,eligible.productId);assert.equal(created.customerEmail,'casey.demo@example.com');
 assert.equal(created.city,'تهران');assert.equal(created.method,'InPerson');
 await modal.waitFor({state:'hidden'});
 const row=p.locator('tbody tr').filter({hasText:'casey.demo@example.com'}).filter({hasText:eligible.productName});
 await row.first().waitFor({timeout:30000});
 await add.click();
 await search.fill('casey.demo@example.com');
 const duplicateLookup=p.waitForResponse(r=>r.url().includes('/api/v1/admin/customers?') && new URL(r.url()).searchParams.get('search')==='casey.demo@example.com');
 await modal.getByRole('button',{name:'جست‌وجو',exact:true}).click(); await duplicateLookup;
 await customerSelect.locator(`option[value="${data.user.id}"]`).waitFor({state:'attached'});
 const againProducts=p.waitForResponse(r=>r.url().includes(`/customers/${data.user.id}/installable-products`));
 await customerSelect.selectOption(data.user.id); await againProducts;
 await productSelect.locator(`option[value="${eligible.productId}"]`).waitFor({state:'attached'});
 await productSelect.selectOption(eligible.productId);
 const adminDuplicate=p.waitForResponse(r=>r.url().includes(`/customers/${data.user.id}/installations`) && r.request().method()==='POST');
 await modal.getByRole('button',{name:'ثبت درخواست',exact:true}).click();
 const duplicateAdminResponse=await adminDuplicate;
 assert.equal(duplicateAdminResponse.status(),422);
 assert.equal((await duplicateAdminResponse.json()).code,'installation_already_open');
 await modal.getByText('برایِ این ماژول یک درخواستِ باز دارید؛ تا بسته نشود درخواستِ تازه لازم نیست.').waitFor();
 await modal.getByRole('button',{name:'انصراف'}).click();
 // Existing request stays with the customer; duplicates and cross-user admin APIs are rejected.
 const cc=await makeContext(), customer=await cc.newPage();customer.on('pageerror',e=>errors.push(e.message));
 await login(customer,'casey.demo@example.com');
 const verify=await customer.evaluate(async({id,product})=>{
   const h={Authorization:'Bearer '+localStorage.getItem('nw.v1.token'),'Content-Type':'application/json'};
   const mine=await fetch('/api/v1/installations',{headers:h}).then(r=>r.json());
   const adminGet=await fetch(`/api/v1/admin/customers/${id}/installable-products`,{headers:h});
   const adminPost=await fetch(`/api/v1/admin/customers/${id}/installations`,{method:'POST',headers:h,body:JSON.stringify({productId:product,method:'Online'})});
   const duplicate=await fetch('/api/v1/installations',{method:'POST',headers:h,body:JSON.stringify({productId:product,method:'Online'})});
   return {mine,adminGet:adminGet.status,adminPost:adminPost.status,duplicate:duplicate.status,duplicateBody:await duplicate.json()};
 },{id:data.user.id,product:eligible.productId});
 assert.ok(verify.mine.some(x=>x.id===created.id));assert.equal(verify.adminGet,403);assert.equal(verify.adminPost,403);
 assert.equal(verify.duplicate,422);assert.equal(verify.duplicateBody.code,'installation_already_open');
 await customer.goto(base+'/dashboard/installations',{waitUntil:'domcontentloaded'});
 await customer.getByText('درخواست آزمایشی مدیر برای مشتری').waitFor({timeout:60000});
 assert.deepEqual(errors,[]);
 await cc.close();await c.close();console.log('PASS: admin customer/product selection, registration, customer visibility, validation, duplicates and 403 access');
} finally {await browser.close();}
