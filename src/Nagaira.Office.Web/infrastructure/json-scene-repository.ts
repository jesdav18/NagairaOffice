import { downloadAsset, inBatches } from './asset-downloads';
import { validateScene, type Resource, type SceneRepository, type ScenePayload } from '../domain/scene';

export class JsonSceneRepository implements SceneRepository {
    constructor(private readonly resourcesUri: string) {}
    async load(uri: string, signal: AbortSignal): Promise<ScenePayload> {
        const fetchFile = async (path: string, refresh = false) => {
            const url = new URL(path, location.origin);
            if (url.origin !== location.origin) throw new Error('La vista previa solo admite recursos locales.');
            const response = await fetch(url, { signal, cache: refresh ? 'no-store' : 'default' });
            if (!response.ok) throw new Error('No se pudo cargar ' + url.pathname + ' (' + response.status + ').');
            return response;
        };
        const [raw, manifest] = await Promise.all([fetchFile(uri, true).then(r => r.json()), fetchFile(this.resourcesUri, true).then(r => r.json())]);
        if (manifest.schemaVersion !== 1 || !Array.isArray(manifest.resources)) throw new Error('Manifiesto incompatible.');
        const aliases = new Map<string, string>(manifest.resources.map((r: Resource & {catalogVersionId?: string}) => [r.id, r.catalogVersionId ?? r.id]));
        const resources: Resource[] = manifest.resources.map((r: Resource & {catalogVersionId?: string}) => ({...r, id: r.catalogVersionId ?? r.id}));
        for (const instance of raw.instances ?? []) instance.resource = aliases.get(instance.resource) ?? instance.resource;
        for (const surface of raw.surfaces ?? []) if (surface.texture) surface.texture = aliases.get(surface.texture) ?? surface.texture;
        const document = validateScene(raw, resources);
        const binaries = new Map<string, ArrayBuffer>();
        const used = new Set(document.instances.map(i => i.resource));
        const images = new Map<string, ImageBitmap>();
        let environment!: ArrayBuffer;
        try {
            const jobs = resources.filter(resource => used.has(resource.id)).map(resource => async () => {
                const { bytes } = await downloadAsset(resource.uri, resource.sha256, signal);
                binaries.set(resource.id, bytes);
            });
            for (const id of new Set(document.surfaces.flatMap(surface => surface.texture ? [surface.texture] : []))) {
                jobs.push(async () => {
                    const resource = resources.find(value => value.id === id);
                    if (!resource || resource.type !== 'TEXTURA' && resource.type !== 'FOTO') throw new Error('Textura fuera del catálogo.');
                    const { bytes } = await downloadAsset(resource.uri, resource.sha256, signal);
                    images.set(id, await createImageBitmap(new Blob([bytes]), { imageOrientation: 'flipY' }));
                });
            }
            jobs.push(async () => { environment = await (await fetchFile(document.environment.hdr)).arrayBuffer(); });
            await inBatches(jobs, job => job());
            return { document, resources, binaries, images, environment };
        } catch (error) { images.forEach(image => image.close()); throw error; }
    }
}
