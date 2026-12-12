export async function yieldToBrowser(signal?: AbortSignal): Promise<void> {
    signal?.throwIfAborted();
    const scheduler = (globalThis as typeof globalThis & { scheduler?: { yield(): Promise<void> } }).scheduler;
    if (scheduler) await scheduler.yield();
    else await new Promise<void>(resolve => {
        const channel = new MessageChannel();
        channel.port1.onmessage = () => {
            channel.port1.close();
            channel.port2.close();
            resolve();
        };
        channel.port2.postMessage(null);
    });
    signal?.throwIfAborted();
}
