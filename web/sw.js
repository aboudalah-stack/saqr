// Opens instantly from the copy saved on the phone.
// Pictures, sounds and scripts are served straight from the saved copy (no network check every time, which made games lag);
// each file is checked for a newer version at most once per session, in the background.
// Supabase and other outside requests are never touched.
const CACHE = 'saqr-web-v2';
const checked = new Set();
self.addEventListener('install', e => self.skipWaiting());
// Older versions kept a full copy of the page at every update check and filled the phone's storage: throw those away.
const junk = () => caches.open(CACHE).then(c => c.keys().then(rs => Promise.all(rs.filter(r => /^\?[uv]=\d{12,}$/.test(new URL(r.url).search)).map(r => c.delete(r)))));
self.addEventListener('activate', e => e.waitUntil(
  caches.keys().then(ks => Promise.all(ks.filter(k => k.startsWith('saqr-web-') && k !== CACHE).map(k => caches.delete(k)))).then(junk).catch(() => {}).then(() => self.clients.claim())));
self.addEventListener('fetch', e => {
  const u = new URL(e.request.url);
  if (e.request.method !== 'GET' || u.origin !== location.origin) return;
  if (/^\?u=\d+$/.test(u.search)) return; // the page asking "is there a newer version?": never saved (each answer is a whole page)
  if (e.request.headers.has('range')) return; // audio/video seeking: let the browser handle it
  // A failed download is tried again; if the saved copies can't be opened at all (full or broken storage), go straight to the network.
  const wait = ms => new Promise(r => setTimeout(r, ms));
  const busy = r => { if (r && (r.status === 429 || r.status >= 500)) throw new Error('busy'); return r; }; // the site is overloaded: ask again
  const net = () => fetch(e.request).then(busy).catch(() => wait(500).then(() => fetch(e.request)).then(busy)).catch(() => wait(1500).then(() => fetch(e.request.url, { cache: 'reload' })));
  e.respondWith((async () => {
    let c = null, hit = null;
    // one saved copy per page and per picture: ?v=<time> on the page and ?rt=1 on a picture asked for again are left out of the name
    const key = e.request.mode === 'navigate' || /[?&]rt=\d+$/.test(u.search) ? u.origin + u.pathname : e.request;
    try { c = await caches.open(CACHE); hit = await c.match(key); } catch (x) { c = null; }
    if (!c) return net();
    const keep = r => {
      if (r && r.ok && r.status === 200 && r.type === 'basic') c.put(key, r.clone()).catch(() => {});
      return r;
    };
    const update = () => fetch(e.request, { cache: 'no-cache' }).then(busy).then(keep);
    // the page itself: the newest version if the site answers within 3 seconds, else the saved copy
    if (hit && e.request.mode === 'navigate') {
      const fresh = update();
      e.waitUntil(fresh.catch(() => {}));
      return Promise.race([fresh.then(r => (r && r.ok ? r : hit)), wait(3000).then(() => hit)]).catch(() => hit);
    }
    if (hit) {
      if (!checked.has(u.href)) { checked.add(u.href); e.waitUntil(update().catch(() => {})); }
      return hit;
    }
    checked.add(u.href);
    return update().catch(() => net().then(keep));
  })());
});
