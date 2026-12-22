// Integration smoke test against a locally running demo API with in-memory data.
// npm --prefix tools install && BASE=http://127.0.0.1:5231 node tools/remember-login.mjs
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';

const base = process.env.BASE || 'http://127.0.0.1:5231';
const browser = await chromium.launch({
  headless: true,
  ...(process.env.CHROME_PATH ? { executablePath: process.env.CHROME_PATH } : {}),
  args: ['--no-sandbox']
});
try {
  const context = await browser.newContext();
  await context.addInitScript(() => {
    window.PasswordCredential = class { constructor(data) { Object.assign(this, data); } };
    Object.defineProperty(navigator.credentials, 'store', { configurable: true, value: async c => {
      // The stub records only metadata, not the password.
      sessionStorage.setItem('test.passwordManagerCall', JSON.stringify({ id: c.id, length: c.password.length }));
      return c;
    }});
  });
  await context.route('**/appsettings.json', r => r.fulfill({ contentType: 'application/json', body: '{"ApiBaseUrl":""}' }));
  await context.route('https://**/*', r => r.abort());
  const p = await context.newPage();
  const errors = [];
  p.on('pageerror', e => errors.push(e.message));
  const login = async () => {
    await p.goto(base + '/login', { waitUntil: 'domcontentloaded' });
    await p.locator('#login-identifier').waitFor({ timeout: 60000 });
    await p.waitForTimeout(1000);
  };
  const submit = async () => {
    await p.locator('button[type=submit]').click();
    await p.waitForURL('**/dashboard', { timeout: 30000 });
  };
  const clearSession = () => p.evaluate(() => {
    localStorage.removeItem('nw.v1.token');
    sessionStorage.removeItem('nw.v1.token');
    sessionStorage.removeItem('test.passwordManagerCall');
  });
  await login();
  assert.equal(await p.locator('#login-identifier').getAttribute('autocomplete'), 'username');
  assert.equal(await p.locator('#login-identifier').getAttribute('name'), 'username');
  assert.equal(await p.locator('#login-password').getAttribute('autocomplete'), 'current-password');
  await p.locator('#login-identifier').fill('casey.demo@example.com');
  await p.locator('#login-password').fill('wrongpassword');
  await p.locator('button[type=submit]').click();
  await p.waitForSelector('.auth-alert--bad', { timeout: 20000 });
  assert.equal(await p.evaluate(() => localStorage.getItem('nw.login.identifier')), null);
  assert.equal(await p.evaluate(() => sessionStorage.getItem('test.passwordManagerCall')), null);
  await p.locator('#login-password').fill('Password123!');
  await submit();
  assert.equal(await p.evaluate(() => localStorage.getItem('nw.login.identifier')), 'casey.demo@example.com');
  assert.deepEqual(await p.evaluate(() => JSON.parse(sessionStorage.getItem('test.passwordManagerCall'))),
    { id: 'casey.demo@example.com', length: 12 });
  assert.equal(await p.evaluate(() => Object.values(localStorage).some(x => x.includes('Password123!'))), false);
  await clearSession();
  await login();
  assert.equal(await p.locator('#login-identifier').inputValue(), 'casey.demo@example.com');
  // Emulate autofill which updates the DOM without input/change events.
  await p.evaluate(() => {
    document.getElementById('login-identifier').value = 'casey.demo@example.com';
    document.getElementById('login-password').value = 'Password123!';
  });
  await submit();
  await clearSession();
  await login();
  await p.locator('.auth-check__text').click();
  assert.equal(await p.locator('#login-remember').isChecked(), false);
  await p.locator('#login-password').fill('Password123!');
  await submit();
  assert.equal(await p.evaluate(() => localStorage.getItem('nw.login.identifier')), null);
  assert.equal(await p.evaluate(() => sessionStorage.getItem('test.passwordManagerCall')), null);
  assert.equal(await p.evaluate(() => localStorage.getItem('nw.v1.token')), null);
  assert.ok(await p.evaluate(() => sessionStorage.getItem('nw.v1.token')));
  await p.goto(base + '/register');
  await p.locator('#register-phone').waitFor({ timeout: 30000 });
  assert.equal(await p.locator('#register-phone').getAttribute('autocomplete'), 'tel');
  assert.deepEqual(errors, []);
  console.log('PASS: failed login, remembered identifier, opt-out, no-event autofill, OTP page, mocked password manager');
} finally {
  await browser.close();
}
