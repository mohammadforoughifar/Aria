// Browser integration test. Use only a local, in-memory seeded server.
// BASE=http://127.0.0.1:5231 CHROME_PATH=/path/to/chrome node tools/v1-product-form.mjs
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
const BASE = process.env.BASE || 'http://127.0.0.1:5231';
const slug = 'cart-price-test-' + Math.random().toString(36).slice(2, 9);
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
  await platforms.getByRole('button', {name:'اندروید'}).click();
  await platforms.getByRole('button', {name:'iOS'}).click();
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
  await p.locator('input[placeholder="قیمتِ طرح (تومان)"]').fill('50000000');
  await p.locator('input[placeholder="تعداد کاربران"]').fill('5');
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
  assert.deepEqual(new Set(saved.platforms), new Set(['Web','Android','Ios']));
  assert.equal(saved.plans.length, 1);
  assert.equal(saved.plans[0].priceToman, 50000000);
  assert.equal(saved.plans[0].seats, 5);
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
  assert.match(await planCard.innerText(), /۵ کاربر/);
  assert.match(await planCard.innerText(), /۱۲ ماه/);
  assert.match(await planCard.innerText(), /۵۰٬۰۰۰٬۰۰۰ تومان/);
  const cartResponse = p.waitForResponse(r => r.url().includes('/api/v1/cart/items') && r.request().method() === 'POST');
  await planCard.getByRole('button', {name:'افزودن به سبد'}).click();
  const cart = await (await cartResponse).json();
  const cartItem = cart.items.find(x => x.planId === saved.plans[0].id);
  assert.equal(cartItem.users, 5);
  assert.equal(cartItem.baseUnitPriceToman, 50000000);
  assert.equal(cart.currency, 'IRT');
  const categories = await p.evaluate(async () => (await fetch('/api/v1/categories')).json());
  const category = categories.find(x => x.slug === cartItem.categorySlug);
  assert.ok(category && category.pricing.maxUsers > 5 && category.pricing.allowMultiCompany, JSON.stringify(category));
  await p.goto(`${BASE}/cart`, {waitUntil:'domcontentloaded'});
  const row = p.locator('.cart-item').filter({has:p.locator(`a[href="/products/${slug}"]`)});
  await row.waitFor({timeout:60000});
  await p.waitForTimeout(1000);
  assert.match(await row.innerText(), /۵ کاربر در قیمت پایه شامل است/);
  assert.equal(await row.getByRole('button', {name:'کاهشِ کاربر'}).isDisabled(), true);
  async function edit(name) {
    const response = p.waitForResponse(r => r.url().includes('/configuration') && r.request().method() === 'PUT');
    await row.getByRole('button', {name}).click();
    const res = await response;
    assert.equal(res.status(), 200, await res.text());
    const data = await res.json();
    await p.waitForTimeout(300);
    return data.items.find(x => x.id === cartItem.id);
  }
  let current = await edit('افزایشِ کاربر');
  assert.equal(current.users, 6);
  assert.equal(current.baseToman, 50000000);
  assert.equal(current.baseUnitPriceToman, 50000000 + category.pricing.pricePerUserToman);
  current = await edit('افزایشِ شرکت');
  assert.equal(current.extraCompanies, 1);
  assert.equal(current.baseUnitPriceToman, 50000000 + category.pricing.pricePerUserToman + (category.pricing.companiesIncluded <= 1 ? category.pricing.pricePerExtraCompanyToman : 0));
  current = await edit(/اندروید/);
  assert.equal(current.includeAndroid, true);
  assert.equal(current.androidToman, category.pricing.priceAndroidToman);
  current = await edit(/iOS/);
  assert.equal(current.includeIos, true);
  assert.equal(current.iosToman, category.pricing.priceIosToman);
  current = await edit(/iOS/);
  current = await edit(/اندروید/);
  current = await edit('کاهشِ شرکت');
  current = await edit('کاهشِ کاربر');
  assert.equal(current.baseUnitPriceToman, 50000000);
  const quantityResponse = p.waitForResponse(r => r.url().includes('/cart/items/') && !r.url().includes('/configuration') && r.request().method() === 'PUT');
  await row.getByRole('button', {name:'افزایش', exact:true}).click();
  const qr = await quantityResponse;
  assert.equal(qr.status(), 200);
  const qc = await qr.json();
  current = qc.items.find(x => x.id === cartItem.id);
  assert.equal(current.quantity, 2);
  assert.equal(current.lineBaseTotalToman, 100000000);
  current = await edit('افزایشِ کاربر');
  current = await edit('افزایشِ شرکت');
  current = await edit(/اندروید/);
  const configuredPrice = 50000000 + category.pricing.pricePerUserToman
    + (category.pricing.companiesIncluded <= 1 ? category.pricing.pricePerExtraCompanyToman : 0)
    + category.pricing.priceAndroidToman;
  assert.equal(current.baseUnitPriceToman, configuredPrice);
  const discountedPrice = Math.floor((configuredPrice - 3000000) / 1000) * 1000;
  // Two plans of one product, each with its own capped campaign quote.
  const setup = await p.evaluate(async ([base, productId]) => {
    const headers = { Authorization:`Bearer ${localStorage.getItem('nw.v1.token')}`, 'Content-Type':'application/json' };
    async function post(path, body) {
      const res = await fetch(base + path, { method:'POST', headers, body:JSON.stringify(body) });
      const data = await res.json(); if (!res.ok) throw new Error(JSON.stringify(data)); return data;
    }
    const plan = await post(`/api/v1/products/${productId}/plans`, {name:'Second plan',tier:'MultiUser',billingType:'Annual',priceToman:80000000,seats:10,licenseMonths:12});
    const campaign = await post('/api/v1/admin/campaigns', {title:'Capped test ' + productId,percentOff:10,maxDiscountPerUnitToman:3000000,
      startsAt:new Date(Date.now()-86400000).toISOString(),endsAt:new Date(Date.now()+86400000).toISOString(),productIds:[productId]});
    const cart = await post('/api/v1/cart/items', {planId:plan.id,quantity:1,sessionKey:'test-session'});
    return {plan,cart,campaign};
  }, [BASE,saved.id]);
  const firstQuoted = setup.cart.items.find(x => x.planId === saved.plans[0].id);
  const secondQuoted = setup.cart.items.find(x => x.planId === setup.plan.id);
  assert.equal(firstQuoted.unitPriceToman, discountedPrice);
  assert.equal(firstQuoted.lineDiscountToman, (configuredPrice - discountedPrice) * 2);
  assert.equal(secondQuoted.unitPriceToman, 77000000);
  const checkout = await p.evaluate(async base => {
    const token = localStorage.getItem('nw.v1.token');
    const r = await fetch(`${base}/api/v1/checkout`, { method:'POST',
      headers: { Authorization:`Bearer ${token}`, 'Content-Type':'application/json' },
      body:JSON.stringify({ sessionKey:'test-session', billingName:'آزمون محلی', billingEmail:'test@example.com', billingMobile:'09120000000' }) });
    return {status:r.status, data:await r.json()};
  }, BASE);
  assert.equal(checkout.status, 201, JSON.stringify(checkout.data));
  const ordered = checkout.data.order.items.find(x => x.planId === saved.plans[0].id);
  assert.equal(ordered.users, 6);
  assert.equal(ordered.extraCompanies, 1);
  assert.equal(ordered.includeAndroid, true);
  assert.equal(ordered.unitPriceBeforeDiscountToman, configuredPrice);
  assert.equal(ordered.quantity, 2);
  assert.equal(ordered.unitPriceToman, discountedPrice);
  assert.equal(ordered.discountToman, (configuredPrice - discountedPrice) * 2);
  const orderedSecond = checkout.data.order.items.find(x => x.planId === setup.plan.id);
  assert.equal(orderedSecond.unitPriceBeforeDiscountToman, 80000000);
  assert.equal(orderedSecond.unitPriceToman, 77000000);
  assert.equal(orderedSecond.discountToman, 3000000);
  assert.equal(checkout.data.order.currency, 'IRT');
  const history = await p.evaluate(async ([base,campaignId,orderId]) => {
    const headers = { Authorization:`Bearer ${localStorage.getItem('nw.v1.token')}` };
    const changed = await fetch(`${base}/api/v1/admin/campaigns/${campaignId}/active?active=false`, {method:'POST',headers});
    if (!changed.ok) throw new Error(`Campaign status ${changed.status}`);
    const res = await fetch(`${base}/api/v1/orders/${orderId}`, {headers});
    if (!res.ok) throw new Error(`Order status ${res.status}`);
    return res.json();
  }, [BASE,setup.campaign.id,checkout.data.order.id]);
  const historic = history.items.find(x => x.planId === saved.plans[0].id);
  assert.equal(historic.unitPriceToman, discountedPrice);
  assert.equal(historic.unitPriceBeforeDiscountToman, configuredPrice);
  assert.equal(historic.discountToman, (configuredPrice - discountedPrice) * 2);
  // Simulated legacy API response checks the warning and removal affordance in UI.
  const simulated = structuredClone(setup.cart);
  simulated.items = [simulated.items.find(x => x.planId === saved.plans[0].id)];
  simulated.items[0].pricingOrigin = 'Legacy';
  simulated.items[0].requiresReconfiguration = true;
  await p.route('**/api/v1/cart?*', async route => {
    if (route.request().method() === 'GET') await route.fulfill({json:simulated});
    else await route.continue();
  });
  await p.goto(`${BASE}/cart`, {waitUntil:'domcontentloaded'});
  const oldRow = p.locator('.cart-item').filter({has:p.locator(`a[href="/products/${slug}"]`)});
  await oldRow.waitFor({timeout:60000});
  assert.match(await oldRow.innerText(), /برای ادامه آن را حذف/);
  assert.equal(await oldRow.getByRole('button', {name:'افزایشِ کاربر'}).isDisabled(), true);
  assert.equal(await oldRow.getByRole('button', {name:'حذفِ قلم'}).isEnabled(), true);
  assert.equal(await p.getByText('ادامه و تسویه').getAttribute('href'), null);
  await p.unroute('**/api/v1/cart?*');
  assert.deepEqual(errors, []);
  console.log('PASS: 50 million plan, UI user/company/mobile edits, quantity, capped campaign and two-plan checkout');
} finally { await browser.close(); }
