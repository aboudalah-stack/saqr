// Opens instantly from the copy saved on the phone.
// Pictures, sounds and scripts are served straight from the saved copy (no network check every time, which made games lag);
// each file is checked for a newer version at most once per session, in the background.
// Supabase and other outside requests are never touched.
const CACHE = 'saqr-web-v2';
const checked = new Set();
self.addEventListener('install', e => self.skipWaiting());
self.addEventListener('activate', e => e.waitUntil(
  caches.keys().then(ks => Promise.all(ks.filter(k => k.startsWith('saqr-web-') && k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim())));
self.addEventListener('fetch', e => {
  const u = new URL(e.request.url);
  if (e.request.method !== 'GET' || u.origin !== location.origin) return;
  if (e.request.headers.has('range')) return; // audio/video seeking: let the browser handle it
  e.respondWith(caches.open(CACHE).then(async c => {
    const hit = await c.match(e.request);
    const update = () => fetch(e.request, { cache: 'no-cache' }).then(r => {
      if (r && r.ok && r.status === 200 && r.type === 'basic') c.put(e.request, r.clone());
      return r;
    });
    if (hit) {
      if (!checked.has(u.href)) { checked.add(u.href); e.waitUntil(update().catch(() => {})); }
      return hit;
    }
    checked.add(u.href);
    return update().catch(() => fetch(e.request));
  }));
});
