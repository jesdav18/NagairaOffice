import type { ActorState } from '../domain/ambient';
import type { Vector } from '../domain/scene';

export function confirmedPath(source: ActorState, target: ActorState): Vector[] | undefined {
    if (!source.ruta?.length) return;
    const start: Vector = [source.posicion.x, source.posicion.y, source.posicion.z];
    const end: Vector = [target.posicion.x, target.posicion.y, target.posicion.z];
    const points: Vector[] = [start, ...source.ruta.map(point => [point.x, point.y, point.z] as Vector)];
    for (let index = 1; index < points.length; index++) {
        const a = points[index - 1];
        const b = points[index];
        const dx = b[0] - a[0];
        const dy = b[1] - a[1];
        const dz = b[2] - a[2];
        const length = dx * dx + dy * dy + dz * dz;
        if (!length) continue;
        const progress = ((end[0] - a[0]) * dx + (end[1] - a[1]) * dy + (end[2] - a[2]) * dz) / length;
        if (progress < 0 || progress > 1) continue;
        const error = Math.hypot(end[0] - a[0] - dx * progress, end[1] - a[1] - dy * progress, end[2] - a[2] - dz * progress);
        const magnitude = Math.max(1, ...a.map(Math.abs), ...b.map(Math.abs), ...end.map(Math.abs));
        if (error > Math.sqrt(Number.EPSILON) * magnitude) continue;
        const path = points.slice(0, index);
        path.push(end);
        return path.map(point => [point[0], point[1] + (source.desplazamientoY ?? 0), point[2]]);
    }
    return;
}
