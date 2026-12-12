import { confirmedPath } from './confirmed-path';
import { framePoses, type AmbientFrame, type AmbientWorkspace } from '../domain/ambient';
import type { RuntimePlayback } from '../domain/scene';
import { AmbientPlayback, type PlaybackPhase } from './ambient-playback';
import { AmbientPlaybackMetrics } from './ambient-playback-metrics';

export class AmbientPresentation {
    private readonly playback = new AmbientPlayback();
    private readonly metrics = new AmbientPlaybackMetrics();
    private animationFrame: number | undefined;
    private generation = 0;
    private current?: AmbientFrame;
    private phase?: PlaybackPhase;
    private runtime?: RuntimePlayback;
    private rendered = false;

    constructor(
        private readonly workspace: AmbientWorkspace,
        private readonly showLabels: () => boolean,
        private readonly onFrame: (frame: AmbientFrame) => void,
        private readonly onPhase: (phase: PlaybackPhase) => void
    ) {}

    begin(): void {
        this.metrics.begin();
        this.setPhase('preparing');
    }

    requesting(): void {
        this.metrics.mark('activation-request', performance.now());
    }

    activated(): void {
        this.metrics.mark('activation-response', performance.now());
    }

    receive(frame: AmbientFrame, interrupt = false): void {
        const now = performance.now();
        this.playback.configure(frame.limitesReproduccion);
        const accepted = interrupt ? this.playback.interrupt(frame, now) : this.playback.push(frame, now);
        if (!accepted) return;
        this.metrics.mark('first-valid-sample', now);
        this.metrics.buffer(this.playback.snapshot(now));
        if (this.animationFrame === undefined) {
            this.playback.resume();
            this.animationFrame = requestAnimationFrame(this.tick);
        }
    }

    refresh(): void {
        if (this.current) this.onFrame(this.current);
    }

    suspend(): void {
        this.generation++;
        if (this.runtime) this.runtime.paused = true;
        if (this.animationFrame !== undefined) cancelAnimationFrame(this.animationFrame);
        this.animationFrame = undefined;
        this.playback.clear();
        this.phase = undefined;
    }

    clear(): void {
        this.generation++;
        if (this.animationFrame !== undefined) cancelAnimationFrame(this.animationFrame);
        this.animationFrame = undefined;
        this.playback.clear();
        this.metrics.stop();
        this.current = undefined;
        this.phase = undefined;
        this.runtime = undefined;
        this.rendered = false;
        this.workspace.poses(null);
    }

    private readonly tick = (now: number): void => {
        this.animationFrame = undefined;
        const sample = this.playback.take(now);
        const snapshot = this.playback.snapshot(now);
        if (!this.runtime) this.runtime = { paused: false, rate: 1 };
        const runtime = this.runtime;
        if (runtime.epoch !== this.playback.clockEpoch) this.rendered = false;
        runtime.epoch = this.playback.clockEpoch;
        runtime.time = this.playback.time;
        runtime.rate = snapshot.playbackRate;
        runtime.paused = false;
        if (sample) {
            this.current = sample.frame;
            const sourceActors = new Map(sample.frame.actores.map(actor => [actor.instanciaId, actor]));
            const nextActors = new Map(sample.next.actores.map(actor => [actor.instanciaId, actor]));
            const poses = framePoses(sample.frame, this.showLabels()).map(pose => {
                const next = nextActors.get(pose.id);
                const source = sourceActors.get(pose.id);
                const path = source && next && pose.locomotion ? confirmedPath(source, next) : undefined;
                const target = next && (!pose.locomotion || path) ? next : source;
                return {
                    ...pose,
                    sourcePosition: pose.position,
                    sourceRotation: pose.rotation,
                    position: target ? [target.posicion.x, target.posicion.y + (target.desplazamientoY ?? 0), target.posicion.z] as [number, number, number] : pose.position,
                    rotation: next?.orientacion ?? pose.rotation,
                    route: undefined,
                    confirmedRoute: path,
                    sampleStart: sample.start,
                    sampleDuration: sample.duration
                };
            });
            this.workspace.poses(poses, runtime);
            this.onFrame(sample.frame);
            this.metrics.buffer(snapshot);
        }
        const generation = this.generation;
        runtime.onRendered = observation => {
            if (generation !== this.generation) return false;
            this.metrics.rendered(observation, this.rendered && sample?.duration !== 0);
            this.rendered = true;
            this.setPhase(snapshot.phase);
            if (snapshot.phase === 'waiting') runtime.paused = true;
            return !runtime.paused;
        };
        if (snapshot.phase === 'playing') this.animationFrame = requestAnimationFrame(this.tick);
    };

    private setPhase(phase: PlaybackPhase): void {
        if (phase === this.phase) return;
        this.phase = phase;
        this.onPhase(phase);
    }
}
