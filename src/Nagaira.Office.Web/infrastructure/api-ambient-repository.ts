import { AmbientRequestError } from '../domain/ambient';
import type { AmbientRepository, AmbientFrame, AgentState, AmbientRuntimeStatus, PlaybackLimits } from '../domain/ambient';

interface Protocol {
    version: number;
    activo: boolean;
}

interface Context extends PlaybackLimits {
    revisionId: string;
    versionConfiguracion: string;
    sesionId: string | null;
    generacion: string | null;
    intervaloSondeoMilisegundos: number;
    historialCuadrosMilisegundos: number;
    maxCuadrosRetenidos: number;
    intervaloPublicacionMilisegundos: number;
}

interface Cursor {
    generacion: string;
    secuencia: string;
}

interface Publication {
    cursor: Cursor;
    instanteSimulacion: string;
    cuadroJson: string;
}

interface Frames extends AmbientRuntimeStatus {
    requiereResincronizacion: boolean;
    cuadros: Publication[];
}

interface Command {
    claveIdempotencia: string;
    estado: 'PENDIENTE' | 'CONFIRMADO' | 'RECHAZADO';
    errorCodigo: string | null;
    errorDetalle: string | null;
}

interface Pending {
    signature: string;
    body: {
        claveIdempotencia: string;
        operacion: string;
        revisionId: string;
        versionConfiguracion: string;
        sesionId: string | null;
        generacion: string | null;
        parametros: unknown;
    };
}

export class ApiAmbientRepository implements AmbientRepository {
    private protocol?: Promise<Protocol>;
    private readonly statuses = new Map<string, AmbientRuntimeStatus>();
    private readonly statusListeners = new Set<(office: string, status: AmbientRuntimeStatus) => void>();
    private readonly contexts = new Map<string, Context>();
    private readonly cursors = new Map<string, Cursor>();
    private readonly frames = new Map<string, AmbientFrame>();
    private readonly pending = new Map<string, Pending>();
    private readonly stateRequests = new Map<string, Promise<AmbientFrame | null>>();
    private readonly operations = new Map<string, { signature: string; promise: Promise<AmbientFrame | null> }>();
    private readonly controllers = new Map<string, AbortController>();

    constructor(private readonly endpoint: string) {}

    runtimeStatus(office: string): AmbientRuntimeStatus | undefined {
        return this.statuses.get(office);
    }

    onRuntimeStatus(listener: (office: string, status: AmbientRuntimeStatus) => void): () => void {
        this.statusListeners.add(listener);
        return () => this.statusListeners.delete(listener);
    }

    private setStatus(office: string, status: AmbientRuntimeStatus): void {
        this.statuses.set(office, status);
        for (const listener of this.statusListeners) {
            listener(office, status);
        }
    }

    private signal(office: string): AbortSignal {
        let controller = this.controllers.get(office);
        if (!controller) {
            controller = new AbortController();
            this.controllers.set(office, controller);
        }
        return controller.signal;
    }

    release(office: string): void {
        this.controllers.get(office)?.abort();
        this.controllers.delete(office);
        this.cursors.delete(office);
        this.stateRequests.delete(office);
    }

    pollInterval(office: string): number | undefined {
        return this.contexts.get(office)?.intervaloSondeoMilisegundos;
    }

    private async request<T>(path: string, body?: unknown, signal?: AbortSignal): Promise<T> {
        const response = await fetch(this.endpoint + path, {
            cache: 'no-store',
            signal,
            ...(body === undefined ? {} : {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'X-Nagaira-Request': '1' },
                body: JSON.stringify(body)
            })
        });
        if (!response.ok) {
            const error = await response.json().catch(() => ({}));
            throw new AmbientRequestError(error.detail ?? error.title ?? `No se pudo completar la actividad (${response.status}).`, response.status);
        }
        return response.json();
    }

    private negotiated(): Promise<Protocol> {
        this.protocol ??= this.request<Protocol>('/protocolo').catch(error => {
            this.protocol = undefined;
            if (error instanceof AmbientRequestError && error.status === 404) {
                return { version: 1, activo: false };
            }
            throw error;
        });
        return this.protocol;
    }

    private async context(office: string, signal: AbortSignal): Promise<Context> {
        try {
            const context = await this.request<Context>(`/${office}/contexto-runtime`, undefined, signal);
            this.contexts.set(office, context);
            return context;
        } catch (error) {
            if (error instanceof TypeError || error instanceof AmbientRequestError && error.recoverable) {
                try {
                    this.accept(office, await this.request<Frames>(`/${office}/cuadros`, undefined, signal));
                } catch {
                    if (!signal.aborted) this.disconnected(office);
                }
            }
            throw error;
        }
    }

    private disconnected(office: string): void {
        this.setStatus(office, {
            estado: 'SIN_CONEXION',
            estadoAnfitrion: 'DESCONOCIDO',
            permiteReproduccion: this.statuses.get(office)?.permiteReproduccion ?? false,
            motivo: 'Conexi?n interrumpida. Se reproducen los cuadros confirmados disponibles.'
        });
    }

    state(office: string): Promise<AmbientFrame | null> {
        const existing = this.stateRequests.get(office);
        if (existing) {
            return existing;
        }
        const promise = this.readState(office).finally(() => {
            if (this.stateRequests.get(office) === promise) {
                this.stateRequests.delete(office);
            }
        });
        this.stateRequests.set(office, promise);
        return promise;
    }

    private async readState(office: string): Promise<AmbientFrame | null> {
        if (!(await this.negotiated()).activo) {
            this.statuses.delete(office);
            return this.request('/' + office, undefined, this.signal(office));
        }
        const signal = this.signal(office);
        const cursor = this.cursors.get(office);
        const query = cursor ? '?' + new URLSearchParams({ generacion: cursor.generacion, secuencia: cursor.secuencia }) : '';
        let result: Frames;
        try {
            result = await this.request<Frames>(`/${office}/cuadros${query}`, undefined, signal);
        } catch (error) {
            if (!signal.aborted && (error instanceof TypeError || error instanceof AmbientRequestError && error.recoverable)) {
                this.disconnected(office);
            }
            throw error;
        }
        signal.throwIfAborted();
        const frame = this.accept(office, result);
        if (!this.contexts.has(office) && result.estadoAnfitrion !== 'RECUPERANDO') {
            await this.context(office, signal);
        }
        return frame ? { ...frame, limitesReproduccion: this.contexts.get(office) } : null;
    }

    private accept(office: string, response: Frames): AmbientFrame | null {
        const previousStatus = this.statuses.get(office);
        const status: AmbientRuntimeStatus = {
            estado: response.estado,
            estadoAnfitrion: response.estadoAnfitrion,
            permiteReproduccion: response.permiteReproduccion,
            motivo: response.motivo
        };
        this.setStatus(office, status);
        const previous = this.cursors.get(office);
        const accepted: { frame: AmbientFrame; cursor: Cursor }[] = [];
        let cursor = response.requiereResincronizacion ? undefined : previous;
        let reset = response.requiereResincronizacion
            || previousStatus?.permiteReproduccion === false && response.permiteReproduccion;
        for (const item of response.cuadros) {
            const sequence = BigInt(item.cursor.secuencia);
            if (cursor?.generacion === item.cursor.generacion && sequence <= BigInt(cursor.secuencia)) {
                continue;
            }
            if (cursor && cursor.generacion !== item.cursor.generacion) {
                accepted.length = 0;
                reset = true;
            } else if (cursor && sequence !== BigInt(cursor.secuencia) + 1n) {
                reset = true;
            }
            const frame = JSON.parse(item.cuadroJson) as AmbientFrame;
            if (!Number.isFinite(Date.parse(frame.horaServidor)) || !Array.isArray(frame.actores) || !Array.isArray(frame.objetos)) {
                throw new Error('El servidor devolvio un cuadro ambiental invalido.');
            }
            cursor = item.cursor;
            accepted.push({ frame, cursor });
        }
        const last = accepted.at(-1);
        if (last) {
            const frame: AmbientFrame = {
                ...last.frame,
                generacion: last.cursor.generacion,
                secuenciaProtocolo: last.cursor.secuencia,
                resincronizar: reset,
                secuencia: accepted.flatMap(item => [
                    ...(item.frame.secuencia ?? []).map(step => ({ ...step, secuenciaProtocolo: item.cursor.secuencia })),
                    {
                        horaServidor: item.frame.horaServidor,
                        actores: item.frame.actores,
                        objetos: item.frame.objetos,
                        secuenciaProtocolo: item.cursor.secuencia
                    }
                ]).filter(step => Date.parse(step.horaServidor) < Date.parse(last.frame.horaServidor))
            };
            this.cursors.set(office, last.cursor);
            this.frames.set(office, frame);
            return frame;
        }
        const saved = this.frames.get(office);
        if (!saved) {
            return null;
        }
        return {
            ...saved,
            estado: response.estado === 'DETENIDA' ? 'DETENIDA' : saved.estado,
            secuencia: undefined,
            resincronizar: reset
        };
    }

    async start(office: string, revision: string): Promise<AmbientFrame | null> {
        this.protocol = undefined;
        if (!(await this.negotiated()).activo) {
            return this.request('/' + office + '/iniciar', { revisionId: revision }, this.signal(office));
        }
        return this.send(office, 'INICIAR', {}, revision);
    }

    async stop(office: string): Promise<AmbientFrame | null> {
        if (!(await this.negotiated()).activo) {
            return this.request('/' + office + '/detener', {}, this.signal(office));
        }
        return this.send(office, 'DETENER', {});
    }

    async order(office: string, actor: string, object: string | null, action: string | null, cancel: boolean): Promise<AmbientFrame | null> {
        const parameters = { personajeId: actor, objetoId: object, accionId: action, cancelar: cancel };
        if (!(await this.negotiated()).activo) {
            return this.request('/' + office + '/accion', parameters, this.signal(office));
        }
        return this.send(office, cancel ? 'CANCELAR_ACTIVIDAD' : 'ORDENAR', parameters);
    }

    private send(office: string, operation: string, parameters: unknown, revision?: string): Promise<AmbientFrame | null> {
        const signature = JSON.stringify({ operation, parameters, revision });
        const existing = this.operations.get(office);
        if (existing?.signature === signature) {
            return existing.promise;
        }
        const promise = (existing?.promise.catch(() => null) ?? Promise.resolve(null))
            .then(() => this.sendCore(office, operation, parameters, revision))
            .finally(() => {
                if (this.operations.get(office)?.promise === promise) {
                    this.operations.delete(office);
                }
            });
        this.operations.set(office, { signature, promise });
        return promise;
    }

    private async sendCore(office: string, operation: string, parameters: unknown, revision?: string): Promise<AmbientFrame | null> {
        const signal = this.signal(office);
        const signature = JSON.stringify({ operation, parameters, revision });
        let pending = this.pending.get(office);
        if (pending && pending.signature !== signature) {
            await this.resolve(office, pending, signal);
            pending = undefined;
        }
        if (!pending) {
            const context = await this.context(office, signal);
            if (operation === 'DETENER' && !context.sesionId) {
                return this.state(office);
            }
            pending = {
                signature,
                body: {
                    claveIdempotencia: crypto.randomUUID(),
                    operacion: operation,
                    revisionId: revision ?? context.revisionId,
                    versionConfiguracion: context.versionConfiguracion,
                    sesionId: context.sesionId,
                    generacion: context.generacion,
                    parametros: parameters
                }
            };
            this.pending.set(office, pending);
        }
        await this.resolve(office, pending, signal);
        const frame = await this.state(office);
        return operation === 'DETENER' && frame ? { ...frame, estado: 'DETENIDA', secuencia: undefined } : frame;
    }

    private async resolve(office: string, pending: Pending, signal: AbortSignal): Promise<void> {
        let command = await this.request<Command>(`/${office}/comandos`, pending.body, signal);
        while (command.estado === 'PENDIENTE') {
            const interval = this.contexts.get(office)?.intervaloSondeoMilisegundos;
            if (!interval) {
                throw new Error('Falta la cadencia de consulta ambiental.');
            }
            await this.wait(interval, signal);
            await this.state(office);
            command = await this.request<Command>(`/${office}/comandos/${pending.body.claveIdempotencia}`, undefined, signal);
        }
        if (this.pending.get(office) === pending) {
            this.pending.delete(office);
        }
        if (command.estado === 'RECHAZADO') {
            throw new Error(command.errorDetalle ?? command.errorCodigo ?? 'El comando fue rechazado.');
        }
    }

    private wait(interval: number, signal: AbortSignal): Promise<void> {
        return new Promise((resolve, reject) => {
            signal.throwIfAborted();
            const cancel = () => {
                clearTimeout(timer);
                reject(signal.reason);
            };
            const timer = setTimeout(() => {
                signal.removeEventListener('abort', cancel);
                resolve();
            }, interval);
            signal.addEventListener('abort', cancel, { once: true });
        });
    }

    agents(office: string): Promise<AgentState[]> {
        return this.request('/' + office + '/agentes', undefined, this.signal(office));
    }
}
