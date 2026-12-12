import type { ActorConfiguration, Resource, RuntimePlayback, RuntimePose, SceneDocument, Selection, Vector } from './scene';
export interface ActorState { id: string; instanciaId: string; agenteId: string | null; nombre: string; posicion: {x: number; y: number; z: number}; orientacion: number; clip: string; estado: string; detalle: string; objetoId: string | null; puestoId?: string | null; caminar?: string; reposo?: string; ruta?: {x:number;y:number;z:number}[]; velocidad?: number; llevaTaza?: boolean; destinoPasoId?: string | null; bucle?: boolean; oculto?: boolean; desplazamientoY?: number; }
export interface AgentState { id: string; nombre: string; ejecucionId: string | null; estado: string | null; fechaHoraInicio: string | null; }
export interface PlaybackConfiguration {
    ventanaEstimacionMilisegundos: number;
    toleranciaJitter: number;
    correccionMaximaVelocidad: number;
    umbralCorreccionMilisegundos: number;
}
export interface PlaybackLimits {
    reproduccion?: PlaybackConfiguration;
    intervaloSondeoMilisegundos: number;
    historialCuadrosMilisegundos: number;
    maxCuadrosRetenidos: number;
    intervaloPublicacionMilisegundos: number;
}
export interface AmbientStep {
    horaServidor: string;
    actores: ActorState[];
    objetos: AmbientFrame['objetos'];
    secuenciaProtocolo?: string;
}
export interface AmbientFrame {
    limitesReproduccion?: PlaybackLimits;
    generacion?: string;
    secuenciaProtocolo?: string;
    resincronizar?: boolean;
    secuencia?: AmbientStep[];
    sesionId: string;
    revisionId: string;
    estado: string;
    horaServidor: string;
    actores: ActorState[];
    objetos: { instanciaId: string; clip: string; abierto: boolean; deviceMode?: 'tv' | 'play' }[];
    agentes: AgentState[];
}
export interface AmbientRuntimeStatus {
    estado: string;
    estadoAnfitrion: string;
    permiteReproduccion: boolean;
    motivo: string | null;
}
export interface AmbientRepository {
    runtimeStatus?(office: string): AmbientRuntimeStatus | undefined;
    onRuntimeStatus?(listener: (office: string, status: AmbientRuntimeStatus) => void): () => void;
    state(office: string): Promise<AmbientFrame | null>;
    start(office: string, revision: string): Promise<AmbientFrame | null>;
    stop(office: string): Promise<AmbientFrame | null>;
    order(office: string, actor: string, object: string | null, action: string | null, cancel: boolean): Promise<AmbientFrame | null>;
    agents(office: string): Promise<AgentState[]>;
    pollInterval?(office: string): number | undefined;
    release?(office: string): void;
}
export interface AmbientWorkspace {
    syncBehavior(document: SceneDocument): void;
    capture(): SceneDocument;
    resources(): Resource[];
    dirty(): boolean;
    poses(poses: RuntimePose[] | null, playback?: RuntimePlayback): void;
    configureActor(id: string, actor: ActorConfiguration): Promise<boolean>;
    onSelection(handler: (selection: Selection | null) => void): void;
}
export function framePoses(frame: AmbientFrame, showLabels = false): RuntimePose[] {
    return [...frame.actores.map(actor => {
        const agent = frame.agentes.find(a => a.id === actor.agenteId);
        const state = agent?.estado;
        return {id: actor.instanciaId, position: [actor.posicion.x, actor.posicion.y + (actor.desplazamientoY ?? 0), actor.posicion.z] as Vector, rotation: actor.orientacion, clip: actor.clip, locomotion: actor.clip === (actor.caminar ?? 'walk'), idleClip: actor.reposo ?? 'idle', walkClip: actor.caminar ?? 'walk', route: actor.ruta?.map(p=>[p.x,p.y,p.z] as Vector), speed:actor.velocidad, carryCup:actor.llevaTaza, cupSourceId:actor.objetoId ?? undefined, interactionId:actor.destinoPasoId ?? actor.objetoId ?? undefined, loop: actor.bucle ?? actor.estado !== 'INTERACTUANDO', hidden: actor.oculto, badge: showLabels ? actor.nombre + ' \u00b7 ' + (agent ? state ?? 'Sin ejecuciones' : 'Ambiental') : undefined, color: '#176b56'};
    }), ...frame.objetos.map(object => ({id: object.instanciaId, clip: object.clip, loop: false, deviceMode: object.deviceMode, open: object.abierto}))];
}

export class AmbientRequestError extends Error {
    constructor(message: string, readonly status: number) {
        super(message);
    }

    get recoverable(): boolean {
        return this.status === 408 || this.status === 429 || this.status >= 500;
    }
}
