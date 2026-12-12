import { readGraphicsConfiguration } from './graphics-configuration';
import { loadSceneAssets, preloadSceneAssets } from './scene-assets';
import type { AppearanceRepository, AppearanceState, Revision, SavedAppearance } from '../domain/appearances';
import { validateScene, type SceneDocument, type ScenePayload, type SceneLoadOptions } from '../domain/scene';

interface AppearanceHint {
    office: string;
    appearance: string;
    revision: string;
}

interface PreparedAppearance {
    office: string;
    controller: AbortController;
    configuration: ReturnType<typeof readGraphicsConfiguration>;
    candidate?: {
        hint: AppearanceHint;
        controller: AbortController;
        saved: Promise<SavedAppearance>;
    };
}

export class ApiAppearanceRepository implements AppearanceRepository {
    private readonly currentRevisions = new Map<string, string>();
    private readonly hintKey = 'nagaira-office-appearance-hint';
    private prepared?: PreparedAppearance;
    constructor(private readonly endpoint: string) {}
    prepare(office: string): void {
        this.cancelPreparation();
        const controller = new AbortController();
        const configuration = readGraphicsConfiguration(office, controller.signal);
        void configuration.catch(() => {});
        const prepared: PreparedAppearance = {office, controller, configuration};
        this.prepared = prepared;
        const hint = this.readHint();
        if (!hint || hint.office !== office) return;
        const candidateController = new AbortController();
        const signal = AbortSignal.any([controller.signal, candidateController.signal]);
        const saved = this.fetchAppearance(office, hint.appearance, hint.revision, signal);
        void saved.catch(() => {});
        prepared.candidate = {hint, controller: candidateController, saved};
    }

    cancelPreparation(): void {
        this.prepared?.controller.abort();
        this.prepared = undefined;
    }

    private readHint(): AppearanceHint | undefined {
        try {
            const hint = JSON.parse(localStorage.getItem(this.hintKey) ?? 'null');
            if (hint && typeof hint.office === 'string' && typeof hint.appearance === 'string' && typeof hint.revision === 'string') return hint;
        } catch {}
        return undefined;
    }

    private remember(office: string, saved: SavedAppearance): void {
        const hint: AppearanceHint = {office, appearance: saved.apariencia.id, revision: saved.revision.id};
        try { localStorage.setItem(this.hintKey, JSON.stringify(hint)); } catch {}
    }

    private async fetchAppearance(office: string, appearance: string, revision?: string, signal?: AbortSignal): Promise<SavedAppearance> {
        const started = performance.now();
        const path = '/' + encodeURIComponent(office) + '/' + encodeURIComponent(appearance);
        const response = await this.request(path + (revision ? '?revision=' + encodeURIComponent(revision) : ''), undefined, 'GET', signal);
        const saved: SavedAppearance = await response.json();
        performance.measure('office:appearance-http', {start: started});
        return saved;
    }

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
        const started = performance.now();
        const requested = revision ?? this.currentRevisions.get(office + '/' + appearance);
        const prepared = this.prepared?.office === office ? this.prepared : undefined;
        this.cancelUnusedPreparation(prepared);
        const candidate = prepared?.candidate;
        const reusable = !!candidate && candidate.hint.appearance === appearance && candidate.hint.revision === requested;
        if (!reusable) candidate?.controller.abort();
        const abort = () => prepared?.controller.abort(signal?.reason);
        signal?.addEventListener('abort', abort, {once: true});
        try {
            signal?.throwIfAborted();
            const [saved, configuration] = await Promise.all([
                reusable ? candidate.saved : this.fetchAppearance(office, appearance, requested, signal),
                prepared?.configuration ?? readGraphicsConfiguration(office, signal)
            ]);
            signal?.throwIfAborted();
            performance.measure('office:appearance-ready', {start: started, detail: {prepared: reusable}});
            return { saved, configuration, document: validateScene(saved.documento, saved.recursos) };
        } finally {
            signal?.removeEventListener('abort', abort);
            prepared?.controller.abort();
        }
    }

    private cancelUnusedPreparation(used: PreparedAppearance | undefined): void {
        if (this.prepared !== used) this.cancelPreparation();
        this.prepared = undefined;
    }

    async preload(office: string, appearance: string, signal: AbortSignal): Promise<void> {
        const { saved, configuration, document } = await this.read(office, appearance, undefined, signal);
        await preloadSceneAssets(document, saved.recursos, configuration, signal);
    }

    async load(office: string, appearance: string, revision?: string, options: SceneLoadOptions = {}): Promise<{saved: SavedAppearance; payload: ScenePayload}> {
        const { saved, configuration, document } = await this.read(office, appearance, revision, options.signal);
        const payload = await loadSceneAssets(document, saved.recursos, configuration, options);
        this.remember(office, saved);
        return { saved, payload };
    }
}
