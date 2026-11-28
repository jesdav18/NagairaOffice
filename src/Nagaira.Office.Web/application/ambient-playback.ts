import type { AmbientFrame } from '../domain/ambient';

// Replay authoritative samples together: never predict an entire route ahead of its actions.
export class AmbientPlayback {
    private queue: AmbientFrame[] = [];
    private latest = -Infinity;
    private session = '';
    private ready = false;
    private due = 0;
    private previous = 0;
    private received = 0;
    private buffer = 1000;
    clear() { this.queue = []; this.latest = -Infinity; this.session = ''; this.ready = false; this.due = 0; this.previous = 0; this.received = 0; this.buffer = 1000; }
    interrupt(frame: AmbientFrame, now: number) {
        this.clear();
        this.session = frame.sesionId;
        this.latest = Date.parse(frame.horaServidor);
        this.queue = [{...frame, secuencia: undefined}];
        this.ready = true; this.due = now; this.previous = this.latest - 100;
        this.received = now;
    }
    push(frame: AmbientFrame, now: number) {
        if (frame.sesionId !== this.session) { this.clear(); this.session = frame.sesionId; }
        if (!this.received && frame.secuencia?.length) this.buffer = Math.max(1000, Math.min(6000,
            (Date.parse(frame.horaServidor) - Date.parse(frame.secuencia[0].horaServidor)) * 1.5 + 250));
        if (this.received) this.buffer = Math.max(1000, Math.min(6000, (now - this.received) * 1.5));
        this.received = now;
        for (const sample of frame.secuencia ?? [frame]) {
            const stamp = Date.parse(sample.horaServidor);
            if (stamp <= this.latest) continue;
            this.latest = stamp;
            this.queue.push({...frame, ...sample, secuencia: undefined});
        }
    }
    take(now: number): {frame: AmbientFrame; duration: number} | undefined {
        if (!this.queue.length) { this.ready = false; return; }
        if (!this.ready) {
            if (this.latest - Date.parse(this.queue[0].horaServidor) < this.buffer) return;
            this.ready = true; this.due = now; this.previous = Date.parse(this.queue[0].horaServidor) - 100;
        }
        if (now < this.due) return;
        const frame = this.queue.shift()!;
        const stamp = Date.parse(frame.horaServidor);
        const duration = Math.max(1, Math.min(250, stamp - this.previous));
        this.previous = stamp;
        // Do not skip animation samples after a slow browser frame.
        this.due = Math.max(now + 1, this.due + duration);
        return {frame, duration: this.due - now};
    }
}
