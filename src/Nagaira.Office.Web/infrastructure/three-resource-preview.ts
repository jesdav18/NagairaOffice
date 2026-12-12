import * as T from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { MeshoptDecoder } from './meshopt-decoder';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import type { ResourcePreview } from '../domain/catalog';

export class ThreeResourcePreview implements ResourcePreview {
    private readonly renderer = new T.WebGLRenderer({ antialias: true });
    private readonly scene = new T.Scene();
    private readonly camera = new T.OrthographicCamera(-2, 2, 2, -2, .01, 1000);
    private readonly controls: OrbitControls;
    private readonly observer: ResizeObserver;
    private readonly environment: T.WebGLRenderTarget;
    private readonly clock = new T.Clock();
    private modelRoot?: T.Object3D;
    private mixer?: T.AnimationMixer;
    private clips: T.AnimationClip[] = [];
    private disposed = false;
    private span = 3;
    private imageElement?: HTMLImageElement;
    private objectUrl?: string;
    constructor(private readonly host: HTMLElement) {
        this.renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
        this.renderer.toneMapping = T.ACESFilmicToneMapping;
        this.scene.background = new T.Color('#ffffff');
        const room = new RoomEnvironment();
        const pmrem = new T.PMREMGenerator(this.renderer);
        this.environment = pmrem.fromScene(room);
        room.dispose(); pmrem.dispose();
        this.scene.environment = this.environment.texture;
        this.controls = new OrbitControls(this.camera, this.renderer.domElement);
        this.controls.enableDamping = false;
        this.host.append(this.renderer.domElement);
        this.observer = new ResizeObserver(() => this.resize());
        this.observer.observe(host);
        this.renderer.setAnimationLoop(() => {
            const delta = Math.min(this.clock.getDelta(), .1);
            this.mixer?.update(delta);
            this.renderer.render(this.scene, this.camera);
        });
    }
    async model(bytes: ArrayBuffer): Promise<string[]> {
        this.clear();
        const manager = new T.LoadingManager();
        manager.setURLModifier(url => { if (!url.startsWith('blob:')) throw new Error('Dependencia externa no permitida.'); return url; });
        const model = await new GLTFLoader(manager).setMeshoptDecoder(MeshoptDecoder).parseAsync(bytes, '');
        if (this.disposed) { this.release(model.scene); throw new Error('Vista previa cerrada.'); }
        const group = new T.Group(); group.add(model.scene);
        const box = new T.Box3().setFromObject(group);
        if (box.isEmpty()) { this.release(group); throw new Error('El recurso no contiene geometría visible.'); }
        const size = box.getSize(new T.Vector3()), center = box.getCenter(new T.Vector3());
        group.position.set(-center.x, -box.min.y, -center.z);
        const characterPreview = this.host.classList.contains('character-preview');
        if (!characterPreview) group.add(new T.AxesHelper(Math.max(size.length() / 3, .1)));
        this.modelRoot = group;
        this.scene.add(group);
        this.clips = model.animations;
        this.mixer = new T.AnimationMixer(model.scene);
        this.span = Math.max(characterPreview ? Math.max(size.y, size.x) * 1.15 : size.length() * 1.4, .2);
        this.controls.target.set(0, size.y / 2, 0);
        this.camera.position.copy(this.controls.target).add((characterPreview ? new T.Vector3(.25, .08, 1) : new T.Vector3(1, 1, 1)).normalize().multiplyScalar(this.span * 2));
        this.camera.zoom = 1;
        this.controls.update(); this.resize();
        return this.clips.map((clip, index) => clip.name || 'Clip ' + (index + 1));
    }
    async image(bytes: ArrayBuffer, mime: string): Promise<void> {
        this.clear();
        this.renderer.domElement.hidden = true;
        const image = document.createElement('img');
        image.alt = 'Vista previa del recurso importado';
        this.objectUrl = URL.createObjectURL(new Blob([bytes], { type: mime }));
        image.src = this.objectUrl;
        this.imageElement = image;
        this.host.append(image);
        await image.decode();
    }
    animate(index: number): void { this.mixer?.stopAllAction(); if (index >= 0 && this.clips[index]) this.mixer?.clipAction(this.clips[index]).play(); }
    private resize(): void {
        const width = this.host.clientWidth, height = this.host.clientHeight;
        if (!width || !height) return;
        const half = this.span / 2 * Math.max(1, height / width);
        this.camera.top = half; this.camera.bottom = -half; this.camera.left = -half * width / height; this.camera.right = -this.camera.left;
        this.camera.updateProjectionMatrix(); this.renderer.setSize(width, height);
    }
    private release(root: T.Object3D): void {
        const textures = new Set<T.Texture>(), materials = new Set<T.Material>(), geometries = new Set<T.BufferGeometry>();
        root.traverse(object => {
            if (object instanceof T.Mesh || object instanceof T.LineSegments) {
                geometries.add(object.geometry);
                for (const material of Array.isArray(object.material) ? object.material : [object.material]) {
                    materials.add(material);
                    Object.values(material).forEach(value => { if (value instanceof T.Texture) textures.add(value); });
                }
            }
            if (object instanceof T.SkinnedMesh) object.skeleton.dispose();
        });
        textures.forEach(texture => { if (texture.image instanceof ImageBitmap) texture.image.close(); texture.dispose(); });
        materials.forEach(material => material.dispose()); geometries.forEach(geometry => geometry.dispose());
    }
    private clear(): void {
        this.mixer?.stopAllAction();
        if (this.mixer) this.mixer.uncacheRoot(this.mixer.getRoot());
        this.mixer = undefined; this.clips = [];
        if (this.modelRoot) { this.scene.remove(this.modelRoot); this.release(this.modelRoot); this.modelRoot = undefined; }
        this.imageElement?.remove();
        if (this.objectUrl) { URL.revokeObjectURL(this.objectUrl); this.objectUrl = undefined; }
        this.renderer.domElement.hidden = false;
    }
    dispose(): void {
        this.disposed = true; this.renderer.setAnimationLoop(null); this.clear(); this.observer.disconnect(); this.controls.dispose();
        this.environment.dispose(); this.renderer.dispose(); this.renderer.domElement.remove();
    }
}
