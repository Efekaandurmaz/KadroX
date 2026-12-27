const CACHE_NAME = 'kadrox-cache-v31';
const STATIC_ASSETS = [
    '/app.css',
    '/pitch-drag.js',
    '/nav-gestures.js',
    '/push-client.js',
    '/card-3d.js',
    '/trophy-3d.js',
    '/images/logo.png',
    '/images/trophies/sampiyon.png',
    '/images/trophies/gol-krali.png',
    '/images/trophies/motm.png',
    '/manifest.json',
    '/icons/icon-192.png',
    '/icons/icon-512.png',
    '/offline.html'
];

self.addEventListener('install', (event) => {
    event.waitUntil(
        caches.open(CACHE_NAME)
            .then((cache) => cache.addAll(STATIC_ASSETS))
            .then(() => self.skipWaiting())
    );
});

self.addEventListener('activate', (event) => {
    event.waitUntil(
        caches.keys()
            .then((keys) => Promise.all(
                keys.filter((k) => k !== CACHE_NAME).map((k) => caches.delete(k))
            ))
            .then(() => self.clients.claim())
    );
});

self.addEventListener('fetch', (event) => {
    const request = event.request;
    if (request.method !== 'GET') return;

    const url = new URL(request.url);
    if (url.origin !== self.location.origin) return;

    // Never intercept Blazor Server SignalR/negotiate endpoints.
    if (url.pathname.startsWith('/_blazor') || url.pathname.startsWith('/_framework')) {
        return;
    }

    // Network-first for HTML page navigations with offline fallback.
    if (request.mode === 'navigate') {
        event.respondWith(
            fetch(request).catch(() => caches.match('/offline.html'))
        );
        return;
    }

    // Network-first with cache fallback so CSS/asset updates apply immediately.
    event.respondWith(
        fetch(request)
            .then((response) => {
                if (response && response.status === 200 && response.type === 'basic') {
                    const clone = response.clone();
                    caches.open(CACHE_NAME).then((cache) => cache.put(request, clone));
                }
                return response;
            })
            .catch(() => caches.match(request))
    );
});

self.addEventListener('push', (event) => {
    let data = {
        title: 'KadroX',
        body: 'Yeni bir bildirim var ⚽',
        url: '/',
        tag: 'kadrox-notify'
    };

    if (event.data) {
        try {
            const parsed = event.data.json();
            if (parsed && typeof parsed === 'object') {
                data.title = parsed.title || data.title;
                data.body = parsed.body || data.body;
                data.url = parsed.url || data.url;
                data.tag = parsed.tag || data.tag;
            }
        } catch (e) {
            try {
                data.body = event.data.text() || data.body;
            } catch (_) { }
        }
    }

    const options = {
        body: data.body,
        icon: '/icons/icon-192.png',
        badge: '/icons/icon-192.png',
        vibrate: [140, 60, 140],
        tag: data.tag,
        renotify: true,
        data: { url: data.url }
    };

    event.waitUntil(self.registration.showNotification(data.title, options));
});

self.addEventListener('notificationclick', (event) => {
    event.notification.close();
    const targetPath = (event.notification.data && event.notification.data.url) ? event.notification.data.url : '/';
    const targetUrl = new URL(targetPath, self.location.origin).href;

    event.waitUntil(
        clients.matchAll({ type: 'window', includeUncontrolled: true }).then((windowClients) => {
            for (const client of windowClients) {
                if (client.url.startsWith(self.location.origin) && 'focus' in client) {
                    if ('navigate' in client) {
                        return client.navigate(targetUrl).then((c) => (c ? c.focus() : client.focus()));
                    }
                    return client.focus();
                }
            }
            if (clients.openWindow) {
                return clients.openWindow(targetUrl);
            }
        })
    );
});
