// Browser regression for the package selection and first-purchase estimate.
// Local InMemory seeded server only: this test exercises selection but never saves it.
import assert from 'node:assert/strict';
const { chromium } = await import(process.env.PLAYWRIGHT_MODULE || 'playwright-core');
const base = process.env.BASE || 'http://127.0.0.1:5261';
if (!['127.0.0.1','localhost','::1'].includes(new URL(base).hostname)) throw new Error('local server only');
const browser = await chromium.launch({headless:true,executablePath:process.env.CHROME_PATH,args:['--no-sandbox']});
const page = await browser.newPage({viewport:{width:1440,height:1000},locale:'fa-IR'});
const errors=[];let cartWrites=0;
page.on('pageerror',e=>errors.push(e.message));
page.on('request',r=>{if (/\/api\/v1\/cart/.test(r.url()) && !['GET','HEAD'].includes(r.method()))cartWrites++;});
await page.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));
await page.route('https://**/*',r=>r.abort());
const digits = s => Number(s.replace(/[۰-۹]/g,c=>'۰۱۲۳۴۵۶۷۸۹'.indexOf(c)).replace(/[٠-٩]/g,c=>'٠١٢٣٤٥٦٧٨٩'.indexOf(c)).replace(/[^0-9]/g,''));
try {
 const cats=await (await page.request.get(base+'/api/v1/categories')).json();
 const finance=cats.find(c=>c.slug==='finance'), sales=cats.find(c=>c.slug==='sales');
 assert.ok(finance.pricing.packageWebPriceToman != null && sales.pricing.packageAndroidPriceToman != null,'sample category package prices must be configured');
 const financeProducts=(await (await page.request.get(base+'/api/v1/products?category=finance&pageSize=100')).json()).items;
 const salesProducts=(await (await page.request.get(base+'/api/v1/products?category=sales&pageSize=100')).json()).items;
 await page.goto(base+'/package-purchase',{waitUntil:'domcontentloaded'});
 await page.getByRole('heading',{name:'بسته‌تان را مطابق نیاز بچینید'}).waitFor({timeout:90000});
 await page.locator('.package-category').filter({hasText:finance.name}).click();
 await page.locator('.product-option').first().waitFor({timeout:30000});
 await page.locator('.platform-option').filter({hasText:'وب / دسکتاپ'}).click();
 assert.ok(await page.getByText('قیمت پایه بسته (نصبی').count(),'package base price box is shown for the chosen delivery type');
 const platformPrice=(pricing,flag)=>flag===2?pricing.packageAndroidPriceToman:flag===4?pricing.packageIosPriceToman:pricing.packageWebPriceToman;
 const effectivePlatformTotal=(pricing,...flags)=>[...new Set(flags)].reduce((s,f)=>s+platformPrice(pricing,f),0);
 for (const product of financeProducts) await page.locator('.product-option').filter({hasText:product.name}).click();
 const users=page.locator('.extra-field').filter({hasText:'تعداد کل کاربران'}).locator('input');
 const companies=page.locator('.extra-field').filter({hasText:'تعداد کل شرکت‌ها'}).locator('input');
 await users.fill('1500'); await users.blur(); await companies.fill('2'); await companies.blur();
 const expectedFinance=finance.pricing.packageWebPriceToman + financeProducts.reduce((s,x)=>s+x.basePriceToman,0)
    +(1500-finance.pricing.usersIncluded)*finance.pricing.pricePerUserToman
    +(2-finance.pricing.companiesIncluded)*finance.pricing.pricePerExtraCompanyToman;
 assert.equal(digits(await page.locator('.summary-total strong').innerText()),expectedFinance,'shared extras and platform charged once for two products');
 await page.locator('.package-category').filter({hasText:sales.name}).click();
 await page.locator('.product-option').filter({hasText:'کانون'}).waitFor();
 await page.locator('.platform-option').filter({hasText:'اندروید'}).click();
 const supported=salesProducts.find(x=>x.name==='کانون');
 await page.locator('.product-option').filter({hasText:supported.name}).click();
 const incompatible=salesProducts.find(x=>!x.platforms.includes('Android'));
 assert.ok(incompatible);
 assert.equal(await page.locator('.product-option').filter({hasText:incompatible.name}).locator('input').isDisabled(),true,'unsupported platform cannot be selected');
 assert.equal(await page.locator('.summary-package').count(),2);
 assert.equal(digits(await page.locator('.summary-total strong').innerText()),expectedFinance+effectivePlatformTotal(sales.pricing,sales.pricing.localDefaultPlatform??1,2)+supported.basePriceToman,'android second package includes the admin default platform once');
 await page.locator('.platform-option').filter({hasText:'iOS'}).click();
 assert.equal(digits(await page.locator('.summary-total strong').innerText()),expectedFinance+effectivePlatformTotal(sales.pricing,sales.pricing.localDefaultPlatform??1,2,4)+supported.basePriceToman,'android and iOS prices each charged once on top of the default platform');
 await page.locator('.platform-option').filter({hasText:'iOS'}).click();
 assert.equal(await page.getByRole('button',{name:'ذخیره بسته انتخاب‌شده در سبد'}).isDisabled(),false);
 await page.locator('.package-category').filter({hasText:finance.name}).click();
 assert.equal(await users.inputValue(),'1500','category configuration is retained');
 await users.fill('0'); await users.blur();
 await page.getByRole('alert').filter({hasText:'تعداد کاربران باید'}).waitFor();
 assert.equal(await users.inputValue(),String(finance.pricing.usersIncluded),'invalid count resets to included minimum');
 await users.fill('0'); await users.blur();
 assert.equal(await users.inputValue(),String(finance.pricing.usersIncluded),'repeated invalid count also resets');
 assert.equal(await page.locator('.product-option input:checked').count(),financeProducts.length);
 await page.setViewportSize({width:390,height:844});
 assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=window.innerWidth+1),true,'no horizontal overflow on mobile');
 assert.equal(cartWrites,0,'selection without saving never mutates cart'); assert.deepEqual(errors,[]);
 // Simulate a category whose administrator disabled mobile versions.
 await page.route('**/api/v1/categories', async route => {
   const altered = cats.map(c => c.id === sales.id ? {...c, pricing:{...c.pricing, allowMobileAddons:false}} : c);
   await route.fulfill({status:200, contentType:'application/json', body:JSON.stringify(altered)});
 });
 await page.reload({waitUntil:'domcontentloaded'});
 await page.locator('.package-category').filter({hasText:sales.name}).waitFor({timeout:60000});
 await page.locator('.package-category').filter({hasText:sales.name}).click();
 await page.locator('.product-option').first().waitFor();
 assert.equal(await page.locator('.platform-option').filter({hasText:'اندروید'}).locator('input').isDisabled(),true,'disabled category mobile is not selectable');
 const defaultFlag=sales.pricing.localDefaultPlatform??1; const defaultText=defaultFlag===2?'اندروید':defaultFlag===4?'iOS':'وب / دسکتاپ'; assert.equal(await page.locator('.platform-option').filter({hasText:defaultText}).locator('input').isDisabled(),true,'admin default platform is always included and cannot be removed');
 assert.equal(await page.locator('.platform-option').filter({hasText:'iOS'}).locator('input').isDisabled(),true,'disabled category iOS is not selectable');
 console.log('Package selection: shared prices, multi-package, Android only, platform combinations and compatibility, retained inputs, mobile, no cart writes: PASS (InMemory)');
} finally { await browser.close(); }
