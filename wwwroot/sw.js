// FaceStone Enterprise PWA Service Worker
const APP_VERSION = '2026.12.17.1';
const CACHE_NAME = `facestone-pwa-v${APP_VERSION}`;
const BROADCAST_CHANNEL = 'facestone_pwa_updates';

const PRECACHE_ASSETS = [
  '/',
  '/index.html',
  '/manifest.json',
  '/css/chat-app.css',
  '/css/mobile-app.css',
  '/css/storage.css',
  '/css/finance.css',
  '/css/management.css',
  '/css/laboratory.css',
  '/css/qoc.css',
  '/css/production.css',
  '/css/control-monitoring.css',
  '/js/api.js',
  '/js/map.js',
  '/js/realtime.js',
  '/js/signalr.min.js',
  '/js/chat-state.js',
  '/js/chat-app.js',
  '/js/transportation.js',
  '/js/storage.js',
  '/js/storage-stores.js',
  '/js/laboratory.js',
  '/js/qoc.js',
  '/js/production.js',
  '/js/management.js',
  '/js/management-custody.js',
  '/js/finance.js',
  '/js/control-monitoring.js',
  '/js/attendance.js',
  '/js/coordination.js',
  '/js/it-admin.js',
  '/js/mobile-app.js',
  '/images/facestone-logo-transparent.png',
  '/assets/icon-192.png',
  '/assets/icon-512.png'
];

async function precacheShell(cacheMode = 'default') {
  const cache = await caches.open(CACHE_NAME);
  await Promise.allSettled(
    PRECACHE_ASSETS.map(async (assetUrl) => {
      try {
        const req = new Request(assetUrl, { cache: cacheMode });
        const res = await fetch(req);
        if (res && res.ok) {
          await cache.put(assetUrl, res.clone());
        }
      } catch (err) {
        // Ignore transient offline error per individual optional asset
      }
    })
  );
  return cache;
}

async function cleanupOldCaches() {
  const keys = await caches.keys();
  await Promise.all(
    keys
      .filter((key) => key.startsWith('facestone-pwa-') && key !== CACHE_NAME)
      .map((key) => caches.delete(key))
  );
}

function broadcastToClients(payload) {
  try {
    if (typeof BroadcastChannel !== 'undefined') {
      const ch = new BroadcastChannel(BROADCAST_CHANNEL);
      ch.postMessage(payload);
      ch.close();
    }
  } catch (e) {
    // Ignore BroadcastChannel errors
  }

  self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then((clients) => {
    clients.forEach((client) => {
      try {
        client.postMessage(payload);
      } catch (e) {
        // Ignore per-client postMessage error
      }
    });
  }).catch(() => {});
}

// Install Event - cache app shell & allow safe controlled activation
self.addEventListener('install', (event) => {
  event.waitUntil(
    precacheShell('reload').then(() => self.skipWaiting())
  );
});

// Activate Event - remove old caches and claim clients safely
self.addEventListener('activate', (event) => {
  event.waitUntil(
    cleanupOldCaches()
      .then(() => self.clients.claim())
      .then(() => {
        broadcastToClients({
          type: 'SW_ACTIVATED',
          version: APP_VERSION,
          cacheName: CACHE_NAME
        });
      })
  );
});

// Message Listener - supports explicit SKIP_WAITING, REFRESH_CACHES, GET_VERSION
self.addEventListener('message', (event) => {
  const data = event.data || {};
  if (data.type === 'SKIP_WAITING') {
    self.skipWaiting();
    return;
  }

  if (data.type === 'GET_SW_VERSION') {
    event.source?.postMessage({
      type: 'SW_VERSION',
      version: APP_VERSION,
      cacheName: CACHE_NAME
    });
    return;
  }

  if (data.type === 'REFRESH_CACHES') {
    event.waitUntil(
      (async () => {
        await precacheShell('reload');
        await cleanupOldCaches();
        const payload = {
          type: 'CACHES_REFRESHED',
          version: APP_VERSION,
          cacheName: CACHE_NAME,
          sourceClientTriggered: true
        };
        event.source?.postMessage(payload);
        broadcastToClients(payload);
      })()
    );
  }
});

// Fetch Event Handler - network-first for HTML/API/JS/CSS with offline fallback
self.addEventListener('fetch', (event) => {
  const request = event.request;
  if (request.method !== 'GET') return;

  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;

  // Always network-only for SignalR hubs and backend APIs (including /api/app/version)
  if (url.pathname.startsWith('/api/') || url.pathname.startsWith('/chatHub')) {
    event.respondWith(
      fetch(request, { cache: 'no-store' }).catch((err) => {
        return new Response(
          JSON.stringify({
            success: false,
            offline: true,
            message: 'أنت غير متصل بالإنترنت حالياً'
          }),
          {
            status: 503,
            headers: { 'Content-Type': 'application/json; charset=utf-8' }
          }
        );
      })
    );
    return;
  }

  // SPA navigation requests - network-first, offline fallback to cached shell
  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request, { cache: 'no-cache' })
        .then((res) => {
          if (res && res.ok) {
            const copy = res.clone();
            caches.open(CACHE_NAME).then((cache) => cache.put('/index.html', copy));
          }
          return res;
        })
        .catch(async () => {
          return (
            (await caches.match(request)) ||
            (await caches.match('/index.html')) ||
            (await caches.match('/'))
          );
        })
    );
    return;
  }

  // JS, CSS, manifest - network-first with cache fallback & path-based offline match
  const isCodeOrManifest =
    url.pathname.endsWith('.js') ||
    url.pathname.endsWith('.css') ||
    url.pathname === '/manifest.json' ||
    url.pathname === '/index.html';

  if (isCodeOrManifest) {
    event.respondWith(
      fetch(request, { cache: 'no-cache' })
        .then((res) => {
          if (res && res.ok) {
            const copy = res.clone();
            caches.open(CACHE_NAME).then((cache) => cache.put(url.pathname, copy));
          }
          return res;
        })
        .catch(async () => {
          return (
            (await caches.match(request, { ignoreSearch: true })) ||
            (await caches.match(url.pathname))
          );
        })
    );
    return;
  }

  // Images, fonts, icons - cache-first with network fallback & background update
  event.respondWith(
    caches.match(request).then((cached) => {
      if (cached) return cached;
      return fetch(request).then((res) => {
        if (res && res.ok && res.type === 'basic') {
          const copy = res.clone();
          caches.open(CACHE_NAME).then((cache) => cache.put(request, copy));
        }
        return res;
      });
    })
  );
});
