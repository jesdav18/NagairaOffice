import { readGraphicsConfiguration } from './graphics-configuration';
import { loadSceneAssets, preloadSceneAssets } from './scene-assets';
import type { AppearanceRepository, AppearanceState, Revision, SavedAppearance } from '../domain/appearances';
import { validateScene, type SceneDocument, type ScenePayload, type SceneLoadOptions } from '../domain/scene';

export class ApiAppearanceRepository implements AppearanceRepository {
    private readonly currentRevisions = new Map<string, string>();
    constructor(private readonly endpoint: string) {}
    private async request(path: string, data?: unknown, method = 'POST', signal?: AbortSignal): Promise<Response> {
        const response = await fetch(this.endpoint + path, { cache: 'no-store', ...(!data && method !== 'DELETE' ? { signal: signal ? AbortSignal.any([signal, AbortSignal.timeout(30000)]) : AbortSignal.timeout(30000) } : {}), ...(data || method === 'DELETE' ? { method, headers: {'Content-Type': 'application/json', 'X-Nagaira-Request':'1'}, body: JSON.stringify(data) } : {}) });
        if (!response.ok) {
            const error = await response.json().catch(() => ({}));
            throw new Error(response.status === 401 ? 'Tu sesión terminó. Volvé a ingresar.' : error.detail ?? 'No se pudo completar la operación (' + response.status + ').');
        }
        return response;
    }
    async remove(office: string, id: string): Promise<void> { await this.request('/' + office + '/' + id, undefined, 'DELETE'); }
    async rename(office: string, name: string): Promise<void> { await this.request('/' + office + '/nombre', {nombre: name}); }
    async list(office: string): Promise<AppearanceState> {
        for (const key of this.currentRevisions.keys()) if (key.startsWith(office + '/')) this.currentRevisions.delete(key);
        const state: AppearanceState = await (await this.request('/' + office)).json();
        for (const appearance of state.apariencias) if (appearance.revisionActualId) this.currentRevisions.set(office + '/' + appearance.id, appearance.revisionActualId);
        return state;
    }
    async revisions(office: string, appearance: string): Promise<Revision[]> { return (await this.request('/' + office + '/' + appearance + '/revisiones')).json(); }
    async save(office: string, id: string | null, expected: string | null, name: string, document: SceneDocument): Promise<SavedAppearance> {
        return (await this.request('/' + office, { id, revisionEsperadaId: expected, nombre: name, documento: document })).json();
    }
    async select(office: string, appearance: string, expected: string | null): Promise<void> { await this.request('/' + office + '/seleccion', { id: appearance, seleccionEsperadaId: expected }); }
    private async read(office: string, appearance: string, revision?: string, signal?: AbortSignal) {
        const requested = revision ?? this.currentRevisions.get(office + '/' + appearance);
        const [saved, configuration]: [SavedAppearance, Awaited<ReturnType<typeof readGraphicsConfiguration>>] = await Promise.all([
            this.request('/' + office + '/' + appearance + (requested ? '?revision=' + encodeURIComponent(requested) : ''), undefined, 'GET', signal).then(response => response.json()),
            readGraphicsConfiguration(office, signal)
        ]);
        return { saved, configuration, document: validateScene(saved.documento, saved.recursos) };
    }

    async preload(office: string, appearance: string, signal: AbortSignal): Promise<void> {
        const { saved, configuration, document } = await this.read(office, appearance, undefined, signal);
        await preloadSceneAssets(document, saved.recursos, configuration, signal);
    }

    async load(office: string, appearance: string, revision?: string, options: SceneLoadOptions = {}): Promise<{saved: SavedAppearance; payload: ScenePayload}> {
        const { saved, configuration, document } = await this.read(office, appearance, revision, options.signal);
        const payload = await loadSceneAssets(document, saved.recursos, configuration, options);
        return { saved, payload };
    }
}
