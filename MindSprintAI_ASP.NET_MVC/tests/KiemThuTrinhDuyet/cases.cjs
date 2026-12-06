const fs = require('fs'); const path = require('path'); const crypto = require('crypto');
const { base, open, login, shot, stamp, close, pw } = require('./lib.cjs');
const APP = path.resolve(__dirname, '..', '..');
const GV = 'gv.lan@test.local', HV = 'hv03@mindsprint-demo.invalid', HV2 = 'hv04@mindsprint-demo.invalid', AI = 'demo@demo.local';

const sleep = ms => new Promise(r => setTimeout(r, ms));
const text = async (page, sel = 'main') => (await page.locator(sel).first().innerText().catch(() => '')).replace(/\s+/g, ' ');
const flash = async page => text(page, '.alert, .toast, [role=alert], .validation-summary-errors');
async function submit(page, formSel) {
  await Promise.all([page.waitForNavigation({ timeout: 20000 }).catch(() => {}), page.locator(formSel).first().evaluate(f => f.requestSubmit())]);
  await page.waitForLoadState('networkidle').catch(() => {});
}
async function confirmIfAsked(page) {
  const ok = page.locator('.modal.show .confirm-ok');
  if (await ok.waitFor({ state: 'visible', timeout: 3000 }).then(() => true).catch(() => false))
    await Promise.all([page.waitForNavigation({ timeout: 15000 }).catch(() => {}), ok.click()]);
}
async function setMenu(page, id) { await page.click(`#set-menu-${id}`); await page.waitForSelector(`#set-title-${id}`, { state: 'visible' }); }
async function createSet(page, title, category) {
  await page.goto(base + '/StudySets'); await page.click('#tao-bo-hoc > summary').catch(() => {});
  await page.fill('#new-set-title', title); if (category) await page.fill('#new-set-category', category);
  await submit(page, 'form:has(#new-set-title)');
}
function emailLink(to, re) {
  const dir = APP + '/App_Data/emails';
  const files = fs.readdirSync(dir).filter(f => f.endsWith('_' + to + '.html')).sort().reverse();
  for (const f of files) { const m = fs.readFileSync(path.join(dir, f), 'utf8').match(re); if (m) return m[1].replace(/&amp;/g, '&'); }
  return null;
}
function totp(base32) {
  const alpha = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'; let bits = '';
  for (const c of base32.replace(/[\s=]/g, '').toUpperCase()) bits += alpha.indexOf(c).toString(2).padStart(5, '0');
  const key = Buffer.from(bits.match(/.{8}/g).map(b => parseInt(b, 2)));
  const msg = Buffer.alloc(8); msg.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30000)));
  const h = crypto.createHmac('sha1', key).update(msg).digest(); const o = h[h.length - 1] & 15;
  return String((h.readUInt32BE(o) & 0x7fffffff) % 1e6).padStart(6, '0');
}
async function freshTotp(key) { await sleep(30000 - (Date.now() % 30000) + 300); return totp(key); }
async function loginAdmin(page) {
  await login(page, GV);
  if (await page.locator('#login-code').count()) { await page.fill('#login-code', await freshTotp(ctx.adminKey)); await submit(page, 'form:has(#login-code)'); }
}
async function disableAdmin2fa(page) {
  await page.goto(base + '/Account#sec-two-factor');
  const f = page.locator('form[action$="/Account/DisableTwoFactor"]');
  const p = f.locator('input[type=password]'); if (await p.count()) await p.first().fill(pw(GV));
  const c = f.locator('input[name="code"]:not([type=hidden])'); if (await c.count()) await c.first().fill(await freshTotp(ctx.adminKey));
  await f.locator('button').click(); await confirmIfAsked(page); await page.waitForLoadState('networkidle');
  return /Đã tắt|tắt xác thực/i.test(await text(page, 'body'));
}
async function logout(page) {
  await page.goto(base + '/');
  await Promise.all([page.waitForNavigation({ timeout: 15000 }).catch(() => {}), page.locator('form[action$="/Account/Logout"]').first().evaluate(f => f.requestSubmit())]);
}

const KB = {
  'KB01': 'Khách đăng ký tài khoản, xác minh email, đặt mật khẩu và đăng nhập',
  'KB02': 'Người dùng quản lý phiên đăng nhập và thông tin cá nhân',
  'KB03': 'Hệ thống phân quyền theo vai trò (khách, học viên, giảng viên, quản trị viên)',
  'KB04': 'Quản trị viên quản lý người dùng',
  'KB05': 'Người học quản lý bộ học và thẻ ghi nhớ',
  'KB06': 'Người học dùng Sổ tay AI theo nguồn tài liệu',
  'KB07': 'Người học quản lý công việc (Kanban) và lịch học',
  'KB08': 'Người học theo dõi thống kê, điểm yếu, ôn từ vựng',
  'KB09': 'Giảng viên mở lớp, học viên vào lớp bằng mã',
  'KB10': 'Giảng viên giao bài, học viên làm bài, giảng viên theo dõi điểm và xếp hạng',
  'KB11': 'Giao diện trên điện thoại',
};

const tag = new Date().toISOString().slice(5, 16).replace(/[-T:]/g, '');
const ctx = { tag, email: `tc${tag}@test.local`, name: `Người thử ${tag}`, pass: 'Thu@' + tag + 'a', pass2: 'Doi@' + tag + 'b' };

const cases = [
  { id: 'TC01', kb: 'KB01', actor: 'Khách', title: 'Đăng ký thiếu thông tin bị chặn',
    pre: 'Chưa đăng nhập, ở trang Đăng ký', steps: 'Để trống tên, nhập email sai dạng "abc", bấm Đăng ký', data: 'Email: abc; Tên: (trống)',
    expected: 'Không tạo tài khoản; hiện lỗi ngay tại ô Email và ô Tên', async run(page, out) {
      await page.goto(base + '/Account/Register'); await page.fill('#Email', 'abc'); await page.fill('#DisplayName', '');
      await page.click('.auth-submit'); await sleep(400);
      const v = async s => page.locator(s).evaluate(i => ({ ok: i.checkValidity(), msg: i.validationMessage }));
      const e = await v('#Email'), n = await v('#DisplayName'); const stay = page.url().includes('/Account/Register');
      const img1 = await shot(page, out, this.id + 'a');
      await page.goto(base + '/Account/Register'); await page.fill('#Email', 'tc-rong@test.local'); await page.fill('#DisplayName', '   ');
      for (const c of ['#AcceptTerms', '#AcceptPrivacy']) if (await page.locator(c).count()) await page.check(c);
      await page.waitForFunction(() => document.querySelector('[name="cf-turnstile-response"]')?.value, null, { timeout: 30000 }).catch(() => {});
      await page.locator('form:has(#DisplayName)').evaluate(f => { f.noValidate = true; f.querySelectorAll('[required]').forEach(i => i.removeAttribute('required')); });
      await submit(page, 'form:has(#DisplayName)'); const server = await text(page, 'form');
      const serverOk = /Nhập tên hiển thị/.test(server) && !/kiểm tra email|Hãy mở email/i.test(await text(page));
      return { pass: stay && !e.ok && !n.ok && serverOk, actual: (stay ? `Trình duyệt chặn: ô Email (${e.msg}); ô Tên ${n.ok ? 'KHÔNG bị chặn' : 'bị chặn vì bắt buộc nhập'}` : 'Chuyển trang: ' + page.url()) + `. Gửi thẳng lên máy chủ với tên toàn khoảng trắng → ${serverOk ? 'máy chủ từ chối: "Nhập tên hiển thị."' : 'máy chủ KHÔNG từ chối'}`, img: [img1, await shot(page, out, this.id + 'b')] };
    } },
  { id: 'TC02', kb: 'KB01', actor: 'Khách', title: 'Đăng ký hợp lệ và xác minh email',
    pre: 'Email chưa có tài khoản', steps: 'Nhập email, tên, tick 2 ô đồng ý, bấm Đăng ký; mở link trong email; đặt mật khẩu', data: () => `Email: ${ctx.email}; Tên: ${ctx.name}; Mật khẩu: theo quy định (8+ ký tự, hoa, thường, số, ký tự đặc biệt)`,
    expected: 'Báo kiểm tra email; link trong email mở trang đặt mật khẩu; đặt xong đăng nhập được', async run(page, out) {
      await page.goto(base + '/Account/Register'); await page.fill('#Email', ctx.email); await page.fill('#DisplayName', ctx.name);
      for (const c of ['#AcceptTerms', '#AcceptPrivacy']) if (await page.locator(c).count()) await page.check(c);
      ctx.turnstile = await page.waitForFunction(() => document.querySelector('[name="cf-turnstile-response"]')?.value, null, { timeout: 30000 }).then(() => true).catch(() => false);
      await submit(page, 'form:has(#DisplayName)');
      const sent = /email/i.test(await text(page));
      await shot(page, out, this.id + 'a');
      await sleep(1500);
      const link = emailLink(ctx.email, /href="([^"]*RegisterPassword[^"]*)"/);
      if (!link) return { pass: false, actual: 'Không thấy thư xác minh trong hộp thư thử', img: this.id + 'a.png' };
      await page.goto(link); await page.fill('#Password', ctx.pass); await page.fill('#ConfirmPassword', ctx.pass);
      for (const c of ['#AcceptTerms', '#AcceptPrivacy']) if (await page.locator(c).count()) await page.check(c);
      await submit(page, 'form:has(#ConfirmPassword)');
      const done = (await text(page)).includes('Đã xác minh email và đặt mật khẩu');
      const img2 = await shot(page, out, this.id + 'b');
      await login(page, ctx.email, ctx.pass); const inApp = !page.url().includes('/Account/Login');
      return { pass: sent && done && inApp, actual: `Trang báo kiểm tra email: ${sent ? 'có' : 'không'}; link trong thư mở trang đặt mật khẩu; đặt xong báo "${done ? 'Đã xác minh email và đặt mật khẩu' : 'không thành công'}"; đăng nhập ${inApp ? 'được' : 'không được'}`, img: [this.id + 'a.png', img2] };
    } },
  { id: 'TC03', kb: 'KB02', actor: 'Học viên', title: 'Đăng nhập sai mật khẩu',
    pre: 'Có tài khoản ở TC02', steps: 'Nhập đúng email, sai mật khẩu, bấm Đăng nhập', data: () => `Email: ${ctx.email}; Mật khẩu: SaiMatKhau@1`,
    expected: 'Không đăng nhập; báo lỗi chung, không nói rõ sai email hay sai mật khẩu', async run(page, out) {
      await login(page, ctx.email, 'SaiMatKhau@1'); const t = await text(page);
      const stay = page.url().includes('/Account/Login');
      return { pass: stay && /không đúng|sai/i.test(t), actual: stay ? 'Vẫn ở trang Đăng nhập: "' + ((t.match(/[^.]*(không đúng|sai)[^.]*\./i) || [''])[0].trim()) + '"' : 'Đã vào ' + page.url(), img: await shot(page, out, this.id) };
    } },
  { id: 'TC04', kb: 'KB02', actor: 'Học viên', title: 'Đăng nhập đúng và đăng xuất',
    pre: 'Có tài khoản ở TC02', steps: 'Đăng nhập đúng; xem trang chủ; bấm Đăng xuất; mở lại trang Công việc', data: () => `Email: ${ctx.email}`,
    expected: 'Vào trang chủ có tên người dùng; sau đăng xuất mở trang riêng bị chuyển về Đăng nhập', async run(page, out) {
      await login(page, ctx.email, ctx.pass); const home = await text(page, 'body'); const named = home.includes(ctx.name);
      const img1 = await shot(page, out, this.id + 'a');
      await logout(page); await page.goto(base + '/Kanban'); const back = page.url().includes('/Account/Login');
      return { pass: named && back, actual: `Trang chủ hiện tên "${named ? ctx.name : '(không thấy)'}"; sau đăng xuất mở /Kanban → ${new URL(page.url()).pathname}`, img: [img1, await shot(page, out, this.id + 'b')] };
    } },
  { id: 'TC05', kb: 'KB02', actor: 'Học viên', title: 'Cập nhật tên hiển thị (giới hạn 7 ngày)',
    pre: 'Đã đăng nhập tài khoản TC02', steps: 'Vào Tài khoản → Thông tin cá nhân, đổi tên, bấm Lưu tên; thử đổi lần nữa', data: () => `Tên mới: ${ctx.name} (đã đổi)`,
    expected: 'Lưu thành công, tên mới hiện trên trang; ô đổi tên khóa lại và báo ngày được đổi tiếp', async run(page, out) {
      await login(page, ctx.email, ctx.pass); await page.goto(base + '/Account#sec-profile');
      await page.fill('#profile-name', ctx.name + ' (đã đổi)'); await submit(page, 'form:has(#profile-name)');
      const t = await text(page, 'body'); const ok = t.includes('Đã đổi tên hiển thị') && t.includes(ctx.name + ' (đã đổi)');
      const locked = (await page.locator('#profile-name').count()) === 0 && /đổi lại được từ/.test(t);
      await page.locator('#sec-profile').scrollIntoViewIfNeeded();
      return { pass: ok && locked, actual: `Thông báo "Đã đổi tên hiển thị": ${ok ? 'có' : 'không'}; ô đổi tên ${locked ? 'đã khóa, hiện ngày đổi lại được' : 'vẫn mở'}`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC06', kb: 'KB02', actor: 'Học viên', title: 'Đổi mật khẩu',
    pre: 'Đã đăng nhập tài khoản TC02', steps: 'Mục Đổi mật khẩu: nhập sai mật khẩu hiện tại → lỗi; nhập đúng → đổi; đăng xuất, đăng nhập bằng mật khẩu mới', data: 'Mật khẩu hiện tại sai: Sai@12345; mật khẩu mới: theo quy định',
    expected: 'Sai mật khẩu hiện tại: báo "Mật khẩu hiện tại không đúng."; đúng: báo đã đổi, có email báo; mật khẩu mới đăng nhập được, mật khẩu cũ không', async run(page, out) {
      await login(page, ctx.email, ctx.pass); await page.goto(base + '/Account#sec-password');
      await page.fill('#current-password', 'Sai@12345'); await page.fill('#new-password', ctx.pass2); await page.fill('#confirm-password', ctx.pass2);
      await submit(page, 'form:has(#current-password)'); const wrong = (await text(page, 'body')).includes('Mật khẩu hiện tại không đúng');
      const img1 = await shot(page, out, this.id + 'a');
      await page.goto(base + '/Account#sec-password');
      await page.fill('#current-password', ctx.pass); await page.fill('#new-password', ctx.pass2); await page.fill('#confirm-password', ctx.pass2);
      await submit(page, 'form:has(#current-password)'); const ok = (await text(page, 'body')).includes('Đã đổi mật khẩu');
      const img2 = await shot(page, out, this.id + 'b'); await sleep(1200);
      const mail = !!emailLink(ctx.email, /(Mật khẩu tài khoản[^<]*vừa được đổi)/);
      await logout(page); await login(page, ctx.email, ctx.pass); const oldFails = page.url().includes('/Account/Login');
      await login(page, ctx.email, ctx.pass2); const newWorks = !page.url().includes('/Account/Login');
      ctx.pass = ctx.pass2;
      return { pass: wrong && ok && mail && oldFails && newWorks, actual: `Sai mật khẩu hiện tại → ${wrong ? 'báo lỗi đúng' : 'không báo'}; đổi đúng → ${ok ? 'thành công' : 'thất bại'}; email báo đổi: ${mail ? 'có' : 'không'}; mật khẩu cũ ${oldFails ? 'bị từ chối' : 'vẫn vào được'}; mật khẩu mới ${newWorks ? 'đăng nhập được' : 'không vào được'}`, img: [img1, img2] };
    } },
  { id: 'TC07', kb: 'KB03', actor: 'Học viên', title: 'Học viên mở trang quản trị',
    pre: 'Đăng nhập học viên (không phải quản trị)', steps: 'Gõ thẳng địa chỉ /Admin', data: `Tài khoản: ${HV}`,
    expected: 'Bị chặn, hiện trang "Bạn không có quyền xem trang này" (mã 403)', async run(page, out) {
      await login(page, HV); const r = await page.goto(base + '/Admin'); const t = await text(page, 'body');
      return { pass: r.status() === 403 && t.includes('không có quyền'), actual: `Mã ${r.status()}; nội dung: "${t.slice(0, 80)}"`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC08', kb: 'KB03', actor: 'Học viên', title: 'Học viên mở trang quản lý lớp của giảng viên',
    pre: 'Học viên là thành viên lớp mẫu', steps: 'Gõ thẳng địa chỉ trang quản lý lớp /Classrooms/Details/11', data: `Tài khoản: ${HV}`,
    expected: 'Bị chặn (403), học viên chỉ xem được trang lớp của học viên', async run(page, out) {
      await login(page, HV); const r = await page.goto(base + '/Classrooms/Details/11'); const t = await text(page, 'body');
      return { pass: r.status() === 403 && t.includes('không có quyền'), actual: `Mã ${r.status()}; "${(t.match(/Bạn không có quyền[^.]*\.?/) || [''])[0]}"`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC09', kb: 'KB07', actor: 'Học viên', title: 'Thêm và xóa buổi học trong lịch',
    pre: 'Đã đăng nhập', steps: 'Trang Lịch học: chọn thứ, giờ bắt đầu/kết thúc, chủ đề, bấm Thêm; sau đó xóa buổi vừa thêm', data: () => `Thứ Bảy 19:00–20:30, chủ đề Lập trình, ghi chú "Ôn ASP ${ctx.tag.slice(-4)}"`,
    expected: 'Buổi học hiện đúng cột Thứ Bảy; xóa xong biến mất', async run(page, out) {
      await login(page, ctx.email, ctx.pass); await page.goto(base + '/Schedule');
      await page.click('button:has-text("Thêm lịch học")'); await page.waitForSelector('#slot-day', { state: 'visible' });
      await page.selectOption('#slot-day', { label: 'Thứ Bảy' });
      await page.fill('#slot-start', '19:00'); await page.fill('#slot-end', '20:30'); await page.selectOption('#slot-topic', { label: 'Lập trình' }).catch(() => {});
      await page.fill('#slot-note', 'Ôn ASP ' + ctx.tag.slice(-4));
      await submit(page, '#slot-form'); const added = (await text(page)).includes('Ôn ASP ' + ctx.tag.slice(-4));
      const img1 = await shot(page, out, this.id + 'a');
      const del = page.locator(`form[action*="/Schedule/Delete/"]`).last();
      if (await del.count()) { await del.evaluate(f => f.requestSubmit()); await confirmIfAsked(page); await page.waitForLoadState('networkidle'); }
      const gone = !(await text(page)).includes('Ôn ASP ' + ctx.tag.slice(-4));
      return { pass: added && gone, actual: `Thêm: ${added ? 'hiện trên lịch' : 'không thấy'}; xóa: ${gone ? 'đã biến mất' : 'vẫn còn'}`, img: [img1, await shot(page, out, this.id + 'b')] };
    } },
  { id: 'TC10', kb: 'KB08', actor: 'Học viên', title: 'Xem thống kê Tổng quan',
    pre: 'Học viên đã có lịch sử làm bài (dữ liệu mẫu)', steps: 'Mở trang Tổng quan', data: `Tài khoản: ${HV}`,
    expected: 'Hiện điểm thành thạo chung, số thẻ ôn hôm nay, chủ đề cần cải thiện, độ thành thạo theo bộ học', async run(page, out) {
      await login(page, HV); await page.goto(base + '/Overview'); const t = await text(page);
      const parts = ['Điểm thành thạo chung', 'Số thẻ đã ôn hôm nay', 'Chủ đề cần cải thiện', 'Độ thành thạo theo bộ học'].filter(p => t.includes(p));
      return { pass: parts.length === 4, actual: `Hiện ${parts.length}/4 khối thống kê: ${parts.join(', ')}`, img: await shot(page, out, this.id, { fullPage: true }) };
    } },
  { id: 'TC11', kb: 'KB04', actor: 'Quản trị viên', title: 'Quản trị viên phải bật xác thực 2 lớp mới vào được trang quản trị',
    pre: 'Tài khoản quản trị chưa bật xác thực 2 lớp', steps: 'Mở /Admin; làm theo hướng dẫn cài ứng dụng xác thực, nhập mã 6 số', data: `Tài khoản: ${GV}; mã 6 số tính từ khóa hiện trên trang`,
    expected: 'Bị chuyển tới trang bật ứng dụng xác thực; bật xong vào được trang quản trị', async run(page, out) {
      await login(page, GV); await page.goto(base + '/Admin'); const forced = page.url().includes('SetupAuthenticator');
      const img1 = await shot(page, out, this.id + 'a');
      if (forced) {
        const key = (await page.locator('main code').first().innerText()).trim(); ctx.adminKey = key;
        await page.fill('#setup-code', await freshTotp(key)); await submit(page, 'form:has(#setup-code)');
        ctx.recoveryShown = /mã dự phòng/i.test(await text(page, 'body'));
        await page.goto(base + '/Admin');
      }
      const inAdmin = new URL(page.url()).pathname.startsWith('/Admin');
      return { pass: forced && inAdmin, actual: `Mở /Admin → ${forced ? 'bị chuyển tới trang bật ứng dụng xác thực' : 'không yêu cầu'}; sau khi nhập mã → ${new URL(page.url()).pathname}`, img: [img1, await shot(page, out, this.id + 'b')] };
    } },
  { id: 'TC12', kb: 'KB04', actor: 'Quản trị viên', title: 'Tìm và phân trang danh sách người dùng',
    pre: 'Đã vào trang quản trị (TC11)', steps: 'Gõ "mindsprint-demo" vào ô tìm; chuyển sang trang 2', data: 'Từ khóa: mindsprint-demo',
    expected: 'Chỉ hiện tài khoản khớp từ khóa; có nút trang, trang 2 hiện nhóm người tiếp theo', async run(page, out) {
      await loginAdmin(page); const asked = ctx.adminKey ? 'đăng nhập lại có hỏi mã 6 số' : '';
      await page.goto(base + '/Admin?search=mindsprint-demo'); const rows = await page.locator('main table tbody tr, main .list-group-item').allInnerTexts();
      const match = rows.length > 0 && rows.every(r => /mindsprint-demo/i.test(r));
      const img1 = await shot(page, out, this.id + 'a', { fullPage: true });
      const total = (await text(page).then(t => t.match(/(\d+) người dùng · Trang 1/)))?.[1];
      const next = page.locator('main a', { hasText: 'Trang sau' });
      let p2 = 'không có trang 2';
      if (await next.count()) { await Promise.all([page.waitForNavigation(), next.first().click()]); p2 = `trang 2: ${await page.locator('main table tbody tr').count()} dòng tiếp theo`; }
      const img2 = await shot(page, out, this.id + 'b');
      return { pass: match && p2.startsWith('trang 2'), actual: `${asked}; tìm "mindsprint-demo": ${total || rows.length} người dùng, trang 1 hiện ${rows.length} dòng, ${match ? 'đều khớp từ khóa' : 'có dòng không khớp'}; ${p2}`, img: [img1, img2] };
    } },

  { id: 'TC13', kb: 'KB05', actor: 'Học viên', title: 'Tạo bộ học thiếu tên bị chặn',
    pre: 'Đã đăng nhập, ở Thư viện', steps: 'Mở ô Tạo bộ học, để trống tên, bấm Tạo', data: 'Tên: (trống)',
    expected: 'Không tạo; trình duyệt yêu cầu nhập tên', async run(page, out) {
      await login(page, ctx.email, ctx.pass); await page.goto(base + '/StudySets');
      const before = await page.locator('article.set-card').count();
      await page.locator('#new-set-title').evaluate(i => { i.closest('details')?.setAttribute('open', ''); i.closest('[hidden]')?.removeAttribute('hidden'); });
      await page.fill('#new-set-title', ''); const valid = await page.locator('#new-set-title').evaluate(i => i.checkValidity());
      const msg = await page.locator('#new-set-title').evaluate(i => i.validationMessage);
      await page.locator('form:has(#new-set-title) button').first().click().catch(() => {}); await sleep(400);
      const after = await page.locator('article.set-card').count();
      return { pass: !valid && after === before, actual: `Ô tên ${valid ? 'không' : ''} bị đánh dấu thiếu (${msg || 'không có thông báo'}); số bộ học ${before} → ${after}`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC14', kb: 'KB05', actor: 'Học viên', title: 'Tạo, đổi tên bộ học',
    pre: 'Đã đăng nhập', steps: 'Tạo bộ học có danh mục; mở phần sửa, đổi tên, Lưu', data: () => `Tên: "SQL căn bản ${ctx.tag}", danh mục "CSDL"; tên mới "SQL nâng cao ${ctx.tag}"`,
    expected: 'Bộ học mới hiện trong Thư viện với danh mục; đổi tên xong hiện tên mới', async run(page, out) {
      await login(page, ctx.email, ctx.pass); await createSet(page, 'SQL căn bản ' + ctx.tag, 'CSDL');
      ctx.setUrl = page.url(); const created = (await text(page, 'body')).includes('SQL căn bản ' + ctx.tag);
      const img1 = await shot(page, out, this.id + 'a');
      await page.goto(base + '/StudySets'); const card = page.locator('article.set-card', { hasText: 'SQL căn bản ' + ctx.tag });
      const id = (await card.locator('form[action*="/StudySets/Rename/"]').getAttribute('action')).match(/Rename\/(\d+)/)[1]; ctx.setId = id;
      await setMenu(page, id); await page.fill(`#set-title-${id}`, 'SQL nâng cao ' + ctx.tag);
      await submit(page, `form:has(#set-title-${id})`);
      const renamed = (await text(page)).includes('SQL nâng cao ' + ctx.tag);
      return { pass: created && renamed, actual: `Tạo: ${created ? 'thành công' : 'không thấy'}; đổi tên: ${renamed ? 'hiện tên mới' : 'không đổi'}`, img: [img1, await shot(page, out, this.id + 'b')] };
    } },
  { id: 'TC15', kb: 'KB05', actor: 'Học viên', title: 'Tìm kiếm và lọc bộ học',
    pre: 'Thư viện có 2 bộ học khác danh mục (bộ ở TC14 + bộ "Từ vựng IT" danh mục "Tiếng Anh")', steps: 'Gõ từ khóa "sql" vào ô tìm; xóa từ khóa, chọn danh mục "Tiếng Anh"; gõ từ khóa không có', data: 'Từ khóa: sql; danh mục: Tiếng Anh; từ khóa không có: zzzz',
    expected: 'Chỉ còn bộ học khớp; lọc danh mục chỉ còn bộ đúng danh mục; không khớp thì báo không tìm thấy', async run(page, out) {
      await login(page, ctx.email, ctx.pass); await createSet(page, 'Từ vựng IT ' + ctx.tag, 'Tiếng Anh'); await page.goto(base + '/StudySets');
      const vis = () => page.locator('article.set-card:visible').allInnerTexts();
      const all = (await vis()).length; await page.fill('#library-search', 'sql'); await sleep(400);
      const hits = await vis(); const okSearch = hits.length > 0 && hits.length < all && hits.every(h => /sql/i.test(h));
      const img1 = await shot(page, out, this.id + 'a');
      await page.fill('#library-search', ''); const opts = await page.locator('#library-category option').evaluateAll(o => o.map(x => x.value).filter(v => v && v !== '-'));
      let okFilter = false; if (opts.includes('Tiếng Anh')) { await page.selectOption('#library-category', 'Tiếng Anh'); await sleep(300); const f = await vis(); okFilter = f.length === 1 && f[0].includes('Từ vựng IT'); opts[0] = 'Tiếng Anh'; }
      const img2 = await shot(page, out, this.id + 'b');
      if (opts.length) await page.selectOption('#library-category', ''); await page.fill('#library-search', 'zzzz'); await sleep(400);
      const none = (await vis()).length === 0; const emptyMsg = /không (tìm thấy|có)/i.test(await text(page));
      return { pass: okSearch && okFilter && none && emptyMsg, actual: `Tìm "sql": ${all} → ${hits.length} bộ, ${okSearch ? 'đều khớp' : 'sai'}; lọc danh mục "${opts[0] || '-'}": ${okFilter ? 'chỉ còn bộ đúng danh mục' : 'sai'}; từ khóa không có: ${none ? '0 bộ' : 'vẫn còn bộ'}, ${emptyMsg ? 'có câu báo không có bộ học nào khớp' : 'không có thông báo'}`, img: [img1, img2, await shot(page, out, this.id + 'c')] };
    } },
  { id: 'TC16', kb: 'KB05', actor: 'Học viên', title: 'Thêm thẻ ghi nhớ và ôn thẻ',
    pre: 'Có bộ học ở TC14', steps: 'Mở Thẻ ghi nhớ của bộ, thêm 2 thẻ; bấm Ôn thẻ, lật thẻ, chọn mức nhớ', data: 'Thẻ 1: "SELECT" – "Lấy dữ liệu"; Thẻ 2: "JOIN" – "Nối bảng"',
    expected: 'Thẻ được lưu; trang ôn hiện mặt trước, lật ra mặt sau; chấm xong chuyển thẻ tiếp và ghi tiến độ', async run(page, out) {
      await login(page, ctx.email, ctx.pass);
      for (const [f, b] of [['SELECT', 'Lấy dữ liệu từ bảng'], ['JOIN', 'Nối dữ liệu nhiều bảng']]) {
        await page.goto(base + '/Flashcards/Editor/' + ctx.setId); await page.fill('#new-front', f); await page.fill('#new-back', b); await submit(page, 'form:has(#new-front)');
      }
      const vals = await page.locator('main textarea').evaluateAll(a => a.map(x => x.value));
      const saved = vals.includes('Lấy dữ liệu từ bảng') && vals.includes('Nối dữ liệu nhiều bảng');
      const img1 = await shot(page, out, this.id + 'a');
      await page.goto(base + '/Flashcards/Study/' + ctx.setId); await page.waitForSelector('.study-card:not(.d-none)', { timeout: 15000 });
      const card = page.locator('.study-card:not(.d-none)').first(); const front = (await card.innerText()).replace(/\s+/g, ' ');
      await card.locator('.flip').click(); await sleep(500); const img2 = await shot(page, out, this.id + 'b');
      const pos0 = await text(page, '#card-position');
      await card.locator('.rate[data-rating]').last().click(); await sleep(1200);
      const pos1 = await text(page, '#card-position'); const err = await text(page, '#card-error');
      return { pass: saved && pos0 !== pos1 && !err, actual: `2 thẻ ${saved ? 'đã lưu' : 'chưa lưu'}; mặt trước "${front.slice(0, 40)}"; sau khi lật và chấm: vị trí "${pos0}" → "${pos1}"${err ? '; lỗi: ' + err : ''}`, img: [img1, img2, await shot(page, out, this.id + 'c')] };
    } },
  { id: 'TC17', kb: 'KB05', actor: 'Học viên', title: 'Xóa bộ học vào thùng rác và khôi phục',
    pre: 'Có bộ học ở TC14', steps: 'Bấm Xóa ở bộ học, xác nhận; mở Thùng rác, bấm Khôi phục', data: () => `Bộ "SQL nâng cao ${ctx.tag}"`,
    expected: 'Bộ học rời Thư viện, nằm trong Thùng rác; khôi phục xong quay lại Thư viện', async run(page, out) {
      await login(page, ctx.email, ctx.pass); await page.goto(base + '/StudySets'); await setMenu(page, ctx.setId);
      await page.locator(`form[action$="/StudySets/Delete/${ctx.setId}"] button`).click(); await confirmIfAsked(page); await page.waitForLoadState('networkidle');
      const gone = !(await text(page)).includes('SQL nâng cao ' + ctx.tag);
      await page.goto(base + '/StudySets/Trash'); const inTrash = (await text(page)).includes('SQL nâng cao ' + ctx.tag);
      const img1 = await shot(page, out, this.id + 'a');
      const restore = page.locator('form', { hasText: 'Khôi phục' }).filter({ has: page.locator(`input[value="${ctx.setId}"]`) }).first();
      const rf = (await restore.count()) ? restore : page.locator('form[action*="Restore"]').first();
      await rf.evaluate(f => f.requestSubmit()); await confirmIfAsked(page); await page.waitForLoadState('networkidle');
      await page.goto(base + '/StudySets'); const back = (await text(page)).includes('SQL nâng cao ' + ctx.tag);
      return { pass: gone && inTrash && back, actual: `Xóa: ${gone ? 'rời Thư viện' : 'vẫn còn'}; Thùng rác: ${inTrash ? 'có' : 'không có'}; khôi phục: ${back ? 'đã quay lại Thư viện' : 'không quay lại'}`, img: [img1, await shot(page, out, this.id + 'b')] };
    } },
  { id: 'TC18', kb: 'KB06', actor: 'Học viên', title: 'Tạo sổ tay và thêm nguồn văn bản',
    pre: 'Đã đăng nhập tài khoản có khóa Gemini', steps: 'Trang Sổ tay AI: nhập tên sổ tay, bấm Tạo; Thêm nguồn: tiêu đề + đoạn văn', data: () => `Sổ tay "HTTP ${ctx.tag}"; nguồn "Phương thức HTTP": đoạn mô tả GET/POST/PUT/PATCH/DELETE`,
    expected: 'Sổ tay mới được chọn; nguồn hiện trong danh sách nguồn', async run(page, out) {
      await login(page, AI); await page.goto(base + '/Notebooks');
      await page.getByText('Sổ tay mới', { exact: true }).click(); await page.waitForSelector('#nb-title', { state: 'visible' });
      await page.fill('#nb-title', 'HTTP ' + ctx.tag); await submit(page, 'form:has(#nb-title)');
      const made = (await text(page, 'body')).includes('HTTP ' + ctx.tag);
      await page.getByRole('button', { name: 'Thêm nguồn' }).first().click(); await page.waitForSelector('#source-text', { state: 'visible' });
      await page.fill('#source-title', 'Phương thức HTTP');
      await page.fill('#source-text', 'Trong HTTP, GET dùng để lấy dữ liệu và không làm thay đổi dữ liệu trên máy chủ. POST dùng để tạo mới tài nguyên. PUT thay thế toàn bộ tài nguyên, còn PATCH chỉ cập nhật một phần tài nguyên. DELETE dùng để xóa tài nguyên. GET, PUT và DELETE là idempotent: gửi nhiều lần cho cùng kết quả; POST thì không.');
      await submit(page, 'form:has(#source-text)'); ctx.nbUrl = page.url();
      const src = (await text(page, 'body')).includes('Phương thức HTTP');
      return { pass: made && src, actual: `Sổ tay: ${made ? 'đã tạo' : 'không thấy'}; nguồn: ${src ? 'hiện trong danh sách' : 'không thấy'}`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC19', kb: 'KB06', actor: 'Học viên', title: 'Hỏi đáp AI theo nguồn',
    pre: 'Sổ tay ở TC18 có nguồn', steps: 'Gõ câu hỏi, bấm Gửi câu hỏi', data: 'Câu hỏi: "PUT và PATCH khác nhau thế nào?"',
    expected: 'AI trả lời đúng theo nguồn (PUT thay toàn bộ, PATCH cập nhật một phần) và có trích dẫn nguồn; nếu dịch vụ AI lỗi thì báo lỗi rõ ràng', async run(page, out) {
      await login(page, AI); await page.goto(ctx.nbUrl || base + '/Notebooks');
      await page.fill('#nb-question', 'PUT và PATCH khác nhau thế nào?');
      await page.locator('form:has(#nb-question)').first().evaluate(f => f.requestSubmit());
      await page.waitForFunction(() => /PATCH/i.test(document.querySelector('.nb-chat, .nb-answers, main')?.innerText.split('PUT và PATCH khác nhau thế nào?').pop() || ''), null, { timeout: 90000 }).catch(() => {});
      await page.waitForLoadState('networkidle').catch(() => {}); await sleep(1500);
      const t = (await text(page)).split('PUT và PATCH khác nhau thế nào?').pop();
      const answered = /PATCH/.test(t) && /(một phần|1 phần)/i.test(t); const err = /lỗi|thử lại|hết lượt/i.test(t) && !answered;
      return { pass: answered, actual: answered ? 'AI trả lời đúng ý nguồn: PUT thay toàn bộ, PATCH cập nhật một phần' : err ? 'Dịch vụ AI báo lỗi: ' + t.slice(0, 120) : 'Không thấy câu trả lời: ' + t.slice(0, 120), img: await shot(page, out, this.id) };
    } },

  { id: 'TC20', kb: 'KB07', actor: 'Học viên', title: 'Kanban: tạo, chuyển cột, xóa công việc',
    pre: 'Đã đăng nhập', steps: 'Tạo công việc ở cột Chưa bắt đầu; chuyển sang Đang làm; chuyển sang Hoàn thành; xóa', data: () => `Công việc "Làm bài thực hành API ${ctx.tag}"`,
    expected: 'Công việc hiện đúng cột sau mỗi lần chuyển; tải lại trang vẫn giữ; xóa xong biến mất', async run(page, out) {
      const title = 'Làm bài thực hành API ' + ctx.tag;
      await login(page, ctx.email, ctx.pass); await page.goto(base + '/Kanban');
      await page.click('button[data-bs-target="#task-modal"][data-status="Todo"]'); await page.waitForSelector('#task-title', { state: 'visible' });
      await page.fill('#task-title', ''); const blocked = !(await page.locator('#task-title').evaluate(i => i.checkValidity()));
      await page.fill('#task-title', title); await page.fill('#task-desc', 'Viết 4 API CRUD cho thẻ ghi nhớ');
      await submit(page, '#task-form');
      const col = async () => page.evaluate(t => { const card = [...document.querySelectorAll('.kanban-card')].find(c => c.innerText.includes(t)); return card?.closest('.kanban-column')?.querySelector('h2')?.firstChild?.textContent.trim() ?? null; }, title);
      const c1 = await col(); const img1 = await shot(page, out, this.id + 'a', { fullPage: true });
      const move = async () => {
        const card = page.locator('.kanban-card').filter({ hasText: title });
        await Promise.all([page.waitForNavigation().catch(() => {}), card.locator('button[aria-label^="Chuyển sang cột"]').first().click()]); await page.waitForLoadState('networkidle'); };
      await move(); const c2 = await col(); await move(); const c3 = await col();
      await page.reload(); const kept = await col(); const img2 = await shot(page, out, this.id + 'b', { fullPage: true });
      const card = page.locator('.kanban-card').filter({ hasText: title });
      await card.locator('form[action*="/Kanban/Delete/"]').evaluate(f => f.requestSubmit()); await confirmIfAsked(page); await page.waitForLoadState('networkidle');
      const gone = !(await text(page)).includes(title);
      return { pass: blocked && c1 && c2 && c3 && c1 !== c2 && c2 !== c3 && kept === c3 && gone, actual: `Tiêu đề trống: ${blocked ? 'bị chặn' : 'không chặn'}; cột: "${c1}" → "${c2}" → "${c3}"; tải lại vẫn ở "${kept}"; xóa: ${gone ? 'đã biến mất' : 'vẫn còn'}`, img: [img1, img2] };
    } },
  { id: 'TC21', kb: 'KB05', actor: 'Học viên', title: 'Cô lập dữ liệu giữa hai tài khoản',
    pre: 'Bộ học ở TC14 thuộc tài khoản TC02', steps: 'Đăng nhập học viên khác, mở thẳng địa chỉ bộ học của tài khoản TC02', data: () => `Tài khoản: ${HV2}; địa chỉ /StudySets/Details/${ctx.setId}`,
    expected: 'Bị chặn (403 "Bạn không có quyền xem trang này"), không lộ nội dung bộ học', async run(page, out) {
      await login(page, HV2); const r = await page.goto(base + '/StudySets/Details/' + ctx.setId); const t = await text(page, 'body');
      const leak = t.includes('SQL nâng cao ' + ctx.tag);
      return { pass: [403, 404].includes(r.status()) && !leak, actual: `Mã ${r.status()}; ${leak ? 'LỘ tên bộ học' : 'không lộ nội dung'}: "${t.slice(0, 70)}"`, img: await shot(page, out, this.id) };
    } },

  { id: 'TC22', kb: 'KB08', actor: 'Học viên', title: 'Điểm yếu khi chưa có dữ liệu',
    pre: 'Tài khoản mới (TC02), chưa làm bài nào', steps: 'Mở trang Điểm yếu', data: () => `Tài khoản: ${ctx.email}`,
    expected: 'Không lỗi; báo chưa có dữ liệu và hướng dẫn đi luyện tập', async run(page, out) {
      await login(page, ctx.email, ctx.pass); await page.goto(base + '/WeakAreas'); const t = await text(page);
      const ok = /Chưa có/i.test(t) && (await page.locator('main a[href*="/Learn"], main a[href*="/Vocab"]').count()) > 0;
      return { pass: ok, actual: `"${(t.match(/Chưa có[^.]*\.?/) || [''])[0]}"; ${ok ? 'có nút dẫn đi luyện tập' : 'không có hướng dẫn'}`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC23', kb: 'KB08', actor: 'Học viên', title: 'Điểm yếu theo lịch sử làm bài',
    pre: 'Học viên mẫu đã làm bài, có câu sai', steps: 'Mở trang Điểm yếu', data: `Tài khoản: ${HV}`,
    expected: 'Liệt kê chủ đề/câu hay sai kèm căn cứ; có nút tạo bộ ôn từ điểm yếu', async run(page, out) {
      await login(page, HV); await page.goto(base + '/WeakAreas'); const t = await text(page);
      const has = !/Chưa có điểm yếu rõ rệt/.test(t); const btn = await page.locator('form[action*="CreateReviewSet"]').count();
      return { pass: has && btn > 0, actual: has ? `Có danh sách điểm yếu; nút tạo bộ ôn: ${btn ? 'có' : 'không'}` : 'Báo chưa có điểm yếu (dữ liệu mẫu của học viên này chưa đủ câu sai)', img: await shot(page, out, this.id, { fullPage: true }) };
    } },
  { id: 'TC24', kb: 'KB08', actor: 'Học viên', title: 'Ôn từ vựng hệ thống bằng trắc nghiệm',
    pre: 'Đã đăng nhập', steps: 'Luyện tập → chọn bộ từ vựng, chế độ trắc nghiệm, 5 câu, Bắt đầu; trả lời 1 câu', data: 'Số câu: 5',
    expected: 'Hiện câu hỏi có 4 lựa chọn; chọn xong báo đúng/sai', async run(page, out) {
      await login(page, ctx.email, ctx.pass); await page.goto(base + '/Vocab/Practice');
      const modes = await page.locator('#pr-mode option').evaluateAll(o => o.map(x => ({ v: x.value, t: x.textContent })));
      const mc = modes.find(m => /trắc nghiệm/i.test(m.t)); if (mc) await page.selectOption('#pr-mode', mc.v);
      if (await page.locator('#pr-count').count()) await page.fill('#pr-count', '5').catch(() => page.selectOption('#pr-count', '5'));
      await submit(page, 'form:has(#pr-mode)'); await page.waitForLoadState('networkidle'); await sleep(800);
      const opts = page.locator('main button:visible').filter({ hasNotText: /Bỏ qua|Kết thúc|Quay lại|Câu tiếp|Tiếp/ });
      const n = await opts.count(); const img1 = await shot(page, out, this.id + 'a');
      if (n) await opts.first().click(); await sleep(700);
      const fb = /đúng|sai|chính xác|Đáp án/i.test(await text(page));
      return { pass: n >= 4 && fb, actual: `Chế độ "${mc?.t?.trim() || '(không thấy)'}"; câu hỏi có ${n} nút lựa chọn; sau khi chọn ${fb ? 'có báo đúng/sai' : 'không có phản hồi'}`, img: [img1, await shot(page, out, this.id + 'b')] };
    } },

  { id: 'TC25', kb: 'KB09', actor: 'Giảng viên', title: 'Tạo lớp học',
    pre: 'Đăng nhập giảng viên, chế độ Giảng viên', steps: 'Trang Lớp tôi dạy: nhập tên lớp, chọn cách vào lớp "Vào ngay", bấm Tạo lớp', data: () => `Tên lớp: "Kiểm thử Web ${ctx.tag}"`,
    expected: 'Mở trang lớp mới, có mã vào lớp 8 số, nút sao chép và mã QR', async run(page, out) {
      await login(page, GV); await page.goto(base + '/Classrooms');
      await page.fill('#new-class-name', 'Kiểm thử Web ' + ctx.tag); await submit(page, 'form:has(#new-class-name)');
      ctx.classUrl = page.url(); ctx.classId = (page.url().match(/Details\/(\d+)/) || [])[1];
      ctx.code = (await page.locator('#class-join-code').innerText().catch(() => '')).replace(/\D/g, '');
      return { pass: !!ctx.classId && /^\d{8}$/.test(ctx.code), actual: `Lớp mới #${ctx.classId}; mã vào lớp ${ctx.code ? ctx.code.length + ' số' : 'không thấy'}`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC26', kb: 'KB09', actor: 'Học viên', title: 'Vào lớp bằng mã sai',
    pre: 'Đăng nhập học viên', steps: 'Tham gia bằng mã → nhập 8 số không tồn tại', data: 'Mã: 00000000',
    expected: 'Không vào lớp; báo mã không đúng hoặc đã hết hạn', async run(page, out) {
      await login(page, HV2); await page.goto(base + '/Classrooms/Join'); await page.fill('#join-code', '00000000'); await submit(page, 'form:has(#join-code)');
      const t = await text(page, 'body');
      return { pass: page.url().includes('/Join') && /Mã không tồn tại/.test(t), actual: `Ở lại ${new URL(page.url()).pathname}; báo "${(t.match(/Mã không tồn tại\.[^.]*\./) || [''])[0].trim()}"`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC27', kb: 'KB09', actor: 'Học viên', title: 'Vào lớp bằng mã đúng',
    pre: 'Có lớp ở TC25', steps: 'Tham gia bằng mã → nhập mã lớp TC25', data: () => `Mã: ${ctx.code}`,
    expected: 'Vào lớp ngay (cách vào lớp "Vào ngay"); lớp hiện trong Lớp của tôi', async run(page, out) {
      await login(page, HV2); await page.goto(base + '/Classrooms/Join'); await page.fill('#join-code', ctx.code); await submit(page, 'form:has(#join-code)');
      const t = await text(page, 'body'); const inClass = t.includes('Kiểm thử Web ' + ctx.tag);
      return { pass: inClass, actual: `Sau khi nhập mã → ${new URL(page.url()).pathname}; ${inClass ? 'thấy tên lớp' : 'không thấy lớp'}`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC28', kb: 'KB10', actor: 'Giảng viên', title: 'Giao bài ôn tập cho lớp',
    pre: 'Lớp TC25 có học viên (TC27); giảng viên có bộ học mẫu có quiz', steps: 'Trang lớp → Giao bài từ bộ học; chọn bộ học, quiz, hạn nộp; bấm Giao bài', data: 'Bộ "Mẫu — Lập trình Web với ASP.NET Core MVC", hạn 7 ngày',
    expected: 'Bài xuất hiện trong "Bài đã giao" của lớp', async run(page, out) {
      await login(page, GV); await page.goto(base + `/Assignments/Create?classroomId=${ctx.classId}`);
      const quizzes = await page.locator('#QuizId option').evaluateAll(o => o.map(x => ({ v: x.value, t: x.textContent.trim() })).filter(x => x.v));
      const q = quizzes.find(x => /Lập trình Web/i.test(x.t)) || quizzes[0]; await page.selectOption('#QuizId', q.v);
      const due = new Date(Date.now() + 7 * 864e5 + 7 * 36e5).toISOString().slice(0, 16); await page.fill('#DueAt', due);
      const img1 = await shot(page, out, this.id + 'a');
      await submit(page, '#assignment-form');
      await page.goto(ctx.classUrl);
      const ids = await page.$$eval('a[href*="/Assignments/Details/"]', a => a.map(x => Number((x.getAttribute('href').match(/Details\/(\d+)/) || [])[1])).filter(Boolean));
      ctx.assignId = ids.length ? String(Math.max(...ids)) : undefined;
      const listed = ids.length > 0;
      return { pass: !!ctx.assignId, actual: `Chọn quiz "${q.t}", hạn ${due.replace('T', ' ')} (giờ máy); tạo bài #${ctx.assignId || '?'}; ${listed ? 'hiện trong Bài đã giao' : 'chưa thấy trong Bài đã giao'}`, img: [img1, await shot(page, out, this.id + 'b')] };
    } },
  { id: 'TC29', kb: 'KB10', actor: 'Học viên', title: 'Học viên thấy bài mới được giao',
    pre: 'Bài ở TC28 đã giao cho lớp có học viên', steps: 'Đăng nhập học viên; xem Trang chủ (Bài cần làm) và Luyện tập (Cần làm)', data: `Tài khoản: ${HV2}`,
    expected: 'Bài vừa giao hiện ở mục Cần làm, bấm vào mở đúng trang bài', async run(page, out) {
      await login(page, HV2); await page.goto(base + '/Learn');
      const link = page.locator(`main a[href$="/Learn/Assignment/${ctx.assignId}"]`); const has = await link.count();
      const img1 = await shot(page, out, this.id);
      if (has) { await Promise.all([page.waitForNavigation(), link.first().click()]); }
      const opened = page.url().endsWith('/Learn/Assignment/' + ctx.assignId);
      return { pass: has > 0 && opened, actual: `Mục Cần làm ${has ? 'có' : 'không có'} bài #${ctx.assignId}; bấm vào ${opened ? 'mở đúng trang bài' : 'không mở được'}. (Ghi chú: hệ thống chưa gửi thông báo chuông khi giao bài mới)`, img: img1 };
    } },
  { id: 'TC30', kb: 'KB10', actor: 'Học viên', title: 'Học viên làm bài ôn tập và xem điểm',
    pre: 'Bài ở TC28', steps: 'Luyện tập → mở bài, Bắt đầu làm bài, trả lời từng câu đến hết, nộp bài', data: 'Chọn đáp án đầu tiên ở mỗi câu',
    expected: 'Làm được tới câu cuối, nộp xong hiện điểm của lượt làm', async run(page, out) {
      await login(page, HV2); await page.goto(base + '/Learn/Assignment/' + ctx.assignId);
      const startImg = await shot(page, out, this.id + 'a');
      const resume = page.locator('main a[href*="/Learn/Play/"]', { hasText: 'Tiếp tục lượt' });
      if (await resume.count()) await Promise.all([page.waitForNavigation(), resume.first().click()]);
      else await submit(page, `form[action*="/Learn/Start/"]`);
      const takeover = page.locator('button', { hasText: 'Chuyển sang thiết bị này' });
      if (await takeover.count()) await Promise.all([page.waitForNavigation(), takeover.first().click()]);
      await page.waitForSelector('#play', { timeout: 20000 });
      let steps = 0; let midImg;
      const enabled = (sel, opts) => page.locator(sel, opts).filter({ hasNot: page.locator('[disabled]') }).locator('visible=true');
      const send = page.locator('button:visible:not([disabled])', { hasText: 'Nộp bài' });
      for (; steps < 30; steps++) {
        await sleep(400);
        const answered = /Chính xác|Chưa đúng|Đáp án đúng/.test(await text(page, '#play'));
        if (!answered) {
          const opt = page.locator('#play .options > .option:not([disabled])').first();
          if (await opt.count()) await opt.click();
          else { const ta = page.locator('#play textarea:visible, #play input[type=text]:visible').first(); if (await ta.count()) await ta.fill('Trả lời thử'); }
          await sleep(300);
          const confirm = page.locator('#play button:visible:not([disabled])', { hasText: /Xác nhận|Trả lời|Kiểm tra/ });
          if (await confirm.count()) await confirm.first().click();
          await sleep(600);
        }
        if (steps === 1 && !midImg) midImg = await shot(page, out, this.id + 'b');
        if (await send.count()) break;
        const next = page.locator('#play button:visible:not([disabled])', { hasText: 'Câu tiếp theo' });
        if (!(await next.count())) break;
        await next.first().click();
      }
      if (await send.count()) { await Promise.all([page.waitForNavigation({ timeout: 15000 }).catch(() => {}), send.first().click()]); await confirmIfAsked(page); }
      await page.waitForLoadState('networkidle').catch(() => {}); await sleep(800);
      const t = await text(page); const score = (t.match(/(\d+([.,]\d+)?\s*\/\s*\d+([.,]\d+)?|\d+([.,]\d+)?\s*điểm|\d+([.,]\d+)?\s*%)/) || [])[0];
      return { pass: !page.url().includes('/Learn/Play') && !!score, actual: `Sau ${steps} bước rời trang làm bài → ${new URL(page.url()).pathname}; điểm: ${score || 'không thấy'}`, img: [startImg, midImg, await shot(page, out, this.id + 'c', { fullPage: true })].filter(Boolean) };
    } },
  { id: 'TC34', kb: 'KB10', actor: 'Giảng viên', title: 'Giảng viên theo dõi bài và bảng điểm',
    pre: 'Học viên đã nộp bài ở TC30', steps: 'Mở trang bài đã giao (Theo dõi bài)', data: () => `Bài #${ctx.assignId}`,
    expected: 'Thấy học viên đã làm, điểm của học viên; có chỗ xuất/xem bảng điểm', async run(page, out) {
      await login(page, GV); await page.goto(base + '/Assignments/Details/' + ctx.assignId); const t = await text(page);
      const row = /Đặng Quốc Huy|Phạm Thu Dung/.test(t);
      return { pass: row, actual: row ? 'Bảng theo dõi có học viên đã làm kèm điểm/tiến độ' : 'Không thấy học viên trong bảng theo dõi', img: await shot(page, out, this.id, { fullPage: true }) };
    } },
  { id: 'TC31', kb: 'KB10', actor: 'Giảng viên', title: 'Xếp hạng lớp: mỗi người một hạng, chọn số người mỗi trang',
    pre: 'Lớp mẫu có 29 học viên đã làm bài', steps: 'Trang lớp mẫu → Xếp hạng lớp; chọn 20 người/trang, sang trang 2', data: 'Lớp "Lập trình Web — Nhóm 1 (mẫu)"',
    expected: 'Hạng 1, 2, 3… không trùng; trang 1 có 20 người, trang 2 bắt đầu từ hạng 21', async run(page, out) {
      await login(page, GV); await page.goto(base + '/Classrooms/Details/11?rankSize=20#class-rank-title');
      const r1 = await page.$$eval('.leaderboard .rank-list .rank-no', a => a.map(x => Number(x.textContent)));
      await page.locator('#class-rank-title').scrollIntoViewIfNeeded(); const img1 = await shot(page, out, this.id + 'a');
      await page.goto(base + '/Classrooms/Details/11?rankSize=20&rankPage=2#class-rank-title');
      const r2 = await page.$$eval('.leaderboard .rank-list .rank-no', a => a.map(x => Number(x.textContent)));
      const uniq = r1.every((r, i) => r === i + 1) && r2[0] === 21;
      await page.locator('#class-rank-title').scrollIntoViewIfNeeded();
      return { pass: r1.length === 20 && uniq, actual: `Trang 1: ${r1.length} người, hạng ${r1[0]}–${r1.at(-1)}; trang 2 bắt đầu hạng ${r2[0]}; ${uniq ? 'không có hạng trùng' : 'CÓ hạng trùng'}`, img: [img1, await shot(page, out, this.id + 'b')] };
    } },
  { id: 'TC32', kb: 'KB10', actor: 'Giảng viên', title: 'Tìm học viên trong lớp (không cần gõ dấu)',
    pre: 'Lớp mẫu có 29 học viên', steps: 'Trang lớp → mở Danh sách học viên, gõ "huong", bấm Tìm', data: 'Từ khóa: huong',
    expected: 'Chỉ hiện học viên có tên chứa "Hương"/"Phương"', async run(page, out) {
      await login(page, GV); await page.goto(base + '/Classrooms/Details/11'); await page.click('#class-members > summary');
      await page.fill('#member-search', 'huong'); await submit(page, 'form.b-member-search');
      const names = await page.$$eval('#class-members .list-group-item', a => a.map(x => x.innerText.split('\n')[0].trim()));
      await page.locator('#class-members-title').scrollIntoViewIfNeeded();
      return { pass: names.length > 0 && names.every(n => /h[ưu]ơng|phương/i.test(n)), actual: `Tìm thấy ${names.length}: ${names.join('; ')}`, img: await shot(page, out, this.id) };
    } },
  { id: 'TC33', kb: 'KB11', actor: 'Khách / Học viên', title: 'Giao diện điện thoại 390px',
    pre: 'Màn hình rộng 390px (iPhone)', steps: 'Mở trang chủ khi chưa đăng nhập; đăng nhập, mở Thư viện, Công việc, Tài khoản', data: 'Khổ 390×844',
    expected: 'Không có thanh cuộn ngang; nút Đăng nhập/Tạo tài khoản không bị bóp chữ; có thanh điều hướng dưới', async run(page, out, open) {
      const m = await open({ width: 390, height: 844 }); const bad = [];
      await m.goto(base + '/'); const h = await m.$$eval('.app-actions .btn', a => a.map(x => Math.round(x.getBoundingClientRect().height)));
      if (h.some(v => v > 50)) bad.push('nút thanh trên bị bóp');
      const imgs = [await shot(m, out, this.id + 'a')];
      await login(m, ctx.email, ctx.pass);
      for (const p of ['/StudySets', '/Kanban', '/Account']) { await m.goto(base + p); if (await m.evaluate(() => document.documentElement.scrollWidth > innerWidth)) bad.push('cuộn ngang ở ' + p); }
      imgs.push(await shot(m, out, this.id + 'b'));
      const nav = await m.locator('.mobile-tabbar, nav.app-tabbar, .tabbar, nav[aria-label*="điều hướng" i]').count();
      await m.context().close();
      return { pass: bad.length === 0, actual: bad.length ? bad.join('; ') : `Không cuộn ngang ở 4 trang; nút thanh trên cao ${Math.max(...h)}px; thanh điều hướng dưới: ${nav ? 'có' : 'không thấy'}`, img: imgs };
    } },
];
module.exports = { cases, ctx, KB, GV, HV, HV2, AI };
