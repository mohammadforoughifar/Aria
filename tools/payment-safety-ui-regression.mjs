// Local InMemory server only; no gateway, real account or card data is used.
import assert from 'node:assert/strict';
const {chromium}=await import(process.env.PLAYWRIGHT_MODULE || 'playwright-core');
const base=process.env.BASE || 'http://127.0.0.1:5261';
if (!['127.0.0.1','localhost','::1'].includes(new URL(base).hostname)) throw new Error('local only');
const browser=await chromium.launch({headless:true,executablePath:process.env.CHROME_PATH,args:['--no-sandbox']});
const page=await browser.newPage({locale:'fa-IR'});
try {
 const cats=await (await page.request.get(base+'/api/v1/categories')).json();
 const cat=cats.find(c=>c.slug==='finance');
 const products=(await (await page.request.get(base+'/api/v1/products?category=finance&pageSize=100')).json()).items;
 const key='guest-payment-safety-test';
 const add=await page.request.post(base+'/api/v1/cart/items',{data:{sessionKey:key,productId:products[0].id,users:cat.pricing.usersIncluded,quantity:1}});
 assert.equal(add.status(),200,await add.text());
 await page.addInitScript(k=>localStorage.setItem('nw.cart',k),key);
 await page.route('**/appsettings.json',r=>r.fulfill({contentType:'application/json',body:'{"ApiBaseUrl":""}'}));
 await page.route('https://**/*',r=>r.abort());
 await page.goto(base+'/checkout');
 await page.getByText('اطلاعات صورتحساب').waitFor({timeout:90000});
 await page.locator('label.field').filter({hasText:'نام و نام خانوادگی'}).locator('input').fill('Test Buyer');
 await page.locator('label.field').filter({hasText:'ایمیل'}).locator('input').fill('buyer@example.test');
 await page.locator('label.field').filter({hasText:'شماره موبایل'}).locator('input').fill('09120000000');
 await page.getByRole('button',{name:'ادامه',exact:false}).first().click();
 await page.getByText('صفحهٔ رسمی درگاه زرین‌پال',{exact:false}).waitFor();
 assert.equal(await page.getByText('شمارهٔ کارت',{exact:false}).count(),0,'store must not collect card number');
 assert.equal(await page.locator('input[placeholder*="4242"]').count(),0);
 await page.getByRole('button',{name:'ادامه',exact:false}).first().click();
 const pay=page.getByRole('button',{name:'پرداختِ',exact:false});
 await pay.waitFor(); assert.equal(await pay.isDisabled(),false,'payment button routes to the gateway');
 console.log('Checkout shows no card input and routes payment to the gateway: PASS (InMemory)');
} finally {await browser.close();}
