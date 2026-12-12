import { RGBELoader } from 'three/addons/loaders/RGBELoader.js';

const scope = self as unknown as {
    onmessage: (event: MessageEvent<{id: number; bytes: ArrayBuffer}>) => void;
    postMessage: (message: unknown, transfer?: Transferable[]) => void;
};

scope.onmessage = event => {
    try {
        const decoded = new RGBELoader().parse(event.data.bytes);
        if (!decoded.data) throw new Error('El entorno no contiene datos de imagen.');
        const image = {data: decoded.data, width: decoded.width, height: decoded.height, type: decoded.type};
        scope.postMessage({id: event.data.id, image}, [decoded.data.buffer as ArrayBuffer]);
    } catch (error) {
        scope.postMessage({id: event.data.id, error: error instanceof Error ? error.message : String(error)});
    }
};
