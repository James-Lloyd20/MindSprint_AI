const fs = require('fs'); const path = require('path');
const { chromium } = require('playwright-core');
const APP = path.resolve(__dirname, '..', '..');
const base = process.env.BASE_URL || 'http://localhost:5144';
const devPw = email => fs.readFileSync(APP + '/App_Data/dev-accounts.txt', 'utf8').split('\n').map(l => l.trim().split(/\s+/)).find(p => p[0] === email)?.[1];
const demoPw = () => fs.readFileSync(APP + '/App_Data/demo-accounts-lop-mau.txt', 'utf8').match(/Mật khẩu chung:\s*(\S+)/)[1];
const pw = email => /mindsprint-demo\.invalid$/.test(email) ? demoPw() : devPw(email);
let browser;
async function open(viewport = { width: 1366, height: 860 }) {
  browser ??= await chromium.launch({ channel: 'chrome', headless: !process.env.HIEN, slowMo: process.env.HIEN ? 400 : 0 });
  const ctx = await browser.newContext({ viewport, locale: 'vi-VN', timezoneId: 'Asia/Ho_Chi_Minh' });
  const page = await ctx.newPage();
  page.errors = [];
  page.on('pageerror', e => page.errors.push(e.message));
  page.on('response', r => { if (r.status() >= 500) page.errors.push(r.status() + ' ' + r.url()); });
  page.on('dialog', d => d.dismiss());
  return page;
}
async function login(page, email, password = pw(email)) {
  await page.goto(base + '/Account/Login');
  if (email === 'demo@demo.local') {
    await Promise.all([page.waitForNavigation(), page.locator('form[action$="/Account/DemoLogin"]').first().evaluate(f => f.requestSubmit())]);
    return;
  }
  await page.fill('#Email', email); await page.fill('#Password', password);
  await Promise.all([page.waitForNavigation(), page.click('.auth-submit')]);
}
async function stamp(page, id) {
  const when = new Date().toLocaleString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh' });
  await page.evaluate(([id, when]) => {
    document.getElementById('tc-stamp')?.remove();
    const s = document.createElement('div'); s.id = 'tc-stamp';
    s.textContent = `${id} · ${when}`;
    s.style.cssText = 'position:fixed;right:8px;bottom:8px;z-index:99999;font:12px/1.4 monospace;background:rgba(0,0,0,.72);color:#fff;padding:3px 8px;border-radius:6px;pointer-events:none';
    document.body.appendChild(s);
  }, [id, when]);
}
async function shot(page, out, id, opts = {}) { await stamp(page, id); await page.screenshot({ path: path.join(out, id + '.png'), ...opts }); return id + '.png'; }
const close = async () => { await browser?.close(); browser = undefined; };
module.exports = { base, open, login, shot, stamp, close, pw };
