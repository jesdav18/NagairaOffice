import { loadSceneAssets } from './scene-assets';
import { validateScene, type Resource, type SceneRepository, type ScenePayload, type SceneLoadOptions } from '../domain/scene';

export class JsonSceneRepository implements SceneRepository {
    constructor(private readonly resourcesUri: string) {}
    async load(uri: string, signal: AbortSignal, options: SceneLoadOptions = {}): Promise<ScenePayload> {
        const fetchFile = async (path: string, refresh = false) => {
            const url = new URL(path, location.origin);
            if (url.origin !== location.origin) throw new Error('La vista previa solo admite recursos locales.');
            const response = await fetch(url, { signal, cache: refresh ? 'no-store' : 'default' });
            if (!response.ok) throw new Error('No se pudo cargar ' + url.pathname + ' (' + response.status + ').');
            return response;
        };
        const [raw, manifest] = await Promise.all([
            fetchFile(uri, true).then(response => response.json()),
            fetchFile(this.resourcesUri, true).then(response => response.json())
        ]);
        if (manifest.schemaVersion !== 1 || !Array.isArray(manifest.resources)) throw new Error('Manifiesto incompatible.');
        const aliases = new Map<string, string>(manifest.resources.map((r: Resource & {catalogVersionId?: string}) => [r.id, r.catalogVersionId ?? r.id]));
        const resources: Resource[] = manifest.resources.map((r: Resource & {catalogVersionId?: string}) => ({...r, id: r.catalogVersionId ?? r.id}));
        for (const instance of raw.instances ?? []) instance.resource = aliases.get(instance.resource) ?? instance.resource;
        for (const surface of raw.surfaces ?? []) if (surface.texture) surface.texture = aliases.get(surface.texture) ?? surface.texture;
        const document = validateScene(raw, resources);
        return loadSceneAssets(document, resources, undefined, {...options, signal});
    }
}
