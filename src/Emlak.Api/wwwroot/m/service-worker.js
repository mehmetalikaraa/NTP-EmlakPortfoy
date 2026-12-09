'use strict';
// Yalnızca statik kabuğu önbelleğe alır. /api, /foto, /i ve diğer her şey ağdan gider; asla önbelleğe yazılmaz.
const SURUM = 'emlak-kabuk-v1';
const KABUK = ['./', 'index.html', 'app.js', 'style.css', 'manifest.webmanifest', 'ikon/icon.svg', 'ikon/icon-192.png', 'ikon/icon-512.png'];

self.addEventListener('install', (e) => {
  e.waitUntil(caches.open(SURUM).then((c) => c.addAll(KABUK)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', (e) => {
  e.waitUntil(caches.keys().then((anahtarlar) => Promise.all(anahtarlar.filter((k) => k !== SURUM).map((k) => caches.delete(k)))).then(() => self.clients.claim()));
});

self.addEventListener('fetch', (e) => {
  const r = e.request;
  if (r.method !== 'GET') return;
  const url = new URL(r.url);
  if (url.origin !== location.origin) return;
  const yol = url.pathname;
  const kabukta = yol === '/m/' || KABUK.some((k) => yol === '/m/' + k.replace(/^\.\//, ''));
  if (!kabukta) return; // API ve diğerleri: tarayıcının normal ağ akışı
  // Önce ağ (güncel kalsın), çevrimdışıysa kabuktan.
  e.respondWith(fetch(r).then((yanit) => {
    if (yanit.ok) { const kopya = yanit.clone(); caches.open(SURUM).then((c) => c.put(r, kopya)); }
    return yanit;
  }).catch(() => caches.match(r, { ignoreSearch: true }).then((c) => c || caches.match('/m/'))));
});
