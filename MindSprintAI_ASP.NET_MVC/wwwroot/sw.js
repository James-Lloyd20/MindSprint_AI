const CACHE = 'mindsprint-static-v2';
const OFFLINE = '/offline.html';

self.addEventListener('install', event => {
    event.waitUntil(caches.open(CACHE).then(cache => cache.addAll([OFFLINE, '/img/app/icon-192.jpg', '/img/app/icon-512.jpg'])).then(() => self.skipWaiting()));
});

self.addEventListener('activate', event => {
    event.waitUntil(caches.keys().then(keys => Promise.all(keys.filter(k => k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim()));
});

self.addEventListener('fetch', event => {
    const request = event.request;
    if (request.method !== 'GET') return;
    const url = new URL(request.url);
    if (url.origin !== self.location.origin) return;
    if (request.mode === 'navigate') {
        event.respondWith(fetch(request).catch(() => caches.match(OFFLINE)));
        return;
    }
    if (/^\/(css|js|lib|img)\//.test(url.pathname)) {
        event.respondWith(caches.open(CACHE).then(async cache => {
            const hit = await cache.match(request);
            if (hit && url.searchParams.has('v')) return hit;
            const fresh = fetch(request).then(response => { if (response.ok) cache.put(request, response.clone()); return response; });
            if (!hit) return fresh;
            event.waitUntil(fresh.catch(() => { }));
            return hit;
        }));
    }
});
