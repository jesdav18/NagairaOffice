import type { GraphicsConfiguration, Resource, SceneDocument, SceneLoadOptions, ScenePayload } from '../domain/scene';
import { downloadAsset, inBatches } from './asset-downloads';
import { downloadResource } from './resource-downloads';
import { ResourceWorkQueue } from './resource-work-queue';
import { yieldToBrowser } from './browser-work';

function completion() {
    let resolve!: () => void;
    let reject!: (error: unknown) => void;
    const promise = new Promise<void>((yes, no) => { resolve = yes; reject = no; });
    void promise.catch(() => {});
    return { promise, resolve, reject };
}

export function sceneResources(document: SceneDocument, resources: Resource[]): Resource[] {
    const used = new Set([
        ...document.instances.flatMap(item => [item.resource, ...(item.interactions ?? []).map(action => action.actorResource)]),
        ...document.surfaces.flatMap(surface => surface.texture ? [surface.texture] : [])
    ]);
    return resources.filter(resource => used.has(resource.id));
}

export async function preloadSceneAssets(document: SceneDocument, resources: Resource[], configuration: GraphicsConfiguration | undefined, signal: AbortSignal): Promise<void> {
    const selected = sceneResources(document, resources).filter(resource => !!resource.sha256);
    await inBatches(selected, async resource => {
        await yieldToBrowser(signal);
        await downloadResource(resource, signal);
    }, configuration?.maxDescargasConcurrentes);
}

export async function loadSceneAssets(document: SceneDocument, resources: Resource[], configuration?: GraphicsConfiguration, options: SceneLoadOptions = {}): Promise<ScenePayload> {
    const controller = new AbortController();
    const signal = options.signal ? AbortSignal.any([controller.signal, options.signal]) : controller.signal;
    signal.throwIfAborted();
    const selected = sceneResources(document, resources);
    const pending = new Map(selected.map(resource => [resource.id, completion()]));
    const lighting = completion();
    const payload: ScenePayload = {
        document, resources, recursosGraficos: configuration,
        binaries: new Map(), binaryHashes: new Map(), images: new Map(), environment: new ArrayBuffer(0)
    };
    const decoding = new ResourceWorkQueue(configuration?.maxDecodificacionesConcurrentes);
    let completed = 0;
    const report = () => options.progress?.({phase: 'download', completed, total: selected.length + 1});
    const jobs = [async () => {
        payload.environment = (await downloadAsset(document.environment.hdr, undefined, signal)).bytes;
        lighting.resolve();
    }, ...selected.map(resource => async () => {
        const { bytes, mime, hash } = await downloadResource(resource, signal);
        payload.binaryHashes!.set(resource.id, hash);
        if (resource.type === 'TEXTURA' || resource.type === 'FOTO') {
            const image = await decoding.run(async () => {
                await yieldToBrowser(signal);
                return createImageBitmap(new Blob([bytes], {type: mime ?? 'image/jpeg'}), {imageOrientation: 'flipY'});
            });
            payload.images.set(resource.id, image);
        } else payload.binaries.set(resource.id, bytes);
        signal.throwIfAborted();
        pending.get(resource.id)!.resolve();
    })];
    report();
    const complete = inBatches(jobs, async job => {
        try {
            signal.throwIfAborted();
            await job();
            completed++;
            report();
        } catch (error) {
            controller.abort(error);
            throw error;
        }
    }, configuration?.maxDescargasConcurrentes).catch(error => {
        lighting.reject(error);
        pending.forEach(item => item.reject(error));
        throw error;
    });
    void complete.catch(() => {});
    payload.preparation = {
        resources: new Map(Array.from(pending, ([id, item]) => [id, item.promise])),
        environment: lighting.promise,
        complete,
        decode: work => decoding.run(work),
        cancel: () => controller.abort()
    };
    if (!options.progressive) {
        try { await complete; }
        catch (error) {
            payload.images.forEach(image => image.close());
            throw error;
        }
    }
    return payload;
}
