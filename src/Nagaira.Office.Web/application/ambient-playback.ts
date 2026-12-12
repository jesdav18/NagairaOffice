import type { AmbientFrame, PlaybackLimits } from '../domain/ambient';

export type PlaybackPhase = 'preparing' | 'playing' | 'waiting';

export interface PlaybackSample {
    frame: AmbientFrame;
    next: AmbientFrame;
    start: number;
    duration: number;
    rate: number;
}

export interface PlaybackSnapshot {
    phase: PlaybackPhase;
    queuedSamples: number;
    coverageMs: number;
    targetCoverageMs: number;
    receptionCadenceMs: number;
    playbackRate: number;
    resynchronizations: number;
    discardedSamples: number;
    lastResynchronization?: 'interruption' | 'backlog' | 'missing-samples';
}

interface QueuedSample {
    frame: AmbientFrame;
    stamp: number;
}

export class AmbientPlayback {
    private queue: QueuedSample[] = [];
    private limits?: PlaybackLimits;

    configure(limits?: PlaybackLimits): void {
        this.limits = limits && Number.isSafeInteger(limits.maxCuadrosRetenidos)
            && limits.maxCuadrosRetenidos > 0 && limits.historialCuadrosMilisegundos > 0
            && limits.intervaloPublicacionMilisegundos > 0 ? limits : undefined;
    }
    private rate = 1;
    private epoch = 0;
    private session = '';
    private latest = -Infinity;
    private cursor: number | undefined;
    private received: number | undefined;
    private lastTick: number | undefined;
    private presented = '';
    private cadence = 0;
    private variation = 0;
    private receptionCount = 0;
    private receptions: { time: number; interval: number }[] = [];
    private sampleCadence = 0;
    private resynchronizations = 0;
    private discardedSamples = 0;
    private lastResynchronization?: PlaybackSnapshot['lastResynchronization'];

    get clockEpoch(): number {
        return this.epoch;
    }

    get time(): number | undefined {
        return this.cursor;
    }

    clear(): void {
        this.epoch++;
        this.rate = 1;
        this.queue = [];
        this.session = '';
        this.latest = -Infinity;
        this.cursor = undefined;
        this.received = undefined;
        this.lastTick = undefined;
        this.presented = '';
        this.cadence = 0;
        this.variation = 0;
        this.receptionCount = 0;
        this.receptions = [];
        this.sampleCadence = 0;
        this.resynchronizations = 0;
        this.discardedSamples = 0;
        this.lastResynchronization = undefined;
    }

    private identity(frame: AmbientFrame): string {
        return frame.sesionId + '/' + (frame.generacion ?? '');
    }

    interrupt(frame: AmbientFrame, now: number): boolean {
        if (!this.valid(frame)) return false;
        if (!frame.resincronizar && this.identity(frame) === this.session && Date.parse(frame.horaServidor) < this.latest) return false;
        this.clear();
        return this.push(frame, now);
    }

    push(frame: AmbientFrame, now: number): boolean {
        if (frame.estado !== 'ACTIVA' || !this.valid(frame)) return false;
        if (this.identity(frame) !== this.session) {
            this.clear();
            this.session = this.identity(frame);
        }
        const accepted: QueuedSample[] = [];
        const previousLatest = this.latest;
        for (const sample of [...(frame.secuencia ?? []), frame]) {
            const value: AmbientFrame = { ...frame, ...sample, secuencia: undefined };
            const stamp = Date.parse(value.horaServidor);
            if (!this.valid(value) || stamp <= this.latest || stamp > Date.parse(frame.horaServidor)) continue;
            accepted.push({ frame: value, stamp });
            this.latest = stamp;
        }
        if (!accepted.length) return false;
        if (this.received !== undefined && now > this.received) {
            const interval = now - this.received;
            this.receptions.push({ time: now, interval });
            if (this.limits) {
                while (this.receptions.length > this.limits.maxCuadrosRetenidos
                    || now - this.receptions[0].time > (this.limits.reproduccion?.ventanaEstimacionMilisegundos ?? this.limits.historialCuadrosMilisegundos)) this.receptions.shift();
            }
            if (!this.limits) this.receptions = this.receptions.slice(-1);
            this.receptionCount = this.receptions.length;
            this.cadence = this.receptions.reduce((sum, sample) => sum + sample.interval, 0) / this.receptionCount;
            this.variation = this.receptions.reduce((sum, sample) => sum + (sample.interval - this.cadence) ** 2, 0);
        }
        this.received = now;
        for (let index = 0; index < accepted.length; index++) {
            const previous = index ? accepted[index - 1].stamp : previousLatest;
            if (Number.isFinite(previous)) this.sampleCadence = Math.max(this.sampleCadence, accepted[index].stamp - previous);
        }
        this.queue.push(...accepted);
        this.trim();
        if (this.cursor === undefined) {
            this.cursor = Math.max(this.queue[0].stamp, this.latest - this.targetCoverage());
        }
        return true;
    }

    resume(): void {
        this.lastTick = undefined;
    }

    take(now: number): PlaybackSample | undefined {
        if (this.cursor === undefined || !this.queue.length) return;
        const elapsed = this.lastTick === undefined ? 0 : Math.max(0, now - this.lastTick);
        this.lastTick = now;
        if (this.limits && elapsed > this.limits.historialCuadrosMilisegundos) {
            this.cursor = Math.max(this.cursor, this.latest - this.targetCoverage());
            this.resynchronizations++;
            this.lastResynchronization = 'interruption';
            this.epoch++;
        } else {
            this.cursor = Math.min(this.latest, this.cursor + elapsed * this.updateRate(elapsed));
        }
        while (this.queue.length > 1 && this.queue[1].stamp <= this.cursor) this.queue.shift();
        const frame = this.queue[0];
        const next = this.queue[1] ?? frame;
        const identity = frame.stamp + '/' + next.stamp;
        if (identity === this.presented) return;
        this.presented = identity;
        return {
            frame: frame.frame,
            next: next.frame,
            start: frame.stamp,
            duration: next.stamp - frame.stamp,
            rate: this.rate
        };
    }

    snapshot(_now: number): PlaybackSnapshot {
        return {
            phase: this.cursor === undefined ? 'preparing' : this.cursor < this.latest ? 'playing' : 'waiting',
            queuedSamples: this.queue.length,
            coverageMs: this.cursor === undefined ? 0 : Math.max(0, this.latest - this.cursor),
            targetCoverageMs: this.targetCoverage(),
            receptionCadenceMs: this.cadence,
            playbackRate: this.rate,
            resynchronizations: this.resynchronizations,
            discardedSamples: this.discardedSamples,
            lastResynchronization: this.lastResynchronization
        };
    }

    private trim(): void {
        if (!this.limits) return;
        const publications = new Map<string, number>();
        const key = (sample: QueuedSample) => sample.frame.secuenciaProtocolo ?? String(sample.stamp);
        for (const sample of this.queue) {
            const publication = key(sample);
            publications.set(publication, (publications.get(publication) ?? 0) + 1);
        }
        while (this.queue.length > 1 && (publications.size > this.limits.maxCuadrosRetenidos
            || this.latest - this.queue[0].stamp > this.limits.historialCuadrosMilisegundos)) {
            const removed = this.queue.shift()!;
            const publication = key(removed);
            const remaining = publications.get(publication)! - 1;
            if (remaining) publications.set(publication, remaining);
            else publications.delete(publication);
            this.discardedSamples++;
        }
        if (this.cursor !== undefined && this.cursor < this.queue[0].stamp) {
            this.cursor = Math.max(this.queue[0].stamp, this.latest - this.targetCoverage());
            this.resynchronizations++;
            this.lastResynchronization = 'backlog';
            this.epoch++;
            this.presented = '';
        }
    }

    private updateRate(elapsed: number): number {
        const configuration = this.limits?.reproduccion;
        if (!configuration || this.cursor === undefined) return this.rate = 1;
        const error = this.latest - this.cursor - this.targetCoverage();
        const excess = Math.max(0, Math.abs(error) - configuration.umbralCorreccionMilisegundos);
        const adjustment = Math.min(configuration.correccionMaximaVelocidad,
            excess / configuration.ventanaEstimacionMilisegundos);
        const desired = 1 + Math.sign(error) * adjustment;
        const weight = 1 - Math.exp(-elapsed / configuration.ventanaEstimacionMilisegundos);
        this.rate += (desired - this.rate) * weight;
        return this.rate;
    }

    private targetCoverage(): number {
        const jitter = this.receptionCount > 1 ? Math.sqrt(this.variation / (this.receptionCount - 1)) : 0;
        const target = Math.max(this.limits?.intervaloPublicacionMilisegundos ?? this.sampleCadence, (this.cadence || this.limits?.intervaloSondeoMilisegundos || this.sampleCadence) + jitter * (this.limits?.reproduccion?.toleranciaJitter ?? 0));
        return this.limits ? Math.min(target, this.limits.historialCuadrosMilisegundos) : target;
    }

    private valid(frame: AmbientFrame): boolean {
        return Boolean(frame.sesionId) && Number.isFinite(Date.parse(frame.horaServidor)) &&
            Array.isArray(frame.actores) && Array.isArray(frame.objetos) && Array.isArray(frame.agentes) &&
            frame.actores.every(actor => Boolean(actor.instanciaId) && actor.posicion &&
                [actor.posicion.x, actor.posicion.y, actor.posicion.z, actor.orientacion].every(Number.isFinite));
    }
}
