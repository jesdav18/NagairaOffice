// Bound network pressure and wait for all workers before callers dispose decoded images.
export async function inBatches<T>(items: readonly T[], task: (item: T) => Promise<void>, concurrency = 6): Promise<void> {
    let next = 0, failed = false, failure: unknown;
    await Promise.all(Array.from({length: Math.min(concurrency, items.length)}, async () => {
        while (!failed && next < items.length) {
            const item = items[next++];
            try { await task(item); } catch (error) { failed = true; failure ??= error; }
        }
    }));
    if (failed) throw failure;
}

const assetCacheName = 'nagaira-assets-v1';
const cacheMetrics = {hits: 0, misses: 0, invalid: 0, unavailable: 0, shared: 0};

function recordCache(): void {
    performance.clearMarks('office:asset-cache');
    performance.mark('office:asset-cache', {detail: {...cacheMetrics}});
}
async function matchesHash(bytes: ArrayBuffer, hash: string): Promise<boolean> {
    const actual = Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256', bytes)), v => v.toString(16).padStart(2, '0')).join('');
    return actual === hash.toLowerCase();
}

interface AssetTransfer {
    controller: AbortController;
    promise: Promise<{bytes: ArrayBuffer; mime: string | null}>;
    users: number;
}

const transfers = new Map<string, AssetTransfer>();

export async function downloadAsset(path: string, hash?: string, signal?: AbortSignal): Promise<{bytes: ArrayBuffer; mime: string | null}> {
    const url = new URL(path, location.origin);
    if (url.origin !== location.origin) throw new Error('Recurso fuera del origen permitido.');
    signal?.throwIfAborted();
    const key = hash ? 'hash:' + hash.toLowerCase() : url.href;
    let transfer = transfers.get(key);
    if (!transfer) {
        const controller = new AbortController();
        transfer = {controller, users: 0, promise: readAsset(path, hash, controller.signal)};
        transfers.set(key, transfer);
        const current = transfer;
        void transfer.promise.finally(() => {
            if (transfers.get(key) === current) transfers.delete(key);
        }).catch(() => {});
    }
    const acquired = transfer;
    if (acquired.users > 0) {
        cacheMetrics.shared++;
        recordCache();
    }
    acquired.users++;
    try {
        return await new Promise((resolve, reject) => {
            const abort = () => reject(signal?.reason);
            signal?.addEventListener('abort', abort, {once: true});
            void acquired.promise.then(resolve, reject).finally(() => signal?.removeEventListener('abort', abort));
        });
    } finally {
        acquired.users--;
        if (acquired.users === 0 && transfers.get(key) === acquired) {
            transfers.delete(key);
            acquired.controller.abort();
        }
    }
}

async function readAsset(path: string, hash?: string, signal?: AbortSignal): Promise<{bytes: ArrayBuffer; mime: string | null}> {
    const started = performance.now();
    const url = new URL(path, location.origin);
    if (url.origin !== location.origin) throw new Error('Recurso fuera del origen permitido.');
    signal?.throwIfAborted();
    // Content identity allows the template and saved office to share the same
    // bytes even when they use different URLs. Never cache mutable scene data.
    let cache: Cache | undefined;
    const key = hash ? new URL('/__asset-cache/' + encodeURIComponent(hash.toLowerCase()), location.origin).href : '';
    if (hash) {
        try {
            cache = await caches.open(assetCacheName);
            const cached = await cache.match(key);
            if (cached) {
                const bytes = await cached.arrayBuffer();
                if (await matchesHash(bytes, hash)) {
                    signal?.throwIfAborted();
                    cacheMetrics.hits++;
                    recordCache();
                    performance.measure('office:asset-read', {start: started, detail: {source: 'content-cache', bytes: bytes.byteLength}});
                    return {bytes, mime: cached.headers.get('content-type')};
                }
                cacheMetrics.invalid++;
                await cache.delete(key);
            }
        } catch {
            signal?.throwIfAborted();
            cacheMetrics.unavailable++;
        }
        cacheMetrics.misses++;
        recordCache();
    }
    for (let attempt = 0; ; attempt++) {
        signal?.throwIfAborted();
        let transient = true;
        try {
            const timeout = AbortSignal.timeout(30000);
            const response = await fetch(url, {cache: 'default', signal: signal ? AbortSignal.any([signal, timeout]) : timeout});
            if (!response.ok) {
                transient = [408, 429, 500, 502, 503, 504].includes(response.status);
                await response.body?.cancel();
                throw new Error('No se pudo cargar un recurso (' + response.status + ').');
            }
            const bytes = await response.arrayBuffer(), mime = response.headers.get('content-type');
            if (hash && !await matchesHash(bytes, hash)) {
                transient = false;
                throw new Error('El archivo descargado no coincide con la versión guardada.');
            }
            if (cache) {
                try {
                    await cache.put(key, new Response(bytes, {headers: mime ? {'Content-Type': mime} : {}}));
                    // Bound retained versions; eviction only affects future download speed.
                    const keys = await cache.keys();
                    for (const old of keys.slice(0, Math.max(0, keys.length - 180))) await cache.delete(old);
                } catch { /* Quota failures must not prevent opening the office. */ }
            }
            performance.measure('office:asset-read', {start: started, detail: {source: 'http', bytes: bytes.byteLength}});
            return {bytes, mime};
        } catch (error) {
            signal?.throwIfAborted();
            if (!transient || attempt >= 2) throw error;
            await new Promise(resolve => setTimeout(resolve, 300 * 2 ** attempt));
        }
    }
}
