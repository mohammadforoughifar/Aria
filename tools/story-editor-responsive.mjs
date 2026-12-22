// Run against a local in-memory API. No production data is changed.
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
const base=process.env.BASE || 'http://127.0.0.1:5231';
const browser=await chromium.launch({headless:true,executablePath:process.env.CHROME_PATH,args:['--no-sandbox']});
async function context(width,height){const c=await browser.newContext({viewport:{width,height},locale:'fa-IR'});await c.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));await c.route('https://**/*',r=>r.abort());return c;}
async function login(p){await p.goto(base+'/login',{waitUntil:'domcontentloaded'});await p.locator('#login-identifier').waitFor({timeout:60000});await p.locator('#login-identifier').fill('admin@northwindsoft.example');await p.locator('#login-password').fill('Password123!');await p.locator('button[type=submit]').dispatchEvent('click');await p.waitForURL('**/dashboard**',{timeout:30000});}
async function fit(p){return p.evaluate(()=>{const m=document.querySelector('.modal--story-editor'),body=m.querySelector('.modal__body'),r=m.getBoundingClientRect(), bad=[...m.querySelectorAll('.search-select, .search-select__trigger, .search-select__panel, .search-select__list, .search-select__option, .story-editor__details, .field, textarea, input')].filter(e=>{let x=e.getBoundingClientRect();return x.left < r.left-1 || x.right > r.right+1 || e.scrollWidth>e.clientWidth+2}).map(e=>[e.tagName,e.className,e.scrollWidth,e.clientWidth]);return {left:r.left,right:r.right,width:r.width,height:r.height,bodyScroll:body.scrollWidth,bodyWidth:body.clientWidth,docScroll:document.documentElement.scrollWidth,viewport:innerWidth,bad};});}
try {
 for(const [width,height] of [[320,568],[390,844],[768,1024],[1440,900]]){
  if(process.env.ONLY_EXTRA || (process.env.WIDTH && Number(process.env.WIDTH)!==width)) continue;
  const c=await context(width,height),p=await c.newPage(),errors=[];p.on('pageerror',e=>errors.push(e.message));await login(p);
  const data=await p.evaluate(async()=>{const h={Authorization:'Bearer '+localStorage.getItem('nw.v1.token')};const users=await (await fetch('/api/v1/admin/customers?search=casey.demo&pageSize=20',{headers:h})).json();const products=await (await fetch('/api/v1/products?pageSize=20')).json();return {customer:users.items[0],product:products.items[0]}});
  assert.ok(data.customer && data.product);
  await p.goto(base+'/dashboard/admin/customers',{waitUntil:'domcontentloaded'});const add=p.getByRole('button',{name:'تجربهٔ تازه',exact:true});await add.waitFor({timeout:60000});await add.click();const m=p.locator('.modal--story-editor');await m.waitFor();
  let rect=await fit(p);assert.ok(rect.left>=0&&rect.right<=width&&rect.bodyScroll<=rect.bodyWidth+2&&rect.docScroll<=width+2&&!rect.bad.length,JSON.stringify(rect));if(width===1440)assert.ok(rect.width>=800,JSON.stringify(rect));
  const customer=m.getByRole('button',{name:'انتخابِ مشتری از فهرست'});await customer.click();const customerSearch=m.getByRole('searchbox',{name:'جست‌وجوی مشتری'});
  const customerRes=p.waitForResponse(r=>r.url().includes('/api/v1/admin/customers?')&&new URL(r.url()).searchParams.get('search')==='casey.demo');await customerSearch.fill('casey.demo');assert.equal((await customerRes).status(),200);
  await m.getByRole('group',{name:'نتایج مشتریان'}).getByRole('button',{name:/casey\.demo/}).click();assert.match(await customer.innerText(),/casey\.demo/);assert.equal(await m.locator('input[placeholder="مثلاً سعید مرادی"]').count(),0);
  const product=m.getByRole('button',{name:'انتخابِ محصولِ مرتبط'});await product.click();const productSearch=m.getByRole('searchbox',{name:'جست‌وجوی محصول'});
  const productRes=p.waitForResponse(r=>r.url().includes('/api/v1/products?')&&new URL(r.url()).searchParams.get('search')===data.product.name);await productSearch.fill(data.product.name);assert.equal((await productRes).status(),200);
  const productOption=m.getByRole('group',{name:'نتایج محصولات'}).getByRole('button',{name:data.product.name,exact:true});await productOption.waitFor({timeout:10000});
  rect=await fit(p);assert.ok(rect.bodyScroll<=rect.bodyWidth+2&&!rect.bad.length,JSON.stringify(rect));await productOption.click();assert.equal((await product.innerText()).trim(),data.product.name);
  const labels=await m.locator('.story-editor__details .field__label').allTextContents();assert.match(labels[0],/سمت/);assert.match(labels[1],/امتیاز/);assert.match(labels[2],/نوعِ تجربه/);
  await m.getByRole('button',{name:'صدا'}).click();await m.getByText('فایلِ صوتی',{exact:false}).first().waitFor();await m.getByRole('button',{name:'متن',exact:true}).click();
  if(width===1440){
   const quote='آزمون تجربه مشتری، متن آزمایشی '+Date.now();await m.locator('textarea').fill(quote);await m.locator('input[placeholder="مدیر مالی"]').fill('مدیر آزمایشی');
   const post=p.waitForResponse(r=>r.url().endsWith('/api/v1/admin/testimonials')&&r.request().method()==='POST');await m.getByRole('button',{name:'ذخیره',exact:true}).click();const response=await post;assert.equal(response.status(),201,await response.text());const request=JSON.parse(response.request().postData());assert.equal(request.userId,data.customer.id);assert.equal(request.productId,data.product.id);assert.equal(request.authorRole,'مدیر آزمایشی');assert.equal(request.kind,'Text');assert.equal(request.quote,quote);await m.waitFor({state:'detached'});
   await p.getByRole('tab',{name:'تجربه‌ها'}).click();const row=p.locator('tbody tr').filter({hasText:quote});await row.waitFor({timeout:10000});await row.locator('button[title="ویرایش"]').click();await m.waitFor();assert.match(await customer.innerText(),/casey\.demo/);assert.equal((await product.innerText()).trim(),data.product.name);
   await product.click();await m.getByRole('button',{name:'بدونِ محصول (تجربهٔ عمومیِ صفحهٔ اصلی)',exact:true}).click();
   const put=p.waitForResponse(r=>r.url().includes('/api/v1/admin/testimonials/')&&r.request().method()==='PUT');await m.getByRole('button',{name:'ذخیره',exact:true}).click();const updated=await put;assert.equal(updated.status(),200,await updated.text());assert.equal(JSON.parse(updated.request().postData()).productId,null);await m.waitFor({state:'detached'});
   // A manual testimonial remains supported with neither customer nor product.
   await add.click();await m.waitFor();await m.locator('input[placeholder="مثلاً سعید مرادی"]').fill('نام آزمایشی');await m.locator('textarea').fill('این یک تجربه آزمایشی دستی است.');
   const manual=p.waitForResponse(r=>r.url().endsWith('/api/v1/admin/testimonials')&&r.request().method()==='POST');await m.getByRole('button',{name:'ذخیره',exact:true}).click();const manualResponse=await manual;assert.equal(manualResponse.status(),201,await manualResponse.text());const manualBody=JSON.parse(manualResponse.request().postData());assert.equal(manualBody.userId,null);assert.equal(manualBody.productId,null);await m.waitFor({state:'detached'});
   // Starting from a specific customer keeps that customer selected.
   await p.getByRole('tab',{name:'مشتریان',exact:true}).click();const rowCustomer=p.locator('tbody tr').filter({hasText:'casey.demo@example.com'});await rowCustomer.waitFor();await rowCustomer.getByRole('button',{name:'تجربه‌ها'}).click();const stories=p.locator('.modal').filter({has:p.getByRole('button',{name:'تجربهٔ تازه برای این مشتری'})});await stories.getByRole('button',{name:'تجربهٔ تازه برای این مشتری'}).click();await m.waitFor();assert.match(await customer.innerText(),/casey\.demo/);assert.equal(await m.locator('input[placeholder="مثلاً سعید مرادی"]').count(),0);

  }
  assert.deepEqual(errors,[]);await c.close();console.log(`PASS experience editor ${width}x${height}`);
 }
 // Simulate a catalog/customer list larger than a page, an out-of-order response,
 // long unbroken labels and an HTTP failure; the real server is not modified.
 if(!process.env.WIDTH) {
  const c=await context(320,568),p=await c.newPage();await login(p);
  const sample=await p.evaluate(async()=>{const h={Authorization:'Bearer '+localStorage.getItem('nw.v1.token')};return {users:await (await fetch('/api/v1/admin/customers?search=casey.demo&pageSize=20',{headers:h})).json(),products:await (await fetch('/api/v1/products?pageSize=20')).json()}});
  let fail=true;const longName='محصول'+('بسیارطولانی'.repeat(25));
  await c.route('**/api/v1/admin/customers?*',async r=>{
   const u=new URL(r.request().url()),q=u.searchParams.get('search'),page=Number(u.searchParams.get('page')||1);
   if(q==='failuretest') { if(fail){await r.fulfill({status:503,contentType:'application/json',body:'{"message":"خطای آزمایشی"}'});return;} await r.fulfill({json:sample.users});return; }
   if(q==='pagetest') {const item={...sample.users.items[0],fullName:page===1?'مشتری صفحه اول':'مشتری صفحه دوم'};await r.fulfill({json:{items:[item],meta:{...sample.users.meta,page,pageSize:20,totalCount:21,totalPages:2}}});return;}
   if(q==='slowtest') { await new Promise(resolve=>setTimeout(resolve,1400)); const item={...sample.users.items[0],fullName:'نتیجه قدیمی'};await r.fulfill({json:{...sample.users,items:[item]}});return; }
   await r.continue();
  });
  await c.route('**/api/v1/products?*',async r=>{const u=new URL(r.request().url());if(u.searchParams.get('search')==='longtest'){await r.fulfill({json:{...sample.products,items:[{...sample.products.items[0],name:longName}],meta:{...sample.products.meta,totalCount:1,totalPages:1}}});}else await r.continue();});
  await p.goto(base+'/dashboard/admin/customers',{waitUntil:'domcontentloaded'});const add=p.getByRole('button',{name:'تجربهٔ تازه',exact:true});await add.waitFor({timeout:60000});await add.click();const m=p.locator('.modal--story-editor');await m.waitFor();
  const cust=m.getByRole('button',{name:'انتخابِ مشتری از فهرست'});await cust.click();const input=m.getByRole('searchbox',{name:'جست‌وجوی مشتری'});
  await input.fill('pagetest');await m.getByRole('button',{name:/مشتری صفحه اول/}).waitFor();await m.getByRole('button',{name:'بعدی',exact:true}).click();await m.getByRole('button',{name:/مشتری صفحه دوم/}).waitFor();await m.getByRole('button',{name:'قبلی',exact:true}).click();await m.getByRole('button',{name:/مشتری صفحه اول/}).waitFor();
  await input.fill('slowtest');await p.waitForTimeout(400);await input.fill('casey.demo');await m.getByRole('button',{name:/casey\.demo/}).click();await p.waitForTimeout(1600);assert.match(await cust.innerText(),/casey\.demo/);assert.doesNotMatch(await cust.innerText(),/نتیجه قدیمی/);await cust.click();
  await input.fill('failuretest');await m.getByRole('alert').getByText('دریافت فهرست ممکن نشد.').waitFor();fail=false;await m.getByRole('button',{name:'تلاش دوباره'}).click();await m.getByRole('button',{name:/casey\.demo/}).waitFor();await cust.click();
  const product=m.getByRole('button',{name:'انتخابِ محصولِ مرتبط'});await product.click();await m.getByRole('searchbox',{name:'جست‌وجوی محصول'}).fill('longtest');const longOption=m.getByRole('button',{name:longName,exact:true});await longOption.waitFor();let r=await fit(p);assert.ok(!r.bad.length&&r.bodyScroll<=r.bodyWidth+2,JSON.stringify(r));await longOption.click();r=await fit(p);assert.ok(!r.bad.length&&r.bodyScroll<=r.bodyWidth+2,JSON.stringify(r));
  await c.close();console.log('PASS paging, stale results, retry and long names');
 }
} finally {await browser.close();}
