// Browser integration test. Use only a local, in-memory seeded server.
// BASE=http://127.0.0.1:5231 CHROME_PATH=/path/to/chrome node tools/v1-product-form.mjs
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
const BASE = process.env.BASE || 'http://127.0.0.1:5231';
const slug = 'toman-test-' + Math.random().toString(36).slice(2, 9);
const browser = await chromium.launch({ headless: true,
  ...(process.env.CHROME_PATH ? { executablePath: process.env.CHROME_PATH } : {}), args: ['--no-sandbox'] });
try {
  const context = await browser.newContext({ viewport: { width: 1500, height: 1100 }, locale: 'fa-IR' });
  await context.route('**/appsettings.json', r => r.fulfill({ contentType: 'application/json', body: '{"ApiBaseUrl":""}' }));
  await context.route('https://**/*', r => r.abort());
  const p = await context.newPage();
  const errors = [];
  p.on('pageerror', e => errors.push(e.message));
  await p.goto(BASE + '/login', { waitUntil: 'domcontentloaded' });
  await p.locator('#login-identifier').waitFor({timeout:60000});
  await p.locator('#login-identifier').fill('admin@northwindsoft.example');
  await p.locator('#login-password').fill('Password123!');
  await p.locator('button[type=submit]').click();
  await p.waitForURL('**/dashboard', { timeout: 30000 });
  await p.goto(BASE + '/dashboard/admin/products/new', { waitUntil: 'domcontentloaded' });
  await p.locator('input[placeholder="مثل: سپیدار"]').waitFor({timeout:60000});
  await p.waitForTimeout(1000);
  const type = p.locator('div.field:has(span.field__label:text("نوعِ محصول")) select');
  assert.equal(await type.inputValue(), 'DesktopApp');
  assert.match(await type.locator('option:checked').innerText(), /وب/);
  const platforms = p.locator('div.field:has(span.field__label:text("سکوها"))');
  assert.equal(await platforms.locator('button:has-text("وب")').getAttribute('aria-pressed'), 'true');
  assert.equal(await platforms.locator('button:has-text("ویندوز")').getAttribute('aria-pressed'), 'false');
  await p.locator('input[placeholder="مثل: سپیدار"]').fill('آزمون محصول وب');
  await p.locator('input[placeholder="sepidaar"]').fill(slug);
  await p.locator('textarea').first().fill('این یک توضیح معتبر برای محصول آزمایشی است.');
  await p.locator('.field:has(span.field__label:text("قیمتِ پایه (تومان)")) input').fill('12500000');
  await p.locator('.switch:has-text("اشتراکِ ابری")').click();
  await p.locator('.field:has(span.field__label:text("اشتراکِ ماهانه (تومان)")) input').fill('500000');
  await p.locator('.field:has(span.field__label:text("اشتراکِ سالانه (تومان)")) input').fill('5000000');
  await p.locator('input[placeholder="نامِ طرح — مثل: تک‌کاربره"]').fill('طرح سالانه ۵۰ کاربر');
  await p.locator('select:has(option[value="MultiUser"])').selectOption('MultiUser');
  await p.locator('select:has(option[value="Annual"])').selectOption('Annual');
  await p.locator('input[placeholder="قیمتِ طرح (تومان)"]').fill('1200000');
  await p.locator('input[placeholder="تعداد کاربران"]').fill('50');
  const months = p.locator('input[placeholder="مدت اعتبار به ماه"]');
  assert.equal(await months.inputValue(), '12');
  assert.equal(await months.isDisabled(), true);
  await p.getByRole('button', {name:'افزودن به فهرست'}).click();
  await p.getByRole('button', {name:'ذخیره', exact:true}).first().click();
  await p.waitForURL('**/dashboard/admin/products', {timeout:30000});
  let saved = await p.evaluate(async ([base, slug]) => {
    const r = await fetch(`${base}/api/v1/products/slug/${slug}`); return await r.json();
  }, [BASE, slug]);
  assert.equal(saved.basePriceToman, 12500000);
  assert.equal(saved.cloudEnabled, true);
  assert.equal(saved.cloudMonthlyPriceToman, 500000);
  assert.equal(saved.cloudAnnualPriceToman, 5000000);
  assert.deepEqual(saved.platforms, ['Web']);
  assert.equal(saved.plans.length, 1);
  assert.equal(saved.plans[0].priceToman, 1200000);
  assert.equal(saved.plans[0].seats, 50);
  assert.equal(saved.plans[0].licenseMonths, 12);
  const response = await p.evaluate(async ([base, id]) => {
    const token = localStorage.getItem('nw.v1.token');
    const headers = { 'Authorization': `Bearer ${token}`, 'Content-Type': 'application/json' };
    const bad = await fetch(`${base}/api/v1/products/${id}/plans`, {method:'POST', headers,
      body:JSON.stringify({name:'invalid annual', tier:'MultiUser', billingType:'Annual', priceToman:1, seats:50, licenseMonths:50})});
    const anonymous = await fetch(`${base}/api/v1/plans/${id}/annual-duration`, {method:'PUT'});
    return {bad:bad.status, anonymous:anonymous.status};
  }, [BASE, saved.id]);
  assert.equal(response.bad, 400);
  assert.equal(response.anonymous, 401);
  await p.goto(`${BASE}/dashboard/admin/products/${saved.id}`, {waitUntil:'domcontentloaded'});
  await p.locator('.field:has(span.field__label:text("قیمتِ پایه (تومان)")) input').waitFor({timeout:60000});
  await p.waitForTimeout(500);
  const normalize = s => s.replace(/[۰-۹]/g, c => '۰۱۲۳۴۵۶۷۸۹'.indexOf(c)).replace(/\D/g, '');
  assert.equal(normalize(await p.locator('.field:has(span.field__label:text("قیمتِ پایه (تومان)")) input').inputValue()), '12500000');
  await p.getByRole('button', {name:'ذخیره', exact:true}).first().click();
  await p.waitForURL('**/dashboard/admin/products', {timeout:30000});
  saved = await p.evaluate(async ([base, slug]) => (await fetch(`${base}/api/v1/products/slug/${slug}`)).json(), [BASE, slug]);
  assert.equal(saved.basePriceToman, 12500000);
  assert.equal(saved.cloudMonthlyPriceToman, 500000);
  assert.equal(saved.cloudAnnualPriceToman, 5000000);
  assert.equal(saved.plans[0].licenseMonths, 12);
  await p.goto(`${BASE}/products/${slug}`, {waitUntil:'domcontentloaded'});
  const planCard = p.locator('.plan').filter({hasText:'طرح سالانه ۵۰ کاربر'}).first();
  await planCard.waitFor({timeout:60000});
  assert.match(await planCard.innerText(), /۵۰ کاربر/);
  assert.match(await planCard.innerText(), /۱۲ ماه/);
  assert.match(await planCard.innerText(), /۱٬۲۰۰٬۰۰۰ تومان/);
  const cartResponse = p.waitForResponse(r => r.url().includes('/api/v1/cart/items') && r.request().method() === 'POST');
  await planCard.getByRole('button', {name:'افزودن به سبد'}).click();
  const cart = await (await cartResponse).json();
  const cartItem = cart.items.find(x => x.planId === saved.plans[0].id);
  assert.equal(cartItem.users, 50);
  assert.equal(cartItem.baseUnitPriceToman, 1200000);
  assert.equal(cart.currency, 'IRT');
  const checkout = await p.evaluate(async base => {
    const token = localStorage.getItem('nw.v1.token');
    const r = await fetch(`${base}/api/v1/checkout`, { method:'POST',
      headers: { Authorization:`Bearer ${token}`, 'Content-Type':'application/json' },
      body:JSON.stringify({ sessionKey:'test-session', billingName:'آزمون محلی', billingEmail:'test@example.com', billingMobile:'09120000000' }) });
    return {status:r.status, data:await r.json()};
  }, BASE);
  assert.equal(checkout.status, 201, JSON.stringify(checkout.data));
  const ordered = checkout.data.order.items.find(x => x.planId === saved.plans[0].id);
  assert.equal(ordered.users, 50);
  assert.equal(ordered.unitPriceBeforeDiscountToman, 1200000);
  assert.equal(checkout.data.order.currency, 'IRT');
  // Simulate a legacy 50-month response to exercise the explicit correction UI.
  const legacyUrl = `**/api/v1/products/${saved.id}`;
  await p.route(legacyUrl, async route => {
    if (route.request().method() !== 'GET') return route.continue();
    const response = await route.fetch();
    const data = await response.json();
    data.plans[0].licenseMonths = 50;
    await route.fulfill({ response, json:data });
  });
  p.once('dialog', dialog => dialog.accept());
  await p.goto(`${BASE}/dashboard/admin/products/${saved.id}`, {waitUntil:'domcontentloaded'});
  const repair = p.getByRole('button', {name:'اصلاح به ۱۲ ماه'});
  await repair.waitFor({timeout:60000});
  const fixResponse = p.waitForResponse(r => r.url().includes('/annual-duration') && r.request().method() === 'PUT');
  await repair.click();
  assert.equal((await fixResponse).status(), 200);
  await repair.waitFor({state:'hidden', timeout:15000});
  await p.unroute(legacyUrl);
  assert.deepEqual(errors, []);
  console.log('PASS: web defaults, toman create/edit/display/cart/checkout prices, 50 seats and 12 months, server validation and authorization');
} finally { await browser.close(); }
