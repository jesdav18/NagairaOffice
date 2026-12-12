import { MeshoptDecoder } from 'meshoptimizer/decoder';

const owners = new Map<object, number>();
let workers = 0;

export function configureMeshopt(owner: object, concurrency?: number): void {
    if (concurrency && Number.isSafeInteger(concurrency) && concurrency > 0) owners.set(owner, concurrency);
    else owners.delete(owner);
    const desired = Math.max(0, ...owners.values());
    if (workers === desired) return;
    MeshoptDecoder.useWorkers(desired);
    workers = desired;
}

export { MeshoptDecoder };
