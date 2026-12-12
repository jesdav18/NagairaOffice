import * as T from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { clone } from 'three/addons/utils/SkeletonUtils.js';
import { configureMeshopt, MeshoptDecoder } from './meshopt-decoder';
import { HdrDecoder } from './hdr-decoder';
import { yieldToBrowser } from './browser-work';
import type { Resource } from '../domain/scene';

export interface ResourceLease<T> {
    value: T;
    release(): void;
}

class IdleResourceBudget {
    private limit = 0;
    private bytes = 0;
    private closed = false;
    private readonly entries = new Map<object, { bytes: number; dispose: () => void }>();

    configure(limit?: number): void {
        this.limit = limit && Number.isSafeInteger(limit) && limit > 0 ? limit : 0;
        this.trim();
    }

    acquire(key: object): void {
        const entry = this.entries.get(key);
        if (!entry) return;
        this.entries.delete(key);
        this.bytes -= entry.bytes;
    }

    retain(key: object, bytes: number, dispose: () => void): void {
        this.acquire(key);
        if (this.closed || !this.limit || bytes <= 0 || bytes > this.limit) {
            dispose();
            return;
        }
        this.entries.set(key, { bytes, dispose });
        this.bytes += bytes;
        this.trim();
    }

    close(): void {
        this.closed = true;
        this.configure();
    }

    private trim(): void {
        while (this.entries.size && this.bytes > this.limit) {
            const [key, entry] = this.entries.entries().next().value!;
            this.acquire(key);
            entry.dispose();
        }
        performance.clearMarks('office:decoded-cache');
        performance.mark('office:decoded-cache', { detail: { retainedEstimatedBytes: this.bytes, maxBytes: this.limit, entries: this.entries.size } });
    }
}

interface Entry<T> {
    value: Promise<T>;
    users: number;
}

class ActiveResourcePool<T> {
    private readonly entries = new Map<string, Entry<T>>();

    constructor(
        private readonly budget: IdleResourceBudget,
        private readonly estimate: (value: T) => number,
        private readonly dispose: (value: T) => void
    ) {}

    async acquire(key: string, factory: () => Promise<T>): Promise<ResourceLease<T>> {
        let entry = this.entries.get(key);
        if (!entry) {
            entry = { value: Promise.resolve().then(factory), users: 0 };
            this.entries.set(key, entry);
        }
        this.budget.acquire(entry);
        entry.users++;
        const acquired = entry;
        let released = false;
        const remove = (value: T) => {
            if (this.entries.get(key) === acquired) this.entries.delete(key);
            this.dispose(value);
        };
        const release = () => {
            if (released) return;
            released = true;
            acquired.users--;
            if (acquired.users !== 0) return;
            void acquired.value.then(value => {
                if (acquired.users === 0 && this.entries.get(key) === acquired) this.budget.retain(acquired, this.estimate(value), () => remove(value));
            }, () => {
                if (this.entries.get(key) === acquired) this.entries.delete(key);
            });
        };
        try {
            return { value: await acquired.value, release };
        } catch (error) {
            release();
            throw error;
        }
    }
}

export class DecodedResources {
    private readonly geometries = new WeakSet<T.BufferGeometry>();
    private readonly materials = new WeakSet<T.Material>();
    private readonly textures = new WeakSet<T.Texture>();
    private readonly budget = new IdleResourceBudget();
    private readonly parsedModels = new ActiveResourcePool<T.Object3D>(this.budget, model => this.estimateModel(model), model => this.disposeModel(model));
    private readonly modelSources = new WeakMap<T.Object3D, ResourceLease<T.Object3D>>();
    private readonly models = new ActiveResourcePool<T.Object3D>(this.budget, () => 0, model => {
        model.traverse(object => {
            if (object instanceof T.SkinnedMesh) object.skeleton.dispose();
        });
        this.modelSources.get(model)?.release();
        this.modelSources.delete(model);
    });
    private readonly environments = new ActiveResourcePool<T.WebGLRenderTarget>(this.budget, environment => environment.width * environment.height * 4 * Uint16Array.BYTES_PER_ELEMENT, environment => environment.dispose());
    private readonly hdrDecoder = new HdrDecoder();
    private hits = 0;
    private decodes = 0;
    private readonly known = new WeakSet<T.Object3D>();

    constructor(private readonly renderer: T.WebGLRenderer) {}

    configure(maxBytes?: number, concurrency?: number): void {
        configureMeshopt(this, concurrency);
        this.budget.configure(maxBytes);
    }

    dispose(): void {
        configureMeshopt(this);
        this.budget.close();
        this.hdrDecoder.dispose();
    }

    owns(resource: T.BufferGeometry | T.Material | T.Texture): boolean {
        return resource instanceof T.BufferGeometry ? this.geometries.has(resource)
            : resource instanceof T.Texture ? this.textures.has(resource) : this.materials.has(resource);
    }

    async model(resource: Resource, bytes: ArrayBuffer, identity = resource.sha256): Promise<ResourceLease<T.Object3D>> {
        const hash = identity || await this.hash(bytes);
        const key = JSON.stringify([hash, resource.pivot, resource.clips]);
        const lease = await this.models.acquire(key, async () => {
            const source = await this.parsedModels.acquire(hash, () => this.parseModel(resource.id, bytes));
            try {
                const model = clone(source.value);
                model.animations = source.value.animations.map((clip, index) => {
                    const name = resource.clips?.[index];
                    if (!name || name === clip.name) return clip;
                    const renamed = clip.clone();
                    renamed.name = name;
                    return renamed;
                });
                model.position.set(...resource.pivot).negate();
                this.modelSources.set(model, source);
                return model;
            } catch (error) {
                source.release();
                throw error;
            }
        });
        if (this.known.has(lease.value)) this.hits++;
        else this.known.add(lease.value);
        performance.clearMarks('office:decoded-resources');
        performance.mark('office:decoded-resources', { detail: { hits: this.hits, decodes: this.decodes } });
        if (!resource.bounds) resource.bounds = lease.value.userData.resourceBounds;
        return lease;
    }

    private async parseModel(resource: string, bytes: ArrayBuffer): Promise<T.Object3D> {
        const started = performance.now();
        const manager = new T.LoadingManager();
        manager.setURLModifier(url => {
            if (!url.startsWith('blob:')) throw new Error('GLB con referencia externa.');
            return url;
        });
        await yieldToBrowser();
        const loader = new GLTFLoader(manager).setMeshoptDecoder(MeshoptDecoder);
        const gltf = await loader.parseAsync(bytes, '');
        const model = gltf.scene;
        model.animations = gltf.animations;
        const bounds = new T.Box3().setFromObject(model);
        model.userData.resourceBounds = { min: bounds.min.toArray(), max: bounds.max.toArray() };
        const resources = this.collect(model);
        resources.geometries.forEach(value => this.geometries.add(value));
        resources.materials.forEach(value => this.materials.add(value));
        resources.textures.forEach(value => this.textures.add(value));
        this.decodes++;
        performance.measure('office:model-decode', {start: started, detail: {resource, bytes: bytes.byteLength}});
        return model;
    }

    async environment(bytes: ArrayBuffer): Promise<ResourceLease<T.WebGLRenderTarget>> {
        return this.environments.acquire(await this.hash(bytes), async () => {
            const data = await this.hdrDecoder.decode(bytes);
            await yieldToBrowser();
            const hdr = new T.DataTexture(data.data, data.width, data.height, T.RGBAFormat, data.type);
            hdr.mapping = T.EquirectangularReflectionMapping;
            hdr.needsUpdate = true;
            const pmrem = new T.PMREMGenerator(this.renderer);
            try {
                return pmrem.fromEquirectangular(hdr);
            } finally {
                hdr.dispose();
                pmrem.dispose();
            }
        });
    }

    private async hash(bytes: ArrayBuffer): Promise<string> {
        const digest = await crypto.subtle.digest('SHA-256', bytes);
        return Array.from(new Uint8Array(digest), value => value.toString(16).padStart(2, '0')).join('');
    }

    private collect(root: T.Object3D) {
        const geometries = new Set<T.BufferGeometry>();
        const materials = new Set<T.Material>();
        const textures = new Set<T.Texture>();
        root.traverse(object => {
            if (!(object instanceof T.Mesh)) return;
            geometries.add(object.geometry);
            for (const material of Array.isArray(object.material) ? object.material : [object.material]) {
                materials.add(material);
                for (const value of Object.values(material)) {
                    if (value instanceof T.Texture) textures.add(value);
                }
            }
        });
        return { geometries, materials, textures };
    }

    private estimateModel(root: T.Object3D): number {
        const resources = this.collect(root);
        const arrays = new Set<ArrayBufferLike>();
        for (const geometry of resources.geometries) {
            const attributes = [...Object.values(geometry.attributes), ...Object.values(geometry.morphAttributes).flat()];
            if (geometry.index) attributes.push(geometry.index);
            for (const attribute of attributes) arrays.add(attribute.array.buffer);
        }
        for (const clip of root.animations) {
            for (const track of clip.tracks) {
                arrays.add(track.times.buffer);
                arrays.add(track.values.buffer);
            }
        }
        let bytes = Array.from(arrays).reduce((total, array) => total + array.byteLength, 0);
        for (const texture of resources.textures) {
            const image = texture.image as { data?: { byteLength: number }; width?: number; height?: number } | undefined;
            if (image?.data?.byteLength) bytes += image.data.byteLength;
            else if (image?.width && image?.height) bytes += image.width * image.height * 4 * (texture.generateMipmaps ? 4 / 3 : 1);
        }
        return Math.ceil(bytes);
    }

    private disposeModel(root: T.Object3D): void {
        const resources = this.collect(root);
        const images = new Set<ImageBitmap>();
        root.traverse(object => {
            if (object instanceof T.SkinnedMesh) object.skeleton.dispose();
        });
        resources.textures.forEach(texture => {
            if (texture.image instanceof ImageBitmap) images.add(texture.image);
            texture.dispose();
        });
        resources.materials.forEach(material => material.dispose());
        resources.geometries.forEach(geometry => geometry.dispose());
        images.forEach(image => image.close());
    }
}
