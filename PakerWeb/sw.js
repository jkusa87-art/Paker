// Paker Web – service worker: praca offline i aktualizacje.
// Zmień CACHE przy każdym wydaniu, żeby użytkownicy dostali powiadomienie o nowej wersji.
const CACHE = 'paker-web-0.1.11';
const FILES = [
  './', 'index.html', 'app.css', 'app.js', 'i18n.js', 'paker-ads.js', 'paker-theme.js', 'worker.js', 'manifest.webmanifest',
  'lib/7zz.es6.js', 'lib/7zz.wasm',
  'icons/paker.svg', 'icons/paker-badge.svg', 'icons/favicon-32.png', 'icons/icon-192.png', 'icons/icon-512.png',
  'icons/maskable-512.png', 'icons/apple-touch-icon.png', 'icons/paker-logo.png', 'icons/paker-anim.webp',
];

self.addEventListener('install', e => {
  e.waitUntil(caches.open(CACHE).then(c => c.addAll(FILES)));
});

self.addEventListener('activate', e => {
  e.waitUntil((async () => {
    for (const k of await caches.keys()) if (k !== CACHE && k.startsWith('paker-web-')) await caches.delete(k);
    await self.clients.claim();
  })());
});

self.addEventListener('message', e => { if (e.data === 'skipWaiting') self.skipWaiting(); });

self.addEventListener('fetch', e => {
  const req = e.request;
  if (req.method !== 'GET' || new URL(req.url).origin !== location.origin) return;
  if (/^\/banners?(\.json|\/)/.test(new URL(req.url).pathname)) return; // baner zawsze świeży
  e.respondWith((async () => {
    const cache = await caches.open(CACHE);
    const hit = await cache.match(req, { ignoreSearch: true });
    if (hit) return hit;
    try {
      const res = await fetch(req);
      if (res.ok) cache.put(req, res.clone());
      return res;
    } catch {
      if (req.mode === 'navigate') return cache.match('index.html');
      throw new Error('offline');
    }
  })());
});
