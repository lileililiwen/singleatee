// SoloEats service worker: precache the static shell; API calls always hit the network.
const CACHE = 'soloates-shell-v2';
const SHELL = [
  '/', '/home', '/shell.css', '/layout.js', '/icons.js', '/toast.js', '/validate.js',
  '/settings.html', '/import.html', '/fridge.html', '/planner.html', '/dashboard.html',
  '/manifest.webmanifest', '/icons/icon.svg',
];

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE)
      .then((cache) => Promise.allSettled(SHELL.map((url) => cache.add(url))))
      .then(() => self.skipWaiting())
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k))))
      .then(() => self.clients.claim())
  );
});

self.addEventListener('fetch', (event) => {
  const url = new URL(event.request.url);
  if (event.request.method !== 'GET' || url.pathname.startsWith('/api/') || url.pathname.startsWith('/hangfire')) {
    return; // network only
  }
  // Cache-first for the static shell, falling back to network.
  event.respondWith(
    caches.match(event.request).then(
      (cached) =>
        cached ??
        fetch(event.request).then((response) => {
          if (response.ok && url.origin === location.origin) {
            const copy = response.clone();
            caches.open(CACHE).then((cache) => cache.put(event.request, copy));
          }
          return response;
        })
    )
  );
});
