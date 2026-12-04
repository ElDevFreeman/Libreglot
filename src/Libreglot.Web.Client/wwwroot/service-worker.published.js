// Offline support for the published web app. See https://aka.ms/blazor-offline-considerations
//  - Installing caches only what the app needs to start (the "shell": framework, code, styles), so the first visit
//    is quick. Once it runs, the course files, sounds and pictures are cached in the background and as they're used.
//  - Assets are cached by content hash, so an update downloads only the files that changed.
//  - Calls to the API (another origin) always go to the network.

self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall()));
self.addEventListener('activate', event => event.waitUntil(onActivate()));
self.addEventListener('fetch', event => {
    const response = onFetch(event);
    if (response) event.respondWith(response);
});

const shellCacheName = `libreglot-shell-${self.assetsManifest.version}`;
const assetCacheName = 'libreglot-assets';
const shellInclude = [/\.dll$/, /\.pdb$/, /\.wasm/, /\.html$/, /\.js$/, /\.css$/, /\.webmanifest$/, /\.dat$/, /\.blat$/, /\.svg$/, /appsettings.*\.json$/, /\.json$/];
// The settings (address of the API) may be edited after publishing: always fresh, cached only for offline use.
const settings = /^appsettings.*\.json$/;
// _routes.json, _redirects and _headers are Cloudflare Pages settings, not served as files.
const shellExclude = [/^service-worker\.js$/, settings, /^content\//, /^_content\/Libreglot\.Shared\/(audio|img)\//, /^_(routes\.json|redirects|headers)$/];
const backgroundInclude = [/^content\//];

const base = new URL('./', self.location).href;
const assets = new Map(self.assetsManifest.assets.map(a => [new URL(a.url, base).href, a]));
const isShell = a => shellInclude.some(p => p.test(a.url)) && !shellExclude.some(p => p.test(a.url));

// Cached copies are keyed by hash: a new version of a file is a new entry.
const keyOf = asset => new URL(asset.url, base).href + (asset.url.includes('?') ? '&' : '?') + 'sw-hash=' + encodeURIComponent(asset.hash);

async function onInstall() {
    // Take over right away, so a broken older version doesn't keep serving the pages.
    self.skipWaiting();
    const cache = await caches.open(shellCacheName);
    await cache.addAll([...assets.values()].filter(isShell)
        .map(a => new Request(a.url, { integrity: a.hash, cache: 'no-cache' })));
    // The settings may have been edited after publishing, so they're cached without checking the hash.
    const settingsCache = await caches.open(assetCacheName);
    await Promise.all([...assets.values()].filter(a => settings.test(a.url)).map(async a => {
        const response = await fetch(a.url, { cache: 'no-cache' });
        if (response.ok) await settingsCache.put(a.url, response);
    }));
}

async function onActivate() {
    const keep = new Set([shellCacheName, assetCacheName]);
    await Promise.all((await caches.keys()).filter(k => k.startsWith('libreglot-') && !keep.has(k)).map(k => caches.delete(k)));
    await pruneAssets();
    await self.clients.claim();
    // Not awaited: the app is usable meanwhile.
    cacheInBackground();
}

/** Drops cached files that are no longer part of the app (older versions). */
async function pruneAssets() {
    const cache = await caches.open(assetCacheName);
    const current = new Set([...assets.values()].map(a => settings.test(a.url) ? new URL(a.url, base).href : keyOf(a)));
    await Promise.all((await cache.keys()).filter(r => !current.has(r.url)).map(r => cache.delete(r)));
}

async function cacheInBackground() {
    const cache = await caches.open(assetCacheName);
    const pending = [...assets.values()].filter(a => backgroundInclude.some(p => p.test(a.url)));
    const worker = async () => {
        for (let asset; (asset = pending.shift());) {
            try {
                if (!(await cache.match(keyOf(asset)))) await store(cache, asset, await fetch(asset.url, { integrity: asset.hash }));
            } catch { /* offline or interrupted: it'll be cached when used */ }
        }
    };
    await Promise.all([worker(), worker(), worker()]);
}

async function store(cache, asset, response) {
    if (response.ok) await cache.put(keyOf(asset), response.clone());
    return response;
}

// Cloudflare Pages redirects /index.html to /, so the cached copy is a redirected response, and the browser refuses
// those for a navigation (ERR_FAILED). A copy without the redirect flag works.
async function unredirected(response) {
    if (!response.redirected) return response;
    return new Response(await response.blob(), { status: response.status, statusText: response.statusText, headers: response.headers });
}

function onFetch(event) {
    const request = event.request;
    if (request.method !== 'GET' || !request.url.startsWith(base)) return null;

    // Pages of the app (e.g. /lessons/past-simple) are all index.html.
    if (request.mode === 'navigate' && !assets.has(request.url.split('#')[0])) {
        return caches.match('index.html', { cacheName: shellCacheName }).then(r => r ? unredirected(r) : fetch(request));
    }

    const asset = assets.get(request.url.split('?')[0].split('#')[0]);
    if (!asset) return null;
    if (settings.test(asset.url)) {
        return (async () => {
            const cache = await caches.open(assetCacheName);
            try {
                const response = await fetch(request, { cache: 'no-cache' });
                if (response.ok) await cache.put(asset.url, response.clone());
                return response;
            } catch {
                return (await cache.match(asset.url)) || Response.error();
            }
        })();
    }
    if (isShell(asset)) return caches.match(request, { cacheName: shellCacheName }).then(r => r || fetch(request));

    return (async () => {
        const cache = await caches.open(assetCacheName);
        const cached = await cache.match(keyOf(asset));
        if (cached) return cached;
        // Range requests (audio seeking) bypass the cache; the full file is cached on a normal request.
        if (request.headers.has('range')) return fetch(request);
        return store(cache, asset, await fetch(request));
    })();
}
