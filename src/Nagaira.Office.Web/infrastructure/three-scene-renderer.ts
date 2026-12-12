import * as T from 'three';
import {CharacterContacts} from './character-contacts';
import { yieldToBrowser } from './browser-work';
import { ResourceWorkQueue } from './resource-work-queue';
import { DecodedResources, type ResourceLease } from './decoded-resources';
import { clone } from 'three/addons/utils/SkeletonUtils.js';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import type { SceneRenderer, ScenePayload, SceneLoadOptions, SceneDocument, Selection, Vector, Instance, Surface, RuntimePose, RuntimePlayback } from '../domain/scene';

export class ThreeSceneRenderer implements SceneRenderer {
    private readonly renderer: T.WebGLRenderer;
    private readonly decoded: DecodedResources;
    private modelLeases: ResourceLease<T.Object3D>[] = [];
    private environmentLease?: ResourceLease<T.WebGLRenderTarget>;
    private loadingController?: AbortController;
    private loadingPreview?: {scene: T.Scene; camera: T.OrthographicCamera; objects: Map<string, T.Object3D>; document: SceneDocument; dirty: boolean; started: number; presented: boolean};
    private payloadSignature = '';
    private payloadImages?: Map<string, ImageBitmap>;
    private readonly scene = new T.Scene();
    private readonly camera = new T.OrthographicCamera(-10, 10, 10, -10, .1, 200);
    private readonly controls: OrbitControls;
    private readonly observer: ResizeObserver;
    private readonly selection = new T.BoxHelper(new T.Object3D(), 0xc18a43);
    private readonly raycaster = new T.Raycaster();
    private root = new T.Group();
    private grid?: T.GridHelper;
    private environment?: T.WebGLRenderTarget;
    private document?: SceneDocument;
    private objects = new Map<string, T.Object3D>();
    private selectedObject?: T.Object3D;
    private down = new T.Vector2();
    private dirty = true;
    private contextLost = false;
    private disposed = false;
    private models = new Map<string, T.Object3D>();
    private pointHandler: ((point: Vector) => void) | null = null;
    private clips = new Map<string, T.AnimationClip[]>();
    private mixers = new Map<string, {mixer: T.AnimationMixer; clip: string; loop: boolean}>();
    private contacts = new CharacterContacts();
    private poses: RuntimePose[] = [];
    private readonly poseById = new Map<string, RuntimePose>();
    private readonly targetPosition = new T.Vector3();
    private readonly heading = new T.Quaternion();
    private readonly up = new T.Vector3(0, 1, 0);
    private playback?: RuntimePlayback;
    private readonly playbackFrustum = new T.Frustum();
    private readonly playbackProjection = new T.Matrix4();
    private readonly playbackPosition = new T.Vector3();
    private motion = new Map<string, {from:T.Vector3; rotation:T.Quaternion; start:number; duration:number; path?: { points: T.Vector3[]; lengths: number[]; total: number }; route?:T.Vector3[]}>();
    private readonly clipIndexes = new WeakMap<T.AnimationClip[], Map<string, T.AnimationClip>>();
    private lastPoseAt = 0;
    private lastFrame = performance.now();
    private lastPlaybackTime?: number;
    private playbackEpoch?: number;
    private badges = new Map<string, T.Sprite>();
    private deviceScreens = new Map<T.Mesh, {id:string; original:T.Material | T.Material[]; material:T.MeshStandardMaterial; texture:T.CanvasTexture; mode:string}>();
    private doorHinges = new Map<string,{pivot:T.Group;target:number;owner:T.Object3D}>();
    private ghost?: T.Object3D;
    private ghostStep = .5;
    private hoverHandler?: (point: Vector) => boolean;
    private interactionGuide?: T.ArrowHelper;
    private readonly pointerMove = (event: PointerEvent) => {
        if (!this.ghost) return;
        const rect = this.host.getBoundingClientRect();
        this.raycaster.setFromCamera(new T.Vector2((event.clientX - rect.left) / rect.width * 2 - 1, -(event.clientY - rect.top) / rect.height * 2 + 1), this.camera);
        const point = new T.Vector3();
        if (this.raycaster.ray.intersectPlane(new T.Plane(new T.Vector3(0, 1, 0), 0), point)) {
            this.ghost.position.x = Math.round(point.x / this.ghostStep) * this.ghostStep;
            this.ghost.position.z = Math.round(point.z / this.ghostStep) * this.ghostStep;
            this.ghost.visible = true;
            const valid = this.hoverHandler?.(point.toArray() as Vector);
            if (valid !== undefined) this.ghost.traverse(child => {
                if (child instanceof T.Mesh) for (const material of Array.isArray(child.material) ? child.material : [child.material]) {
                    if (material instanceof T.MeshStandardMaterial) { material.color.set(valid ? '#8cc394' : '#e78d80'); material.emissive.set(valid ? '#173d1a' : '#5a1410'); }
                }
            });
            this.dirty = true;
        }
    };
    private readonly pointerDown = (e: PointerEvent) => this.down.set(e.clientX, e.clientY);
    private readonly pointerUp = (e: PointerEvent) => {
        if (this.loadingController) return;
        if (e.button !== 0 || this.down.distanceTo(new T.Vector2(e.clientX, e.clientY)) > 5) return;
        const rect = this.host.getBoundingClientRect();
        this.raycaster.setFromCamera(new T.Vector2((e.clientX - rect.left) / rect.width * 2 - 1, -(e.clientY - rect.top) / rect.height * 2 + 1), this.camera);
        if (this.pointHandler) {
            const point = new T.Vector3();
            if (this.raycaster.ray.intersectPlane(new T.Plane(new T.Vector3(0, 1, 0), 0), point)) this.pointHandler(point.toArray() as Vector);
            return;
        }
        const hit = this.raycaster.intersectObjects([...this.objects.values()].filter(object => object.visible), true)[0];
        let object: T.Object3D | undefined = hit?.object;
        while (object && !object.userData.selection) object = object.parent ?? undefined;
        this.select(object?.userData.selection?.id ?? null);
    };
    private readonly onContextLost = (event: Event) => { event.preventDefault(); this.contextLost = true; this.onError('Se perdio el contexto grafico. Recarga la escena para recuperarlo.'); };
    constructor(private readonly host: HTMLElement, private readonly onSelection: (selection: Selection | null) => void, private readonly onError: (message: string) => void) {
        this.renderer = new T.WebGLRenderer({ antialias: true, alpha: false });
        this.decoded = new DecodedResources(this.renderer);
        this.renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
        this.renderer.shadowMap.enabled = true;
        this.renderer.shadowMap.type = T.PCFSoftShadowMap;
        this.renderer.toneMapping = T.ACESFilmicToneMapping;
        this.renderer.domElement.setAttribute('aria-label', 'Oficina 3D. Arrastra para desplazar; rueda para acercar.');
        this.host.append(this.renderer.domElement);
        this.controls = new OrbitControls(this.camera, this.renderer.domElement);
        this.controls.enableRotate = false;
        this.controls.screenSpacePanning = false;
        this.controls.mouseButtons = { LEFT: T.MOUSE.PAN, MIDDLE: T.MOUSE.DOLLY, RIGHT: T.MOUSE.PAN };
        this.controls.touches = { ONE: T.TOUCH.PAN, TWO: T.TOUCH.DOLLY_PAN };
        this.controls.addEventListener('change', () => { this.updateCutaway(); this.dirty = true; });
        this.selection.visible = false;
        this.scene.add(this.root, this.selection);
        this.observer = new ResizeObserver(() => this.resize());
        this.observer.observe(host);
        this.renderer.domElement.addEventListener('pointerdown', this.pointerDown);
        this.renderer.domElement.addEventListener('pointerup', this.pointerUp);
        this.renderer.domElement.addEventListener('pointermove', this.pointerMove);
        this.renderer.domElement.addEventListener('webglcontextlost', this.onContextLost);
        this.renderer.setAnimationLoop(() => {
            const preview = this.loadingPreview;
            if (preview && preview.objects.size) {
                if (preview.dirty && !this.contextLost) {
                    this.renderer.render(preview.scene, preview.camera);
                    if (!preview.presented) {
                        performance.clearMeasures('office:first-scene-preview');
                        performance.measure('office:first-scene-preview', {start: preview.started});
                        preview.presented = true;
                    }
                    preview.dirty = false;
                }
                this.lastFrame = performance.now();
                return;
            }
            const now = performance.now(), delta = Math.min((now - this.lastFrame) / 1000, .1); this.lastFrame = now;
            for (const object of this.objects.values()) {
                const state = object.userData.room;
                if (!state || state.value === state.target) continue;
                const progress = Math.min(1, (now - state.start) / 650);
                state.value = T.MathUtils.lerp(state.from, state.target, progress * progress * (3 - 2 * progress));
                this.applyRoom(object); this.dirty = true;
            }
            const playbackTime = this.playback?.time;
            if (this.playbackEpoch !== this.playback?.epoch) this.lastPlaybackTime = undefined;
            this.playbackEpoch = this.playback?.epoch;
            const animationDelta = playbackTime === undefined ? delta : this.lastPlaybackTime === undefined ? 0 : Math.max(0, playbackTime - this.lastPlaybackTime) / 1000;
            this.lastPlaybackTime = playbackTime;
            const animationTime = playbackTime ?? now;
            let movedActorId: string | undefined;
            if (this.playback?.onRendered) {
                this.playbackProjection.multiplyMatrices(this.camera.projectionMatrix, this.camera.matrixWorldInverse);
                this.playbackFrustum.setFromProjectionMatrix(this.playbackProjection);
            }
            for (const pose of this.playback?.paused ? [] : this.poses) {
                const object = this.objects.get(pose.id); if (!object) continue;
                const previousX = object.position.x, previousY = object.position.y, previousZ = object.position.z;
                const motion = this.motion.get(pose.id);
                const progress = motion && motion.duration > 0 ? Math.max(0, Math.min(1, (animationTime - motion.start) / motion.duration)) : 1;
                if (motion?.path) {
                    const distance = motion.path.total * progress;
                    let index = 1;
                    while (index < motion.path.lengths.length - 1 && motion.path.lengths[index] < distance) index++;
                    const start = motion.path.lengths[index - 1];
                    const span = motion.path.lengths[index] - start;
                    object.position.lerpVectors(motion.path.points[index - 1], motion.path.points[index], span > 0 ? (distance - start) / span : 1);
                } else if (motion?.route?.length) {
                    let budget = (pose.speed ?? .85) * animationDelta;
                    while (budget > 0 && motion.route.length) {
                        const target = motion.route[0], distance = object.position.distanceTo(target);
                        if (distance < .001) { motion.route.shift(); continue; }
                        const travel = Math.min(distance,budget);
                        object.position.lerp(target,travel/distance);budget-=travel;
                    }
                } else if (pose.position && motion && (!pose.locomotion || pose.sampleDuration !== undefined)) object.position.lerpVectors(motion.from, this.targetPosition.fromArray(pose.position), progress);
                const dx = object.position.x-previousX, dz = object.position.z-previousZ;
                const distance = Math.hypot(dx,dz);
                const moving = distance > .00001;
                const walkClip = pose.walkClip ?? (pose.locomotion ? pose.clip : undefined);
                if (walkClip) {
                    // The rendered position can still be travelling after the server arrives.
                    // Finish that travel facing its direction before playing a seated/action pose.
                    if (moving) {
                        const heading = this.heading.setFromAxisAngle(this.up, Math.atan2(dx,dz));
                        object.quaternion.rotateTowards(heading, animationDelta * Math.PI * 3);
                        this.playAnimation(pose.id, object, walkClip, true,
                            Math.min(3, distance / Math.max(animationDelta,.001) / (.85 * object.scale.x)));
                    } else {
                        const walking = this.animationClip(pose.id, walkClip);
                        if (walking) this.mixers.get(pose.id)?.mixer.clipAction(walking).setEffectiveTimeScale(0);
                        if (pose.rotation !== undefined) object.quaternion.rotateTowards(
                            this.heading.setFromAxisAngle(this.up,T.MathUtils.degToRad(pose.rotation)),animationDelta*Math.PI*3);
                        this.playAnimation(pose.id, object, pose.locomotion ? pose.idleClip ?? 'idle' : pose.clip, pose.locomotion ? true : pose.loop);
                    }
                } else if (pose.rotation !== undefined && motion) {
                    object.quaternion.slerpQuaternions(motion.rotation, this.heading.setFromAxisAngle(this.up, T.MathUtils.degToRad(pose.rotation)), Math.min(1,progress*2));
                }
                if (this.playback?.onRendered && pose.position && object.visible && this.root.visible &&
                    (object.position.x !== previousX || object.position.y !== previousY || object.position.z !== previousZ)) {
                    object.getWorldPosition(this.playbackPosition);
                    if (this.playbackFrustum.containsPoint(this.playbackPosition)) movedActorId ??= pose.id;
                }
                if (object.userData.selection) {
                    const position = object.userData.selection.position;
                    position[0] = object.position.x;
                    position[1] = object.position.y;
                    position[2] = object.position.z;
                }
            }
            if (!this.playback?.paused) {
                this.contacts.restore();
                this.mixers.forEach((value, id) => {
                    const pose = this.poseById.get(id);
                    const rate = pose?.walkClip === value.clip ? 1 : this.playback?.rate ?? 1;
                    value.mixer.update(playbackTime === undefined ? delta * rate : animationDelta);
                });
                this.contacts.update(this.poses, this.objects, this.document, this.root, animationTime, this.mixers);
            }
            for (const hinge of this.playback?.paused ? [] : this.doorHinges.values()) if (Math.abs(hinge.pivot.rotation.y-hinge.target)>.001) {
                hinge.pivot.rotation.y=T.MathUtils.lerp(hinge.pivot.rotation.y,hinge.target,Math.min(1,animationDelta*5));this.dirty=true;
            }
            if (this.poses.length && !this.playback?.paused) this.dirty = true;
            if (!this.dirty || this.contextLost) return;
            this.renderer.render(this.scene, this.camera);
            if (this.playback?.onRendered && !this.playback.onRendered({time: performance.now(), movedActorId})) {
                this.playback.onRendered = undefined;
            }
            this.dirty = false;
        });
    }
    roomControls(document: SceneDocument): void {
        this.document = document;
        for (const item of document.instances) {
            const object = this.objects.get(item.id);
            if (object?.userData.room && item.control) {
                const state = object.userData.room;
                state.from = state.value; state.start = performance.now();
                state.target = item.control.active ? 1 : 0;
            }
        }
        this.dirty = true;
    }
    private applyRoom(object: T.Object3D): void {
        const state = object.userData.room;
        for (const material of object.userData.roomMaterials ?? []) {
            material.emissiveIntensity = material.userData.roomEmission * state.value;
            if (state.kind === 'blind') material.color.copy(material.userData.roomColor).multiplyScalar(.15 + .85 * state.value);
        }
        object.traverse(child => {
            if (child instanceof T.SpotLight) child.intensity = child.userData.nominalIntensity * state.value;
            if (state.kind === 'blind' && child instanceof T.Mesh && child.morphTargetDictionary?.Persiana !== undefined && child.morphTargetInfluences) {
                child.morphTargetInfluences[child.morphTargetDictionary.Persiana] = 1 - state.value;
            }
        });
    }
    async load(payload: ScenePayload, options: SceneLoadOptions = {}): Promise<void> {
        if (this.loadingController) throw new Error('Ya se está preparando una escena.');
        const controller = new AbortController();
        this.loadingController = controller;
        const signal = options.signal ? AbortSignal.any([controller.signal, options.signal]) : controller.signal;
        const cancelAssets = () => payload.preparation?.cancel();
        signal.addEventListener('abort', cancelAssets, {once: true});
        this.controls.enabled = false;
        this.decoded.configure(payload.recursosGraficos?.maxBytesCache, payload.recursosGraficos?.maxDecodificacionesConcurrentes);
        const started = performance.now();
        const next = new T.Group();
        const objects = new Map<string, T.Object3D>();
        const models = new Map<string, T.Object3D>();
        const leases: ResourceLease<T.Object3D>[] = [];
        let environmentLease: ResourceLease<T.WebGLRenderTarget> | undefined;
        const previousExposure = this.renderer.toneMappingExposure;
        const previewScene = new T.Scene();
        const previewCamera = this.camera.clone();
        const target = new T.Vector3(...payload.document.camera.target);
        previewCamera.position.copy(target).add(new T.Vector3(...(payload.document.camera.direction ?? [1, 1, 1]) as Vector).normalize().multiplyScalar(payload.document.camera.distance));
        previewCamera.zoom = 1;
        previewCamera.lookAt(target);
        previewScene.background = new T.Color(payload.document.environment.background);
        previewScene.environmentIntensity = payload.document.environment.ambientIntensity ?? .65;
        previewScene.add(next);
        this.loadingPreview = {scene: previewScene, camera: previewCamera, objects, document: payload.document, dirty: true, started, presented: false};
        this.resizePreview(payload.document);
        this.renderer.toneMappingExposure = payload.document.environment.exposure;
        const sun = new T.DirectionalLight(0xffedd1, payload.document.environment.intensity);
        sun.position.set(...payload.document.environment.sun);
        sun.castShadow = true;
        sun.shadow.mapSize.set(2048, 2048);
        const span = payload.document.grid.size;
        Object.assign(sun.shadow.camera, { left: -span, right: span, top: span, bottom: -span, near: .1, far: 100 });
        sun.shadow.bias = -.0003;
        sun.shadow.normalBias = .025;
        next.add(sun, new T.HemisphereLight(0xd9edff, 0xb1a58e, .5));
        try {
            signal.throwIfAborted();
            if (this.disposed) throw new Error('Visor cerrado.');
            const decodeQueue = new ResourceWorkQueue(payload.recursosGraficos?.maxDecodificacionesConcurrentes ?? 4);
            const decode = <T>(work: () => Promise<T>): Promise<T> => decodeQueue.run(() => payload.preparation ? payload.preparation.decode(work) : work());
            const building = new ResourceWorkQueue(1);
            const total = payload.document.instances.length + payload.document.surfaces.length;
            let completed = 0;
            let constructionMilliseconds = 0;
            const instancesByResource = new Map<string, Instance[]>();
            const surfacesByResource = new Map<string, Surface[]>();
            for (const item of payload.document.instances) {
                const instances = instancesByResource.get(item.resource) ?? [];
                instances.push(item);
                instancesByResource.set(item.resource, instances);
            }
            for (const surface of payload.document.surfaces) {
                if (!surface.texture) continue;
                const surfaces = surfacesByResource.get(surface.texture) ?? [];
                surfaces.push(surface);
                surfacesByResource.set(surface.texture, surfaces);
            }
            const build = async (instances: Instance[], surfaces: Surface[]) => building.run(async () => {
                const part = {...payload, document: {...payload.document, instances, surfaces}};
                const iterator = this.populate(part, next, objects, models);
                for (;;) {
                    await yieldToBrowser(signal);
                    if (this.disposed) throw new Error('Visor cerrado.');
                    const buildStarted = performance.now();
                    const item = iterator.next();
                    constructionMilliseconds += performance.now() - buildStarted;
                    if (item.done) break;
                    const object = objects.get(item.value)!;
                    const normal = object.userData.cutawayNormal;
                    if (normal) object.visible = previewCamera.position.clone().sub(target).dot(new T.Vector3(...normal).applyAxisAngle(this.up, object.rotation.y)) >= 0;
                    completed++;
                    this.loadingPreview!.dirty = true;
                    options.progress?.({phase: 'objects', completed, total});
                }
            });
            const selected = payload.resources.filter(resource => payload.preparation?.resources.has(resource.id) || payload.binaries.has(resource.id) || payload.images.has(resource.id));
            const modelOperations = selected.map(async resource => {
                await payload.preparation?.resources.get(resource.id);
                signal.throwIfAborted();
                const bytes = payload.binaries.get(resource.id);
                if (bytes) {
                    const lease = await decode(async () => {
                        await yieldToBrowser(signal);
                        return this.decoded.model(resource, bytes, payload.binaryHashes?.get(resource.id));
                    });
                    leases.push(lease);
                    models.set(resource.id, lease.value);
                }
                await build(instancesByResource.get(resource.id) ?? [], surfacesByResource.get(resource.id) ?? []);
            });
            const decoding = Promise.allSettled(modelOperations.map(operation => operation.catch(error => {
                controller.abort(error);
                throw error;
            }))).then(results => {
                const failed = results.find(result => result.status === 'rejected');
                if (failed?.status === 'rejected') throw failed.reason;
                performance.measure('office:decode-models', {start: started});
            });
            const lighting = (async () => {
                await payload.preparation?.environment;
                signal.throwIfAborted();
                environmentLease = await decode(() => this.decoded.environment(payload.environment));
                previewScene.environment = environmentLease.value.texture;
                this.loadingPreview!.dirty = true;
                performance.measure('office:environment', {start: started});
            })();
            const surfaces = build([], payload.document.surfaces.filter(item => !item.texture));
            const operations = [decoding, lighting, surfaces, payload.preparation?.complete ?? Promise.resolve()];
            const results = await Promise.allSettled(operations.map(operation => operation.catch(error => {
                controller.abort(error);
                throw error;
            })));
            const failed = results.find(result => result.status === 'rejected');
            if (failed?.status === 'rejected') throw failed.reason;
            signal.throwIfAborted();
            if (this.disposed) throw new Error('Visor cerrado.');
            performance.measure('office:scene-construction', {start: started, detail: {synchronousMilliseconds: constructionMilliseconds, objects: completed}});
            options.progress?.({phase: 'prepare', completed: 0, total: 1});
            await yieldToBrowser(signal);
            const compileStarted = performance.now();
            await this.renderer.compileAsync(next, previewCamera, previewScene);
            performance.measure('office:compile-materials', {start: compileStarted});
            signal.throwIfAborted();
            performance.measure('office:prepare-resources', {start: started});
            const environment = environmentLease!.value;
            this.clear();
            this.environment = environment;
            this.modelLeases = leases;
            this.environmentLease = environmentLease;
            this.models = models;
            this.clips.clear();
            for (const item of payload.document.instances) this.clips.set(item.id, models.get(item.resource)!.animations);
            this.scene.environment = environment.texture;
            this.scene.environmentIntensity = payload.document.environment.ambientIntensity ?? .65;
            this.scene.background = new T.Color(payload.document.environment.background);
            this.renderer.toneMappingExposure = payload.document.environment.exposure;
            this.document = payload.document;
            this.payloadSignature = this.signature(payload);
            this.payloadImages = payload.images;
            this.root = next;
            this.objects = objects;
            this.scene.add(next);
            this.grid = new T.GridHelper(span, payload.document.grid.divisions, payload.document.grid.color, payload.document.grid.color);
            // Keep the construction guide below finished floors, including GLB modules.
            this.grid.position.y = -.005;
            this.grid.visible = false;
            next.add(this.grid);
            this.controls.minZoom = payload.document.camera.minZoom;
            this.controls.maxZoom = payload.document.camera.maxZoom;
            this.home();
            options.progress?.({phase: 'ready', completed: total, total});
        } catch (error) {
            payload.preparation?.cancel();
            await payload.preparation?.complete.catch(() => {});
            this.release(next);
            leases.forEach(lease => lease.release());
            environmentLease?.release();
            this.renderer.toneMappingExposure = previousExposure;
            throw error;
        } finally {
            signal.removeEventListener('abort', cancelAssets);
            this.loadingPreview = undefined;
            this.loadingController = undefined;
            this.controls.enabled = true;
            this.dirty = true;
        }
    }

    private resizePreview(document: SceneDocument): void {
        if (!this.loadingPreview) return;
        const width = this.host.clientWidth;
        const height = this.host.clientHeight;
        if (!width || !height) return;
        const camera = this.loadingPreview.camera;
        camera.top = document.camera.span / 2;
        camera.bottom = -camera.top;
        camera.left = -camera.top * width / height;
        camera.right = -camera.left;
        camera.updateProjectionMatrix();
        this.loadingPreview.dirty = true;
    }
    private *populate(payload: ScenePayload, next: T.Group, objects: Map<string, T.Object3D>, models: Map<string, T.Object3D>): Generator<string> {
            for (const item of payload.document.instances) {
                const group = new T.Group();
                group.add(clone(models.get(item.resource)!));
                group.position.set(...item.position);
                group.rotation.y = T.MathUtils.degToRad(item.rotation);
                group.scale.setScalar(item.scale);
                group.userData.cutawayNormal = item.cutawayNormal;
                group.userData.selection = { id: item.id, name: item.name, kind: 'object', position: [...item.position] } satisfies Selection;
                for (const source of item.lights ?? []) {
                    const light = new T.SpotLight(source.color, source.intensity, source.distance, T.MathUtils.degToRad(source.angle), .65, 2);
                    light.userData.nominalIntensity = source.intensity;
                    light.position.set(...source.position);
                    light.target.position.set(...source.target);
                    group.add(light, light.target);
                }
                group.traverse(child => { if (child instanceof T.Mesh) { child.castShadow = true; child.receiveShadow = true; } });
                if (item.control) {
                    const owned: T.MeshStandardMaterial[] = [];
                    group.traverse(child => {
                        if (!(child instanceof T.Mesh)) return;
                        const copy = (material: T.Material) => {
                            if (!(material instanceof T.MeshStandardMaterial) || material.emissive.getHex() === 0) return material;
                            const local = material.clone();
                            local.userData.roomEmission = local.emissiveIntensity;
                            local.userData.roomColor = local.color.clone();
                            owned.push(local); return local;
                        };
                        child.material = Array.isArray(child.material) ? child.material.map(copy) : copy(child.material);
                    });
                    group.userData.roomMaterials = owned;
                    group.userData.room = {kind: item.control.kind, value: item.control.active ? 1 : 0, target: item.control.active ? 1 : 0};
                    this.applyRoom(group);
                }
                objects.set(item.id, group);
                next.add(group);
                yield item.id;
            }
            for (const item of payload.document.surfaces) {
                const appearance = { color: item.color, transparent: item.opacity < 1, opacity: item.opacity, depthWrite: item.opacity === 1 };
                // Uploaded artwork keeps its original sRGB colors instead of
                // being washed out by the office lights and filmic tone mapping.
                const material = item.kind === 'photo'
                    ? new T.MeshBasicMaterial({ ...appearance, toneMapped: false })
                    : new T.MeshStandardMaterial({ ...appearance, roughness: item.roughness });
                // A module can carry its own finish at the same elevation as the
                // supporting floor. Give that finish depth priority without moving
                // geometry, furniture, collision volumes or saved coordinates.
                if (item.kind === 'floor' || (!item.kind && item.size[1] <= .3)) {
                    material.polygonOffset = true;
                    material.polygonOffsetFactor = 2;
                    material.polygonOffsetUnits = 2;
                }
                if (item.texture) {
                    const texture = new T.Texture(payload.images.get(item.texture));
                    texture.needsUpdate = true;
                    texture.colorSpace = T.SRGBColorSpace;
                    texture.wrapS = texture.wrapT = T.RepeatWrapping;
                    texture.repeat.set(...(item.repeat ?? [1, 1]));
                    texture.anisotropy = this.renderer.capabilities.getMaxAnisotropy();
                    material.map = texture;
                    // A replaceable PNG logo must retain its transparent background.
                    if (item.kind === 'photo') { material.transparent = true; material.alphaTest = .02; }
                }
                const mesh = new T.Mesh(new T.BoxGeometry(...item.size), material);
                mesh.position.set(...item.position);
                mesh.rotation.y = T.MathUtils.degToRad(item.rotation ?? 0);
                mesh.receiveShadow = true;
                mesh.castShadow = item.opacity === 1 && item.kind !== 'photo';
                mesh.userData.selection = { id: item.id, name: item.name, kind: 'space', position: [...item.position] } satisfies Selection;
                mesh.userData.cutawayNormal = item.cutawayNormal;
                if (!item.cutawayNormal && item.kind === 'wall') {
                    // Choose the inward face of newly built walls from the scene
                    // center. Store it locally so rotation remains meaningful.
                    const normal = new T.Vector3(...(item.size[0] < item.size[2] ? [1, 0, 0] : [0, 0, 1]));
                    const world = normal.clone().applyAxisAngle(new T.Vector3(0, 1, 0), mesh.rotation.y);
                    const inward = new T.Vector3(...payload.document.camera.target).sub(mesh.position);
                    if (world.dot(inward) < 0) normal.negate();
                    mesh.userData.cutawayNormal = normal.toArray();
                }
                objects.set(item.id, mesh);
                next.add(mesh);
                yield item.id;
            }
    }
    pointer(handler: ((point: Vector) => void) | null, hover?: (point: Vector) => boolean): void {
        this.hoverHandler = hover;
        this.pointHandler = handler;
        this.host.style.cursor = handler ? 'crosshair' : '';
    }
    guide(point: Vector | null, orientation = 0): void {
        if (this.interactionGuide) {
            this.scene.remove(this.interactionGuide);
            this.interactionGuide.dispose();
            this.interactionGuide = undefined;
        }
        if (point) {
            const angle = T.MathUtils.degToRad(orientation);
            this.interactionGuide = new T.ArrowHelper(new T.Vector3(Math.sin(angle), 0, Math.cos(angle)), new T.Vector3(...point), .8, 0xd08027, .2, .15);
            this.scene.add(this.interactionGuide);
        }
        this.dirty = true;
    }
    preview(item: Instance | Surface | null, step: number): void {
        if (this.ghost) {
            this.scene.remove(this.ghost);
            this.ghost.traverse(child => {
                if (child instanceof T.Mesh) (Array.isArray(child.material) ? child.material : [child.material]).forEach(material => material.dispose());
                if (child instanceof T.SkinnedMesh) child.skeleton.dispose();
            });
            if (this.ghost instanceof T.Mesh) this.ghost.geometry.dispose();
            this.ghost = undefined;
        }
        if (item) {
            if ('size' in item) this.ghost = new T.Mesh(new T.BoxGeometry(...item.size), new T.MeshStandardMaterial({ color: item.color, transparent: true, opacity: .55 }));
            else {
                const model = this.models.get(item.resource);
                if (!model) return;
                this.ghost = new T.Group(); this.ghost.add(clone(model)); this.ghost.scale.setScalar(item.scale);
                this.ghost.traverse(child => { if (child instanceof T.Mesh) { const copy = (material: T.Material) => { const result = material.clone(); result.transparent = true; result.opacity = .55; result.depthWrite = false; return result; }; child.material = Array.isArray(child.material) ? child.material.map(copy) : copy(child.material); } });
            }
            this.ghost.position.set(...item.position);
            this.ghost.rotation.y = T.MathUtils.degToRad(item.rotation ?? 0);
            this.ghost.visible = false;
            this.ghostStep = step;
            this.scene.add(this.ghost);
        }
        this.dirty = true;
    }
    private signature(payload: ScenePayload): string {
        return JSON.stringify([payload.document, payload.resources.map(resource => [resource.id, resource.sha256, resource.pivot, resource.clips])]);
    }

    async update(payload: ScenePayload): Promise<void> {
        const signature = this.signature(payload);
        if (signature === this.payloadSignature && payload.images === this.payloadImages) return;
        this.contacts.clear();
        this.animate(null);
        for (const resource of payload.resources) {
            if (this.models.has(resource.id) || !payload.binaries.has(resource.id)) continue;
            const lease = await this.decoded.model(resource, payload.binaries.get(resource.id)!, payload.binaryHashes?.get(resource.id));
            this.modelLeases.push(lease);
            this.models.set(resource.id, lease.value);
        }
        const next = new T.Group(), objects = new Map<string, T.Object3D>();
        try {
            for (const _ of this.populate(payload, next, objects, this.models)) {
                await yieldToBrowser();
                if (this.disposed) throw new Error('Visor cerrado.');
            }
            for (const item of payload.document.instances) this.clips.set(item.id, this.models.get(item.resource)!.animations);
        }
        catch (error) { objects.forEach(object => { if (object instanceof T.Mesh) this.release(object); }); throw error; }
        this.select(null);
        this.objects.forEach(object => { for (const material of object.userData.roomMaterials ?? []) material.dispose(); this.root.remove(object); if (object instanceof T.Mesh) this.release(object); else object.traverse(child => { if (child instanceof T.SkinnedMesh) child.skeleton.dispose(); }); });
        for (const object of [...next.children]) this.root.add(object);
        this.objects = objects;
        this.document = payload.document;
        const activeIds = new Set(payload.document.instances.map(item => item.id));
        for (const id of this.clips.keys()) if (!activeIds.has(id)) this.clips.delete(id);
        this.payloadSignature = signature;
        this.payloadImages = payload.images;
        this.updateCutaway();
        this.dirty = true;
    }
    animate(poses: RuntimePose[] | null, playback?: RuntimePlayback): void {
        this.playback = playback;
        // Remove procedural bone offsets before stopping mixers. Restoring them
        // afterwards would reapply the last seated/work pose to a stopped actor.
        this.contacts.restore();
        for(const [id,hinge] of this.doorHinges){
            if(this.objects.get(id)!==hinge.owner){this.doorHinges.delete(id);continue;}
            hinge.target=poses?.find(p=>p.id===id)?.open?-Math.PI/2:0;
        }
        for(const pose of poses??[]) if(pose.open!==undefined&&!this.doorHinges.has(pose.id)){
            const owner=this.objects.get(pose.id);if(!owner)continue;
            const leaf=owner.getObjectByName('Hoja_de_puerta')??owner.getObjectByName('Hoja de puerta');
            if(!(leaf instanceof T.Mesh))continue;
            owner.updateWorldMatrix(true,true);leaf.geometry.computeBoundingBox();
            const box=leaf.geometry.boundingBox!.clone().applyMatrix4(owner.matrixWorld.clone().invert().multiply(leaf.matrixWorld));
            const pivot=new T.Group();pivot.position.set(box.min.x,0,(box.min.z+box.max.z)/2);owner.add(pivot);pivot.updateWorldMatrix(true,false);
            const pieces:T.Mesh[]=[];owner.traverse(node=>{if(node instanceof T.Mesh&&!/jamba|dintel/i.test(node.name))pieces.push(node);});
            for(const mesh of pieces)pivot.attach(mesh);
            this.doorHinges.set(pose.id,{pivot,target:pose.open?-Math.PI/2:0,owner});
        }
        for (const [mesh, screen] of this.deviceScreens) if (!poses?.some(p=>p.id===screen.id && p.deviceMode===screen.mode)) {
            mesh.material=screen.original; screen.material.dispose();screen.texture.dispose();this.deviceScreens.delete(mesh);
        }
        for (const pose of poses ?? []) if (pose.deviceMode) this.objects.get(pose.id)?.traverse(node=>{
            if (!(node instanceof T.Mesh) || !/pantalla/i.test(node.name) || this.deviceScreens.has(node)) return;
            const canvas=document.createElement('canvas');canvas.width=512;canvas.height=288;
            const c=canvas.getContext('2d')!;
            c.fillStyle=pose.deviceMode==='play'?'#13263d':'#5585a1';c.fillRect(0,0,512,288);
            if(pose.deviceMode==='tv') {
                c.fillStyle='#e9d397';c.beginPath();c.arc(385,75,32,0,Math.PI*2);c.fill();
                for(let n=0;n<3;n++){c.fillStyle=['#345963','#27454d','#1a353b'][n];c.beginPath();c.moveTo(-60,288);c.lineTo(100+n*170,95+n*22);c.lineTo(620,288);c.fill();}
            } else {
                c.strokeStyle='#246c89';for(let n=0;n<10;n++){c.beginPath();c.moveTo(n*58,0);c.lineTo(n*58,288);c.stroke();}
                c.fillStyle='#66dbc7';c.fillRect(180,110,32,32);c.fillStyle='#eac878';c.fillRect(340,60,18,18);
            }
            c.fillStyle='#ffffff';c.font='600 24px "Segoe UI",sans-serif';c.fillText(pose.deviceMode==='play'?'NAGAIRA PLAY':'NAGAIRA TV',24,260);
            const texture=new T.CanvasTexture(canvas);texture.colorSpace=T.SRGBColorSpace;
            const material=new T.MeshStandardMaterial({map:texture,emissiveMap:texture,emissive:0xffffff,emissiveIntensity:.55,roughness:.4});
            this.deviceScreens.set(node,{id:pose.id,original:node.material,material,texture,mode:pose.deviceMode!});node.material=material;
        });
        const active = new Set(poses?.map(p => p.id) ?? []);
        this.mixers.forEach((value, id) => { if (!active.has(id)) { value.mixer.stopAllAction(); value.mixer.uncacheRoot(value.mixer.getRoot()); this.mixers.delete(id); } });
        this.badges.forEach((sprite, id) => { if (!active.has(id)) { sprite.removeFromParent(); sprite.material.map?.dispose(); sprite.material.dispose(); this.badges.delete(id); } });
        if (!poses) {
            for (const item of this.document?.instances ?? []) {
                const object = this.objects.get(item.id); if (!object) continue;
                object.position.set(...item.position); object.rotation.y = T.MathUtils.degToRad(item.rotation);
                object.visible = item.enabled !== false;
                object.userData.selection.position = [...item.position];
            }
        }
        const received = performance.now();
        const duration = this.lastPoseAt ? T.MathUtils.clamp(received-this.lastPoseAt, 100, 1200) : 750;
        this.lastPoseAt = poses ? received : 0;
        this.motion.clear();
        for (const pose of poses ?? []) {
            const object = this.objects.get(pose.id);
            if (object) {
                let route: T.Vector3[] | undefined;
                if (pose.sampleDuration !== undefined) {
                    // Buffered authoritative positions include the corresponding action.
                    route = undefined;
                } else if (pose.locomotion && pose.route?.length && pose.position) {
                    const points = [new T.Vector3(...pose.position), ...pose.route.map(p=>new T.Vector3(...p))];
                    // A response may describe a segment already traversed locally. Keep the remaining path.
                    let closest=Infinity, segment=0;
                    for(let i=0;i<points.length-1;i++) {
                        const projected=new T.Line3(points[i],points[i+1]).closestPointToPoint(object.position,true,new T.Vector3());
                        const distance=projected.distanceToSquared(object.position);
                        if(distance<closest){closest=distance;segment=i;}
                    }
                    route=points.slice(segment+1);
                } else if (pose.locomotion && pose.position) route=[new T.Vector3(...pose.position)];
                let path: { points: T.Vector3[]; lengths: number[]; total: number } | undefined;
                if (pose.confirmedRoute && pose.confirmedRoute.length > 1) {
                    const points = pose.confirmedRoute.map(point => new T.Vector3(...point));
                    const lengths = [0];
                    for (let index = 1; index < points.length; index++) {
                        lengths.push(lengths[index - 1] + points[index].distanceTo(points[index - 1]));
                    }
                    path = { points, lengths, total: lengths[lengths.length - 1] };
                }
                this.motion.set(pose.id, {
                    from: pose.sourcePosition ? new T.Vector3(...pose.sourcePosition) : object.position.clone(),
                    rotation: pose.sourceRotation === undefined ? object.quaternion.clone() : new T.Quaternion().setFromAxisAngle(this.up, T.MathUtils.degToRad(pose.sourceRotation)),
                    start: pose.sampleStart ?? received,
                    duration: pose.sampleDuration ?? duration,
                    route,
                    path
                });
            }
        }
        this.poses = poses ?? [];
        this.poseById.clear();
        for (const pose of this.poses) this.poseById.set(pose.id, pose);
        for (const pose of this.poses) {
            const object = this.objects.get(pose.id); if (!object) continue;
            object.visible = !pose.hidden;
            if (!pose.walkClip && !pose.locomotion) this.playAnimation(pose.id, object, pose.clip, pose.loop);
            if (!pose.badge) {
                const badge = this.badges.get(pose.id);
                badge?.removeFromParent(); badge?.material.map?.dispose(); badge?.material.dispose(); this.badges.delete(pose.id);
            }
            if (pose.badge && this.badges.get(pose.id)?.userData.text !== pose.badge) {
                const previous = this.badges.get(pose.id); previous?.removeFromParent(); previous?.material.map?.dispose(); previous?.material.dispose();
                const canvas = document.createElement('canvas'); canvas.width = 512; canvas.height = 96;
                const context = canvas.getContext('2d')!; context.fillStyle = pose.color ?? '#35463d'; context.fillRect(0, 0, 512, 96); context.fillStyle = '#fff'; context.font = '24px "Segoe UI", sans-serif'; context.textAlign = 'center'; context.fillText(pose.badge.slice(0, 38), 256, 57);
                const texture = new T.CanvasTexture(canvas); texture.colorSpace = T.SRGBColorSpace;
                const sprite = new T.Sprite(new T.SpriteMaterial({map: texture, depthTest: false})); sprite.scale.set(1.6 / object.scale.x, .3 / object.scale.x, 1); sprite.position.y = 2.1 / object.scale.x; sprite.userData.text = pose.badge;
                object.add(sprite); this.badges.set(pose.id, sprite);
            }
        }
        this.dirty = true;
    }
    private animationClip(id: string, name: string): T.AnimationClip | undefined {
        const clips = this.clips.get(id);
        if (!clips) return;
        let index = this.clipIndexes.get(clips);
        if (!index) {
            index = new Map();
            for (const clip of clips) if (!index.has(clip.name)) index.set(clip.name, clip);
            this.clipIndexes.set(clips, index);
        }
        return index.get(name);
    }

    private playAnimation(id: string, object: T.Object3D, name: string, loop: boolean, speed = 1): void {
        const current = this.mixers.get(id);
        const clip = this.animationClip(id, name);
        if (!clip) return;
        const mixer = current?.mixer ?? new T.AnimationMixer(object);
        const action = mixer.clipAction(clip);
        if (!current || current.clip !== name || current.loop !== loop) {
            action.setLoop(loop ? T.LoopRepeat : T.LoopOnce, loop ? Infinity : 1);
            action.clampWhenFinished = !loop;
            action.reset().setEffectiveWeight(1).play();
            const previous = current && this.animationClip(id, current.clip);
            if (previous && previous !== clip) action.crossFadeFrom(mixer.clipAction(previous), .2, false);
            this.mixers.set(id, {mixer, clip:name, loop});
        }
        action.setEffectiveTimeScale(speed);
    }
    private resize(): void {
        const width = this.host.clientWidth, height = this.host.clientHeight;
        if (!width || !height) return;
        const span = this.document?.camera.span ?? 14;
        const bounds = new T.Box3();
        this.objects.forEach(object => bounds.expandByObject(object));
        const size = bounds.isEmpty() ? new T.Vector3(span, 0, 0) : bounds.getSize(new T.Vector3());
        const horizontalSpan = (size.x + size.z) / Math.sqrt(2) * 1.1;
        const halfHeight = Math.max(span / 2, horizontalSpan / 2 * height / width);
        this.camera.top = halfHeight;
        this.camera.bottom = -halfHeight;
        this.camera.left = -halfHeight * width / height;
        this.camera.right = halfHeight * width / height;
        this.camera.updateProjectionMatrix();
        this.renderer.setSize(width, height);
        if (this.loadingPreview) this.resizePreview(this.loadingPreview.document);
        this.dirty = true;
    }
    private updateCutaway(): void {
        const direction = this.camera.position.clone().sub(this.controls.target);
        this.objects.forEach(object => {
            const normal = object.userData.cutawayNormal;
            if (normal) object.visible = direction.dot(new T.Vector3(...normal).applyAxisAngle(new T.Vector3(0, 1, 0), object.rotation.y)) >= 0;
        });
        this.selection.visible = !!this.selectedObject?.visible;
    }
    home(): void {
        if (!this.document) return;
        const { target, distance } = this.document.camera;
        this.controls.target.set(...target);
        this.camera.position.copy(this.controls.target).add(new T.Vector3(...(this.document.camera.direction ?? [1, 1, 1]) as Vector).normalize().multiplyScalar(distance));
        this.camera.zoom = 1;
        this.controls.update();
        // A restored scene can reuse the camera pose, so OrbitControls emits no
        // change event. Apply visibility to the newly created objects anyway.
        this.updateCutaway();
        this.resize();
    }
    rotate(direction: number): void {
        const offset = this.camera.position.clone().sub(this.controls.target).applyAxisAngle(new T.Vector3(0, 1, 0), direction * Math.PI / 2);
        this.camera.position.copy(this.controls.target).add(offset);
        this.controls.update();
        this.dirty = true;
    }
    zoom(factor: number): void {
        this.camera.zoom = T.MathUtils.clamp(this.camera.zoom * factor, this.controls.minZoom, this.controls.maxZoom);
        this.camera.updateProjectionMatrix();
        this.dirty = true;
    }
    showGrid(visible: boolean): void { if (this.grid) this.grid.visible = visible; this.dirty = true; }
    select(id: string | null): void {
        const object = id ? this.objects.get(id) : undefined;
        this.selectedObject = object;
        this.selection.visible = !!object?.visible;
        if (object) this.selection.setFromObject(object);
        this.onSelection(object?.userData.selection ?? null);
        this.dirty = true;
    }
    private release(root: T.Object3D): void {
        const geometries = new Set<T.BufferGeometry>(), materials = new Set<T.Material>(), textures = new Set<T.Texture>();
        root.traverse(object => {
            if (object instanceof T.SkinnedMesh) object.skeleton.dispose();
            if (object instanceof T.Mesh || object instanceof T.LineSegments) {
                geometries.add(object.geometry);
                for (const material of Array.isArray(object.material) ? object.material : [object.material]) {
                    materials.add(material);
                    for (const value of Object.values(material)) if (value instanceof T.Texture) textures.add(value);
                }
            }
            if (object instanceof T.DirectionalLight) object.shadow.dispose();
        });
        textures.forEach(texture => { if (!this.decoded.owns(texture)) texture.dispose(); });
        materials.forEach(material => { if (!this.decoded.owns(material)) material.dispose(); });
        geometries.forEach(geometry => { if (!this.decoded.owns(geometry)) geometry.dispose(); });
    }
    private clear(): void {
        this.contacts.clear();
        this.animate(null);
        this.preview(null, .5);
        this.guide(null);
        this.select(null);
        this.scene.remove(this.root);
        this.release(this.root);
        this.scene.environment = null;
        this.environmentLease?.release();
        this.environmentLease = undefined;
        this.environment = undefined;
        this.modelLeases.forEach(lease => lease.release());
        this.modelLeases = [];
        this.models.clear();
        this.objects.clear();
        this.clips.clear();
        this.payloadSignature = '';
        this.payloadImages = undefined;
    }
    dispose(): void {
        this.contacts.dispose();
        this.disposed = true;
        this.loadingController?.abort();
        this.renderer.setAnimationLoop(null);
        this.observer.disconnect();
        this.controls.dispose();
        this.renderer.domElement.removeEventListener('pointerdown', this.pointerDown);
        this.renderer.domElement.removeEventListener('pointerup', this.pointerUp);
        this.renderer.domElement.removeEventListener('pointermove', this.pointerMove);
        this.renderer.domElement.removeEventListener('webglcontextlost', this.onContextLost);
        this.clear();
        this.selection.geometry.dispose();
        (this.selection.material as T.Material).dispose();
        this.decoded.dispose();
        this.renderer.dispose();
        this.renderer.domElement.remove();
    }
}
