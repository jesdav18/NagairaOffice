import type { GraphicsConfiguration } from '../domain/scene';

export async function readGraphicsConfiguration(office: string, signal?: AbortSignal): Promise<GraphicsConfiguration | undefined> {
    const response = await fetch('/api/comportamiento/' + encodeURIComponent(office) + '/runtime', { cache: 'no-store', signal });
    if (!response.ok) throw new Error('No se pudo leer la configuración gráfica (' + response.status + ').');
    const configuration = await response.json();
    return configuration.oficina?.configuracion?.recursosGraficos ?? undefined;
}
