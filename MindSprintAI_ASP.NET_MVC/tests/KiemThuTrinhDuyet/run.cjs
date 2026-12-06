const fs = require('fs'); const path = require('path');
const { open, close } = require('./lib.cjs');
const { cases, ctx } = require('./cases.cjs');
const out = path.join(__dirname, 'ket-qua'); const only = process.argv.slice(2); fs.mkdirSync(out, { recursive: true });
const ctxFile = path.join(out, 'ctx.json'); if (fs.existsSync(ctxFile) && only.length) Object.assign(ctx, JSON.parse(fs.readFileSync(ctxFile, 'utf8')));
const resFile = path.join(out, 'results.json'); const results = fs.existsSync(resFile) ? JSON.parse(fs.readFileSync(resFile, 'utf8')) : {};
(async () => {
  for (const c of cases) {
    if (only.length && !only.includes(c.id)) continue;
    const page = await open(); const t0 = Date.now(); let r;
    try { r = await c.run.call(c, page, out, open); }
    catch (e) { r = { pass: false, actual: 'LỖI KHI CHẠY: ' + e.message.split('\n')[0], img: await page.screenshot({ path: path.join(out, c.id + '-loi.png') }).then(() => c.id + '-loi.png').catch(() => null) }; }
    if (page.errors.length) r.pageErrors = page.errors.slice(0, 3);
    await page.context().close();
    results[c.id] = { ...r, when: new Date().toLocaleString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh' }), ms: Date.now() - t0 };
    console.log(`${c.id} ${r.pass === true ? 'ĐẠT ' : r.pass === false ? 'KHÔNG ĐẠT' : 'CHƯA'} ${r.actual}${r.pageErrors ? ' | lỗi trang: ' + r.pageErrors.join(' / ') : ''}`);
    fs.writeFileSync(resFile, JSON.stringify(results, null, 1)); fs.writeFileSync(ctxFile, JSON.stringify(ctx, null, 1));
  }
  await close();
})().catch(e => { console.error('LỖI', e); process.exitCode = 2; });
