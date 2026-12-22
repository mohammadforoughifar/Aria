// Run only against a local seeded, in-memory server.
import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
const base = process.env.BASE || 'http://127.0.0.1:5231';
const browser = await chromium.launch({headless:true,executablePath:process.env.CHROME_PATH,args:['--no-sandbox']});
async function context() {
  const c=await browser.newContext({viewport:{width:1500,height:1100},locale:'fa-IR'});
  await c.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));
  await c.route('https://**/*',r=>r.abort());
  return c;
}
async function login(p,email) {
  await p.goto(base+'/login',{waitUntil:'domcontentloaded'});
  await p.locator('#login-identifier').waitFor({timeout:60000});
  await p.locator('#login-identifier').fill(email);
  await p.locator('#login-password').fill('Password123!');
  await p.locator('button[type=submit]').click();
  await p.waitForURL('**/dashboard**',{timeout:30000});
}
try {
 const c=await context(), p=await c.newPage(), errors=[];
 const firstName='کمپین یک '+Date.now(), secondName='کمپین دو '+Date.now(), editedName='کمپین ویرایش '+Date.now();
 p.on('pageerror',e=>errors.push(e.message));
 await login(p,'admin@northwindsoft.example');
 // Admin account has no purchase: disabled state must explain why and link to customer requests.
 await p.goto(base+'/dashboard/installations',{waitUntil:'domcontentloaded'});
 const empty=p.getByText('برای ثبت درخواست، باید در همین حساب');
 await empty.waitFor({timeout:60000});
 assert.equal(await p.getByRole('button',{name:'درخواستِ نصبِ تازه'}).isDisabled(),true);
 assert.equal(await p.getByRole('link',{name:'مشاهده و مدیریت درخواست‌های مشتریان'}).getAttribute('href'),'/dashboard/admin/requests/installations');
 // Admin products: every segmented type and independent category filter reaches API.
 await p.goto(base+'/dashboard/admin/products',{waitUntil:'domcontentloaded'});
 await p.locator('#product-category-filter').waitFor({timeout:60000});
 for (const [label,type] of [['ماژول','Module'],['وب','DesktopApp'],['افزونه','AddOn']]) {
   const response=p.waitForResponse(r=>r.url().includes('/api/v1/products?') && new URL(r.url()).searchParams.get('type')===type);
   await p.getByRole('tab',{name:label,exact:true}).click();
   const res=await response; assert.equal(res.status(),200); const data=await res.json();
   assert.ok(data.items.length>0); assert.ok(data.items.every(x=>x.type===type));
   await p.waitForFunction(type=>Array.from(document.querySelectorAll('tbody tr td:nth-child(3)')).every(td=>td.textContent.trim().length>0),type);
 }
 let response=p.waitForResponse(r=>r.url().includes('/api/v1/products?') && new URL(r.url()).searchParams.get('category')==='finance');
 await p.locator('#product-category-filter').selectOption('finance');
 let res=await response; let data=await res.json();
 assert.equal(new URL(res.url()).searchParams.get('type'),'AddOn'); assert.equal(data.items.length,0);
 await p.getByText('محصولی یافت نشد').waitFor({timeout:15000});
 response=p.waitForResponse(r=>r.url().includes('/api/v1/products?') && new URL(r.url()).searchParams.get('category')==='finance' && !new URL(r.url()).searchParams.has('type'));
 await p.getByRole('tab',{name:'همه',exact:true}).click();
 res=await response; data=await res.json(); assert.equal(data.items.length,2); assert.ok(data.items.every(x=>x.categorySlug==='finance'));
 for (const item of data.items) await p.locator('tbody a').filter({hasText:item.name}).first().waitFor({timeout:15000});
 assert.equal(await p.locator('tbody tr').count(),2);
 // Campaign creation, duplicate rejection, reset, editing and capped preview.
 await p.goto(base+'/dashboard/admin/campaigns',{waitUntil:'domcontentloaded'});
 const title=p.locator('input[placeholder="یلدایِ ۱۴۰۴"]'); await title.waitFor({timeout:60000});
 assert.equal(await p.getByRole('button',{name:'کمپین جدید'}).count(),0);
 const section=p.locator('.card--pad').filter({has:title});
 await section.getByText('پک‌هایِ سازمانی هم خودکار شامل شوند').click();
 const search=section.getByRole('searchbox',{name:'جست‌وجو در نام یا دستهٔ محصول'});
 await search.fill('');
 const productChoice=section.locator('label.check').filter({has: p.locator('span.clamp-1')}).first();
 await productChoice.waitFor({timeout:30000});
 const selectedName=(await productChoice.locator('span.clamp-1').innerText()).trim();
 await productChoice.locator('input').check();
 await title.fill(firstName);
 const pct=section.locator('input[type=number]').first(); await pct.fill('25'); await pct.blur();
 const max=section.locator('input[placeholder="بی‌سقف"]'); await max.fill('123456'); await max.blur();
 assert.match(await section.innerText(),/پیش‌نمایشِ تقریبی/);
 const catalog=await p.evaluate(async()=> (await (await fetch('/api/v1/products?pageSize=100')).json()).items);
 const price=catalog.find(x=>x.name===selectedName).basePriceToman;
 const expected=Math.floor((price-Math.min(price*0.25,123456))/1000)*1000;
 const faNum=s=>Number(s.replace(/[۰-۹]/g,c=>'۰۱۲۳۴۵۶۷۸۹'.indexOf(c)).replace(/[^0-9]/g,''));
 const preview=section.locator('.card--pad').filter({hasText:'پیش‌نمایشِ تقریبی'});
 assert.equal(faNum(await preview.locator('strong').first().innerText()),expected);
 const savedResponse=p.waitForResponse(r=>r.url().includes('/api/v1/admin/campaigns') && r.request().method()==='POST');
 await section.getByRole('button',{name:'ذخیرهٔ کمپین'}).click();
 res=await savedResponse; assert.equal(res.status(),201,await res.text());
 data=await res.json(); assert.equal(data.title,firstName); assert.equal(data.percentOff,25); assert.equal(data.maxDiscountPerUnitToman,123456);
 await p.waitForFunction(()=>document.querySelector('input[placeholder="یلدایِ ۱۴۰۴"]')?.value==='');
 assert.equal(await pct.inputValue(),'20'); assert.equal(await max.inputValue(),'');
 assert.equal(await section.locator('span.clamp-1').count()>0,true);
 assert.equal(await section.locator('label.check:has(span.clamp-1) input:checked').count(),0);
 await title.fill(firstName);
 const duplicate=p.waitForResponse(r=>r.url().includes('/api/v1/admin/campaigns') && r.request().method()==='POST');
 await section.getByRole('button',{name:'ذخیرهٔ کمپین'}).click();
 res=await duplicate; assert.equal(res.status(),409); await p.getByText('کمپینی با این نام از قبل هست.').first().waitFor({timeout:15000});
 assert.equal(await title.inputValue(),firstName);
 await title.fill(secondName);
 const second=p.waitForResponse(r=>r.url().includes('/api/v1/admin/campaigns') && r.request().method()==='POST');
 await section.getByRole('button',{name:'ذخیرهٔ کمپین'}).click();
 assert.equal((await second).status(),201);
 await p.waitForFunction(()=>document.querySelector('input[placeholder="یلدایِ ۱۴۰۴"]')?.value==='');
 const row=p.locator('tr').filter({has:p.locator('td > div.strong').getByText(firstName,{exact:true})});
 await row.waitFor({timeout:15000}); await row.locator('button[title="ویرایش"]').click();
 assert.equal(await title.inputValue(),firstName);
 await title.fill(editedName);
 const update=p.waitForResponse(r=>r.url().includes('/api/v1/admin/campaigns/') && r.request().method()==='PUT');
 await section.getByRole('button',{name:'ذخیرهٔ کمپین'}).click();
 assert.equal((await update).status(),200);
 await p.waitForFunction(()=>document.querySelector('input[placeholder="یلدایِ ۱۴۰۴"]')?.value==='');
 await p.getByText(editedName,{exact:true}).first().waitFor({timeout:15000});
 await c.close();
 const cc=await context(), customer=await cc.newPage(); customer.on('pageerror',e=>errors.push(e.message));
 await login(customer,'casey.demo@example.com');
 await customer.goto(base+'/dashboard/installations',{waitUntil:'domcontentloaded'});
 const add=customer.getByRole('button',{name:'درخواستِ نصبِ تازه'});
 await add.waitFor({timeout:60000}); await customer.waitForTimeout(1500);
 // Seeded customer has paid purchases; request can be opened and submitted.
 assert.equal(await add.isEnabled(),true);
 await add.click();
 const available = await customer.evaluate(async () => {
   const r=await fetch('/api/v1/installations/installable',{headers:{Authorization:'Bearer '+localStorage.getItem('nw.v1.token')}});
   return r.json();
 });
 const eligible = available.find(x => !['Pending','Scheduled','InProgress'].includes(x.lastRequestStatus));
 assert.ok(eligible, 'No seeded installable product without open request: '+JSON.stringify(available));
 await customer.locator('.modal select').first().selectOption(eligible.productId);
 await customer.getByRole('button',{name:'ثبتِ درخواست'}).waitFor({timeout:15000});
 const post=customer.waitForResponse(r=>r.url().endsWith('/api/v1/installations') && r.request().method()==='POST');
 await customer.getByRole('button',{name:'ثبتِ درخواست'}).click();
 const created=await post; assert.equal(created.status(),201,await created.text());
 const newInstallation=await created.json();
 await customer.getByText('درخواست ثبت شد',{exact:true}).waitFor({timeout:15000});
 await customer.getByRole('button',{name:'درخواستِ نصبِ تازه'}).click();
 await customer.locator('.modal select').first().selectOption(eligible.productId);
 const repeat=customer.waitForResponse(r=>r.url().endsWith('/api/v1/installations') && r.request().method()==='POST');
 await customer.getByRole('button',{name:'ثبتِ درخواست'}).click();
 assert.equal((await repeat).status(),422);
 await customer.getByText('برایِ این ماژول یک درخواستِ باز دارید؛ تا بسته نشود درخواستِ تازه لازم نیست.').first().waitFor({timeout:15000});
 // Simulate a failed lookup: never misreport it as an empty purchase history.
 await cc.route('**/api/v1/installations/installable', r=>r.fulfill({status:503,contentType:'application/json',body:'{"message":"خطای آزمایشی"}'}));
 await customer.reload({waitUntil:'domcontentloaded'});
 await customer.getByText('دریافتِ ماژول‌هایِ قابلِ نصب از سرور ممکن نشد.').waitFor({timeout:60000});
 assert.equal(await customer.getByRole('button',{name:'درخواستِ نصبِ تازه'}).isDisabled(),true);
 await cc.unroute('**/api/v1/installations/installable');
 await customer.getByRole('button',{name:'تلاشِ دوباره',exact:true}).click();
 await customer.waitForFunction(()=>Array.from(document.querySelectorAll('button')).some(b=>b.textContent.includes('درخواستِ نصبِ تازه') && !b.disabled));
 assert.equal(await customer.getByRole('button',{name:'درخواستِ نصبِ تازه'}).isEnabled(),true);
 const canceled=await customer.evaluate(async id => fetch('/api/v1/installations/'+id+'/cancel',{method:'POST',headers:{Authorization:'Bearer '+localStorage.getItem('nw.v1.token')}}).then(r=>r.status),newInstallation.id);
 assert.equal(canceled,200);
 assert.deepEqual(errors,[]);
 await cc.close();
 console.log('PASS: installation eligibility and submit, product type/category filters, campaign reset/create/duplicate/edit');
} finally {await browser.close();}
