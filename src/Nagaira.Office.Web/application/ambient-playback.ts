import type { AmbientFrame } from '../domain/ambient';

export type PlaybackPhase = 'preparing' | 'playing' | 'waiting';
export interface PlaybackSample {
    frame: AmbientFrame;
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
    private session = '';
    private latest = -Infinity;
    private presented: number | undefined;
    private received: number | undefined;
    private cadence = 0;
    private variation = 0;
    private batchCoverage = 0;
    private playbackRate = 1;
    private due = 0;
    private segmentStart = 0;
    private segmentStarted = 0;
    private segmentDuration = 0;
    private lastTick: number | undefined;
    private displayCadence = 0;
    private resynchronizations = 0;
    private discardedSamples = 0;
    private sampleCadence = 0;
    private lastResynchronization?: PlaybackSnapshot['lastResynchronization'];

    clear(): void {
        this.queue = [];
        this.session = '';
        this.latest = -Infinity;
        this.presented = undefined;
        this.received = undefined;
        this.cadence = 0;
        this.variation = 0;
        this.batchCoverage = 0;
        this.playbackRate = 1;
        this.due = 0;
        this.segmentStart = 0;
        this.segmentStarted = 0;
        this.segmentDuration = 0;
        this.lastTick = undefined;
        this.displayCadence = 0;
        this.resynchronizations = 0;
        this.discardedSamples = 0;
        this.sampleCadence = 0;
        this.lastResynchronization = undefined;
    }

    private identity(frame: AmbientFrame): string {
        return frame.sesionId + '/' + (frame.generacion ?? '');
    }

    interrupt(frame: AmbientFrame, now: number): boolean {
        if (!this.valid(frame) || !frame.resincronizar && this.identity(frame) === this.session && Date.parse(frame.horaServidor) < this.latest) return false;
        this.clear();
        return this.push({...frame, secuencia: undefined}, now);
    }

    push(frame: AmbientFrame, now: number): boolean {
        if (frame.estado !== 'ACTIVA' || !this.valid(frame)) return false;
        if (this.identity(frame) !== this.session) {
            this.clear();
            this.session = this.identity(frame);
        }
        const previousLatest = this.latest;
        const accepted: QueuedSample[] = [];
        for (const sample of [...(frame.secuencia ?? []), frame]) {
            const value: AmbientFrame = {...frame, ...sample, secuencia: undefined};
            const stamp = Date.parse(value.horaServidor);
            if (!this.valid(value) || stamp <= this.latest || stamp > Date.parse(frame.horaServidor)) continue;
            accepted.push({frame: value, stamp});
            this.latest = stamp;
        }
        if (!accepted.length) return false;
        const batchStep = accepted.reduce((step, sample, index) =>
            index ? Math.max(step, sample.stamp - accepted[index - 1].stamp) : step, 0);
        if (Number.isFinite(previousLatest) && accepted[0].stamp - previousLatest > Math.max(this.sampleCadence, batchStep)) {
            this.discardedSamples += this.queue.length;
            this.resynchronizations++;
            this.lastResynchronization = 'missing-samples';
            this.queue = [];
            this.presented = undefined;
            this.due = now;
        }
        this.sampleCadence = batchStep || this.sampleCadence;
        if (this.received !== undefined) {
            const interval = now - this.received;
            if (interval > 0) {
                this.variation = this.cadence > 0 ? Math.abs(interval - this.cadence) : 0;
                this.cadence = interval;
            }
        }
        this.received = now;
        this.batchCoverage = accepted[accepted.length - 1].stamp - accepted[0].stamp;
        if (!this.queue.length && this.presented !== undefined && now >= this.due) this.due = now;
        this.queue.push(...accepted);
        const coverage = this.latest - (this.presented ?? this.queue[0].stamp);
        const target = this.targetCoverage();
        this.playbackRate = this.cadence > 0 && target > 0 && coverage > 0 ? coverage / target : 1;
        return true;
    }

    resume(): void {
        this.lastTick = undefined;
    }

    take(now: number): PlaybackSample | undefined {
        const interval = this.lastTick === undefined ? 0 : now - this.lastTick;
        const horizon = this.targetCoverage() + this.batchCoverage;
        const interrupted = this.lastTick !== undefined && horizon > 0 && interval > horizon;
        this.lastTick = now;
        if (interval > 0 && !interrupted) this.displayCadence = interval;
        if (this.queue.length && (interrupted || this.overloaded())) this.resynchronize(now, interrupted ? 'interruption' : 'backlog');
        if (this.presented !== undefined && now < this.due || !this.queue.length) return;

        const sample = this.queue.shift()!;
        const span = this.presented === undefined ? 0 : sample.stamp - this.presented;
        const rate = this.playbackRate;
        const overdue = this.presented === undefined ? 0 : Math.max(0, now - this.due);
        const duration = Math.max(0, span / rate - overdue);
        this.segmentStart = this.presented ?? sample.stamp;
        this.segmentStarted = now;
        this.segmentDuration = duration;
        this.presented = sample.stamp;
        this.due = now + duration;
        return {frame: sample.frame, duration, rate};
    }

    snapshot(now: number): PlaybackSnapshot {
        const progress = this.segmentDuration > 0 ? Math.min(1, Math.max(0, (now - this.segmentStarted) / this.segmentDuration)) : 1;
        const cursor = this.presented === undefined ? this.queue[0]?.stamp :
            this.segmentStart + (this.presented - this.segmentStart) * progress;
        return {
            phase: this.presented === undefined ? 'preparing' : this.queue.length || now < this.due ? 'playing' : 'waiting',
            queuedSamples: this.queue.length,
            coverageMs: cursor === undefined ? 0 : Math.max(0, this.latest - cursor),
            targetCoverageMs: this.targetCoverage(),
            receptionCadenceMs: this.cadence,
            playbackRate: this.playbackRate,
            resynchronizations: this.resynchronizations,
            discardedSamples: this.discardedSamples,
            lastResynchronization: this.lastResynchronization
        };
    }

    private targetCoverage(): number {
        return Math.max(this.batchCoverage, this.cadence + this.variation);
    }

    private overloaded(): boolean {
        const horizon = this.targetCoverage() + this.batchCoverage;
        return horizon > 0 && this.displayCadence > 0 && this.queue.length * this.displayCadence > horizon;
    }

    private resynchronize(now: number, reason: 'interruption' | 'backlog'): void {
        const latest = this.queue[this.queue.length - 1];
        this.discardedSamples += this.queue.length - 1;
        this.resynchronizations++;
        this.lastResynchronization = reason;
        this.playbackRate = 1;
        this.queue = [latest];
        this.presented = undefined;
        this.due = now;
    }

    private valid(frame: AmbientFrame): boolean {
        return Boolean(frame.sesionId) && Number.isFinite(Date.parse(frame.horaServidor)) &&
            Array.isArray(frame.actores) && Array.isArray(frame.objetos) && Array.isArray(frame.agentes) &&
            frame.actores.every(actor => Boolean(actor.instanciaId) && actor.posicion &&
                [actor.posicion.x, actor.posicion.y, actor.posicion.z, actor.orientacion].every(Number.isFinite));
    }
}
