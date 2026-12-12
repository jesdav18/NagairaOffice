import { readGraphicsConfiguration } from './graphics-configuration';
import { ResourceWorkQueue } from './resource-work-queue';
import { downloadAsset, inBatches } from './asset-downloads';
import type { AppearanceRepository, AppearanceState, Revision, SavedAppearance } from '../domain/appearances';
import { validateScene, type SceneDocument, type ScenePayload } from '../domain/scene';

export class ApiAppearanceRepository implements AppearanceRepository {
    private readonly currentRevisions = new Map<string, string>();
    constructor(private readonly endpoint: string) {}
    private async request(path: string, data?: unknown, method = 'POST'): Promise<Response> {
        const response = await fetch(this.endpoint + path, { cache: 'no-store', ...(!data && method !== 'DELETE' ? { signal: AbortSignal.timeout(30000) } : {}), ...(data || method === 'DELETE' ? { method, headers: {'Content-Type': 'application/json', 'X-Nagaira-Request':'1'}, body: JSON.stringify(data) } : {}) });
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
    async load(office: string, appearance: string, revision?: string): Promise<{saved: SavedAppearance; payload: ScenePayload}> {
        // Geometry and textures remain cached by downloadAsset. Behavior rows are mutable,
        // so the document must be read from the server even for the same design revision.
        const requested = revision ?? this.currentRevisions.get(office + '/' + appearance);
        const [saved, recursosGraficos]: [SavedAppearance, Awaited<ReturnType<typeof readGraphicsConfiguration>>] = await Promise.all([
            this.request('/' + office + '/' + appearance + (requested ? '?revision=' + encodeURIComponent(requested) : '')).then(response => response.json()),
            readGraphicsConfiguration(office)
        ]);
        const document = validateScene(saved.documento, saved.recursos);
        const images = new Map<string, ImageBitmap>(), binaries = new Map<string, ArrayBuffer>();
        try {
            const used = new Set([
                ...document.instances.flatMap(i => [i.resource, ...(i.interactions ?? []).map(a => a.actorResource)]),
                ...document.surfaces.flatMap(s => s.texture ? [s.texture] : []),
            ]);
            let environment!: ArrayBuffer;
            const decoding = new ResourceWorkQueue(recursosGraficos?.maxDecodificacionesConcurrentes);
            const jobs = saved.recursos.filter(r => used.has(r.id)).map(resource => async () => {
                const {bytes, mime} = await downloadAsset(resource.uri, resource.sha256);
                if (resource.type === 'TEXTURA' || resource.type === 'FOTO') images.set(resource.id, await decoding.run(() => createImageBitmap(new Blob([bytes], {type: resource.mime ?? mime ?? 'image/jpeg'}), {imageOrientation:'flipY'})));
                else binaries.set(resource.id, bytes);
            });
            jobs.push(async () => { environment = (await downloadAsset(document.environment.hdr)).bytes; });
            await inBatches(jobs, job => job(), recursosGraficos?.maxDescargasConcurrentes);
            return { saved, payload: { document, resources: saved.recursos, images, binaries, environment, recursosGraficos } };
        } catch (error) { images.forEach(image => image.close()); throw error; }
    }
}
