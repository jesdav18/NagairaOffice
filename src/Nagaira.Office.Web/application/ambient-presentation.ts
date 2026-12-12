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
        this.workspace.poses(null);
    }

    private readonly tick = (now: number): void => {
        this.animationFrame = undefined;
        const sample = this.playback.take(now);
        const snapshot = this.playback.snapshot(now);
        if (sample) {
            this.current = sample.frame;
            const generation = this.generation;
            const runtime: RuntimePlayback = {
                paused: false,
                rate: sample.rate,
                onRendered: observation => {
                    if (generation !== this.generation) return false;
                    const observing = this.metrics.rendered(observation, sample.duration > 0);
                    const state = this.playback.snapshot(observation.time);
                    this.setPhase(state.phase);
                    if (state.phase === 'waiting') {
                        runtime.paused = true;
                        this.metrics.buffer(state);
                    }
                    return !runtime.paused && (observing || state.phase === 'playing');
                }
            };
            const poses = framePoses(sample.frame, this.showLabels()).map(pose => ({
                ...pose,
                route: undefined,
                sampleDuration: sample.duration
            }));
            this.runtime = runtime;
            this.workspace.poses(poses, runtime);
            this.onFrame(sample.frame);
            this.metrics.buffer(snapshot);
        }
        if (snapshot.phase !== 'waiting') {
            this.animationFrame = requestAnimationFrame(this.tick);
        }
    };

    private setPhase(phase: PlaybackPhase): void {
        if (phase === this.phase) return;
        this.phase = phase;
        this.onPhase(phase);
    }
}
