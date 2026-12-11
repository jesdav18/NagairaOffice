import type { PlaybackSnapshot } from './ambient-playback';
import type { RuntimeFrameObservation } from '../domain/scene';

type Milestone = 'activation-request' | 'activation-response' | 'first-valid-sample' | 'playback-start' | 'first-visible-movement';

export class AmbientPlaybackMetrics {
    private milestones = new Map<Milestone, number>();
    private active = false;
    private resynchronizations = 0;

    begin(): void {
        this.milestones.clear();
        this.active = true;
        this.resynchronizations = 0;
        for (const name of ['activation-request', 'activation-response', 'first-valid-sample', 'playback-start', 'first-visible-movement', 'buffer', 'interruption', 'resynchronization']) {
            performance.clearMarks('ambient:' + name);
        }
        for (const name of ['activation-response-time', 'time-to-first-sample', 'time-to-playback', 'time-to-visible-movement', 'response-to-playback']) {
            performance.clearMeasures('ambient:' + name);
        }
    }

    mark(name: Milestone, now: number): void {
        if (!this.active || this.milestones.has(name)) return;
        this.milestones.set(name, now);
        performance.mark('ambient:' + name, {startTime: now});
        const measures: Partial<Record<Milestone, string>> = {
            'activation-response': 'activation-response-time',
            'first-valid-sample': 'time-to-first-sample',
            'playback-start': 'time-to-playback',
            'first-visible-movement': 'time-to-visible-movement'
        };
        const request = this.milestones.get('activation-request');
        if (request !== undefined && measures[name]) {
            performance.measure('ambient:' + measures[name], {start: request, end: now});
        }
        if (name === 'playback-start') {
            const response = this.milestones.get('activation-response');
            if (response !== undefined) performance.measure('ambient:response-to-playback', {start: response, end: now});
        }
    }

    rendered(frame: RuntimeFrameObservation, allowMovement: boolean): boolean {
        if (!this.active) return false;
        this.mark('playback-start', frame.time);
        if (allowMovement && frame.movedActorId) {
            this.mark('first-visible-movement', frame.time);
        }
        return !this.milestones.has('first-visible-movement');
    }

    buffer(snapshot: PlaybackSnapshot): void {
        if (!this.active) return;
        performance.clearMarks('ambient:buffer');
        performance.mark('ambient:buffer', {detail: snapshot});
        if (snapshot.resynchronizations !== this.resynchronizations) {
            this.resynchronizations = snapshot.resynchronizations;
            performance.clearMarks('ambient:resynchronization');
            performance.mark('ambient:resynchronization', {detail: snapshot});
        }
    }

    stop(): void {
        if (!this.active) return;
        performance.clearMarks('ambient:interruption');
        performance.mark('ambient:interruption');
        this.active = false;
    }
}
