(() => {
    const user = document.currentScript?.dataset.user;
    if (!user) return;
    const key = `mindsprint-offline-cards-${user}`;
    const read = () => { try { return JSON.parse(localStorage.getItem(key)) ?? []; } catch { return []; } };
    const write = list => { try { list.length ? localStorage.setItem(key, JSON.stringify(list)) : localStorage.removeItem(key); } catch { } };
    const token = () => document.querySelector('input[name="__RequestVerificationToken"]')?.value;

    const say = text => {
        let box = document.getElementById('offline-cards-toast');
        if (!box) {
            box = document.createElement('p'); box.id = 'offline-cards-toast'; box.className = 'offline-toast'; box.setAttribute('role', 'status');
            document.body.append(box);
        }
        box.textContent = text; box.hidden = false;
        clearTimeout(box.timer); box.timer = setTimeout(() => { box.hidden = true; }, 8000);
    };

    let busy = false;
    const sendAll = async () => {
        let sent = 0, last = null;
        const dropped = [];
        for (let list = read(); list.length; list = read()) {
            const item = list[0], tok = token();
            if (!tok) break;
            const form = new FormData();
            for (const [k, v] of Object.entries(item.fields)) form.set(k, v ?? '');
            form.set('__RequestVerificationToken', tok);
            let res;
            try { res = await fetch(item.url, { method: 'POST', body: form, headers: { Accept: 'application/json' } }); } catch { break; }
            const json = res.headers.get('content-type')?.includes('json') ? await res.json().catch(() => null) : null;
            if (res.status >= 500 || (res.ok && !json)) break;
            if (res.ok) { sent++; last = { result: json, fields: item.fields }; }
            else dropped.push(json?.error || 'Không lưu được đánh giá.');
            write(read().slice(1));
        }
        return { sent, dropped, last, pending: read().length };
    };

    const flush = async () => {
        if (busy || !navigator.onLine || !read().length) return;
        busy = true;
        try {
            const report = navigator.locks ? await navigator.locks.request(key, sendAll) : await sendAll();
            const parts = [];
            if (report.sent) parts.push(`Đã gửi ${report.sent} đánh giá thẻ ôn lúc mất mạng.`);
            if (report.dropped.length) parts.push(`${report.dropped.length} đánh giá không lưu được: ${report.dropped[0]}`);
            if (parts.length) say(parts.join(' '));
            window.dispatchEvent(new CustomEvent('mindsprint-offline-cards', { detail: report }));
        } finally { busy = false; }
    };

    window.MindSprintOfflineCards = {
        pending: () => read().length,
        enqueue: (url, fields) => { write([...read(), { url, fields }]); window.dispatchEvent(new CustomEvent('mindsprint-offline-cards', { detail: { pending: read().length } })); },
        flush
    };
    window.addEventListener('online', flush);
    document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'visible') flush(); });
    flush();
})();
