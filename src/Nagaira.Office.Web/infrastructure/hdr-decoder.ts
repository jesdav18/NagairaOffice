import type { TextureDataType } from 'three';

interface HdrImage {
    data: Uint16Array;
    width: number;
    height: number;
    type: TextureDataType;
}

export class HdrDecoder {
    private worker?: Worker;
    private sequence = 0;
    private closed = false;
    private readonly pending = new Map<number, {resolve: (image: HdrImage) => void; reject: (error: Error) => void}>();

    decode(bytes: ArrayBuffer): Promise<HdrImage> {
        if (this.closed) return Promise.reject(new Error('Visor cerrado.'));
        if (!this.worker) {
            this.worker = new Worker(new URL('/scene/hdr-decoder.js', location.origin), {type: 'module'});
            this.worker.onmessage = (event: MessageEvent<{id: number; image?: HdrImage; error?: string}>) => {
                const pending = this.pending.get(event.data.id);
                if (!pending) return;
                this.pending.delete(event.data.id);
                if (event.data.image) pending.resolve(event.data.image);
                else pending.reject(new Error(event.data.error ?? 'No se pudo preparar el entorno.'));
            };
            this.worker.onerror = () => this.fail(new Error('No se pudo preparar el entorno gráfico.'));
            this.worker.onmessageerror = () => this.fail(new Error('Respuesta de entorno incompatible.'));
        }
        const id = ++this.sequence;
        return new Promise((resolve, reject) => {
            this.pending.set(id, {resolve, reject});
            try { this.worker!.postMessage({id, bytes}); }
            catch (error) {
                this.pending.delete(id);
                reject(error);
            }
        });
    }

    dispose(): void {
        this.closed = true;
        this.fail(new Error('Visor cerrado.'));
    }

    private fail(error: Error): void {
        this.worker?.terminate();
        this.worker = undefined;
        this.pending.forEach(item => item.reject(error));
        this.pending.clear();
    }
}
