// Opens instantly from the copy saved on the phone, then fetches the newest version in the background.
// A new version shows on the next open. Supabase and other outside requests are never touched.
const CACHE = 'saqr-web-v1';
self.addEventListener('install', e => self.skipWaiting());
self.addEventListener('activate', e => e.waitUntil(
  caches.keys().then(ks => Promise.all(ks.filter(k => k.startsWith('saqr-web-') && k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim())));
self.addEventListener('fetch', e => {
  const u = new URL(e.request.url);
  if (e.request.method !== 'GET' || u.origin !== location.origin) return;
  if (e.request.headers.has('range')) return; // audio/video seeking: let the browser handle it
  e.respondWith(caches.open(CACHE).then(async c => {
    const hit = await c.match(e.request);
    const net = fetch(u.href, { cache: 'no-cache', credentials: 'same-origin' }).then(r => {
      if (r && r.ok && r.status === 200 && r.type === 'basic') c.put(e.request, r.clone());
      return r;
    }).catch(() => hit || Response.error());
    if (hit) { e.waitUntil(net); return hit; }
    return net;
  }));
});
