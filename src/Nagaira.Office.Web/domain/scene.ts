export type Vector = [number, number, number];
export interface SpatialBox { min: Vector; max: Vector; }
export interface Resource { optimized?: {originalSha256: string; sha256: string; uri: string; bytes: number}; id: string; name?: string; uri: string; sha256: string; scope: 'GLOBAL' | 'OFICINA'; officeId?: string; pivot: Vector; bounds?: { min: Vector; max: Vector }; clips?: string[]; type?: string; space?: { schema: 1; colliders: SpatialBox[]; floors: SpatialBox[] }; }
export interface InteractionStep { kind: 'WAIT' | 'ACTOR_CLIP' | 'OBJECT_CLIP' | 'SET_STATE' | 'MOVE_LOCAL'; clip: string; duration: number; point?: Vector; open?: boolean; loop?: boolean; offsetY?: number; hidden?: boolean; targetId?: string; carryCup?: boolean; }
export interface ActorConfiguration { jobTitle?: string; agentId: string | null; workplaceId: string | null; idleClip: string; walkClip: string; radius: number; speed: number; autonomous: boolean; }
export interface Interaction { id: string; name: string; point: Vector; orientation: number; actorResource: string; group: string; conditions: ('SLOT_FREE' | 'REACHABLE' | 'OBJECT_ENABLED')[]; steps: InteractionStep[]; deviceId?: string; deviceMode?: 'tv' | 'play'; }
export interface ObjectLight { position: Vector; target: Vector; color: string; intensity: number; distance: number; angle: number; }
export interface RoomControl { zone: string; kind: 'light' | 'blind'; active: boolean; }
export interface Instance { control?: RoomControl; cutawayNormal?: Vector; id: string; name: string; resource: string; position: Vector; rotation: number; scale: number; interactions?: Interaction[]; actor?: ActorConfiguration; enabled?: boolean; lights?: ObjectLight[]; }
export interface RuntimePose { confirmedRoute?: Vector[]; sourcePosition?: Vector; sourceRotation?: number; sampleStart?: number; sampleDuration?: number; id: string; locomotion?: boolean; idleClip?: string; walkClip?: string; route?: Vector[]; speed?: number; carryCup?: boolean; interactionId?: string; cupSourceId?: string; hidden?: boolean; open?: boolean; deviceMode?: 'tv' | 'play'; position?: Vector; rotation?: number; clip: string; loop: boolean; badge?: string; color?: string; }
export interface Surface { id: string; name: string; size: Vector; position: Vector; color: string; roughness: number; opacity: number; texture?: string; repeat?: [number, number]; cutawayNormal?: Vector; rotation?: number; kind?: 'floor' | 'wall' | 'photo'; }
export interface SceneDocument {
    schemaVersion: 1;
    name: string;
    environment: { background: string; hdr: string; exposure: number; sun: Vector; intensity: number; ambientIntensity?: number };
    camera: { target: Vector; distance: number; span: number; minZoom: number; maxZoom: number; direction?: Vector };
    grid: { size: number; divisions: number; color: string };
    surfaces: Surface[];
    instances: Instance[];
}
export interface GraphicsConfiguration {
    maxBytesCache: number;
    maxDescargasConcurrentes: number;
    maxDecodificacionesConcurrentes: number;
}
export interface SceneLoadProgress {
    phase: 'download' | 'prepare' | 'objects' | 'ready';
    completed: number;
    total: number;
}
export interface SceneLoadOptions {
    progressive?: boolean;
    signal?: AbortSignal;
    progress?: (progress: SceneLoadProgress) => void;
}
export interface ScenePreparation {
    resources: ReadonlyMap<string, Promise<void>>;
    environment: Promise<void>;
    complete: Promise<void>;
    decode<T>(work: () => Promise<T>): Promise<T>;
    cancel(): void;
}
export interface ScenePayload { binaryHashes?: Map<string, string>; preparation?: ScenePreparation; recursosGraficos?: GraphicsConfiguration; document: SceneDocument; resources: Resource[]; binaries: Map<string, ArrayBuffer>; images: Map<string, ImageBitmap>; environment: ArrayBuffer; }
export interface Selection { id: string; name: string; kind: 'object' | 'space'; position: Vector; }
export interface RuntimeFrameObservation {
    time: number;
    movedActorId?: string;
}
export interface RuntimePlayback {
    epoch?: number;
    time?: number;
    paused: boolean;
    rate: number;
    onRendered?: (frame: RuntimeFrameObservation) => boolean;
}
export interface SceneRenderer {
    roomControls(document: SceneDocument): void;
    animate(poses: RuntimePose[] | null, playback?: RuntimePlayback): void;
    load(payload: ScenePayload, options?: SceneLoadOptions): Promise<void>;
    update(payload: ScenePayload): Promise<void>;
    pointer(handler: ((point: Vector) => void) | null, hover?: (point: Vector) => boolean): void;
    preview(item: Instance | Surface | null, step: number): void;
    guide(point: Vector | null, orientation?: number): void;
    home(): void;
    rotate(direction: number): void;
    zoom(factor: number): void;
    showGrid(visible: boolean): void;
    select(id: string | null): void;
    dispose(): void;
}
export interface SceneRepository { load(uri: string, signal: AbortSignal, options?: SceneLoadOptions): Promise<ScenePayload>; }

export function validateScene(value: unknown, resources: Resource[]): SceneDocument {
    const d = value as SceneDocument;
    const vector = (v: unknown): v is Vector => Array.isArray(v) && v.length === 3 && v.every(Number.isFinite);
    const positive = (v: number) => Number.isFinite(v) && v > 0;
    if (!d || d.schemaVersion !== 1 || typeof d.name !== 'string' || !Array.isArray(d.instances) || !Array.isArray(d.surfaces)) throw new Error('Documento de escena incompatible.');
    if (!d.camera || !vector(d.camera.target) || !positive(d.camera.span) || !positive(d.camera.distance) || !positive(d.camera.minZoom) || d.camera.maxZoom < d.camera.minZoom) throw new Error('Camara invalida.');
    if (!d.environment || !vector(d.environment.sun) || !positive(d.environment.exposure) || !positive(d.environment.intensity)) throw new Error('Iluminacion invalida.');
    if (!d.grid || !positive(d.grid.size) || !Number.isInteger(d.grid.divisions) || d.grid.divisions <= 0) throw new Error('Cuadricula invalida.');
    const ids = new Set<string>();
    const resourceIds = new Set(resources.map(r => r.id));
    if (d.camera.direction && (!vector(d.camera.direction) || Math.hypot(...d.camera.direction) < .01)) throw new Error('Direccion de camara invalida.');
    if (d.environment.ambientIntensity !== undefined && (!Number.isFinite(d.environment.ambientIntensity) || d.environment.ambientIntensity < 0 || d.environment.ambientIntensity > 5)) throw new Error('Ambiente invalido.');
    for (const item of d.instances) if (item.control && (typeof item.control.zone !== 'string' || !item.control.zone.trim() || item.control.zone.length > 100 || !['light', 'blind'].includes(item.control.kind) || typeof item.control.active !== 'boolean')) throw new Error('Control de ambiente invalido.');
    let lightCount = 0;
    for (const item of d.instances) if (item.lights) {
        if (!Array.isArray(item.lights) || item.lights.length > 8 || (lightCount += item.lights.length) > 24) throw new Error('Demasiadas luces.');
        for (const light of item.lights) if (!vector(light.position) || !vector(light.target) || !/^#[0-9a-f]{6}$/i.test(light.color) || !positive(light.intensity) || light.intensity > 1000 || !positive(light.distance) || light.distance > 100 || !positive(light.angle) || light.angle > 90) throw new Error('Luz invalida.');
    }
    for (const item of [...d.instances, ...d.surfaces]) {
        if (typeof item.id !== 'string' || !item.id || ids.has(item.id) || typeof item.name !== 'string' || !vector(item.position)) throw new Error('Instancia invalida o duplicada.');
        if (item.cutawayNormal && (!vector(item.cutawayNormal) || item.cutawayNormal[1] !== 0 || Math.hypot(...item.cutawayNormal) < .001)) throw new Error('Direccion de pared invalida: ' + item.name);
        ids.add(item.id);
    }
    for (const item of d.instances) if (!resourceIds.has(item.resource) || !positive(item.scale) || !Number.isFinite(item.rotation)) throw new Error('Recurso o transformacion invalida: ' + item.name);
    for (const item of d.surfaces) if (!vector(item.size) || !item.size.every(positive) || !Number.isFinite(item.opacity) || item.opacity < 0 || item.opacity > 1 || !Number.isFinite(item.roughness) || item.roughness < 0 || item.roughness > 1 || (item.cutawayNormal && !vector(item.cutawayNormal))) throw new Error('Superficie invalida: ' + item.name);
    return d;
}
