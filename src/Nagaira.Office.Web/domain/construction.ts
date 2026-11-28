import { validateScene, type SceneDocument, type Resource, type Instance, type Surface, type Vector, type Interaction } from './scene';


export type Element = Instance | Surface;
export type Edit = { kind: 'room'; zone?: string; control: 'light' | 'blind'; active: boolean } | { kind: 'put'; item: Element } | { kind: 'remove'; id: string } | { kind: 'clear' };
export const isSurface = (item: Element): item is Surface => 'size' in item;
export const findElement = (scene: SceneDocument, id: string) => [...scene.instances, ...scene.surfaces].find(i => i.id === id);
export const snap = (value: number, step: number) => Math.round(value / step) * step;

function volume(item: Element, resources: Resource[], box?: { min: Vector; max: Vector }) {
    let min: Vector, max: Vector;
    if (isSurface(item)) { min = item.size.map(v => -v / 2) as Vector; max = item.size.map(v => v / 2) as Vector; }
    else {
        const resource = resources.find(r => r.id === item.resource);
        if (!resource?.bounds) throw new Error('El recurso necesita límites de colisión.');
        min = (box ?? resource.bounds).min.map((v, i) => (v - resource.pivot[i]) * item.scale) as Vector;
        max = (box ?? resource.bounds).max.map((v, i) => (v - resource.pivot[i]) * item.scale) as Vector;
    }
    const angle = (item.rotation ?? 0) * Math.PI / 180, c = Math.cos(angle), s = Math.sin(angle);
    const points = [[min[0], min[2]], [max[0], min[2]], [max[0], max[2]], [min[0], max[2]]].map(([x, z]) => [item.position[0] + x * c + z * s, item.position[2] - x * s + z * c]);
    return { points, low: item.position[1] + min[1], high: item.position[1] + max[1], axes: [[c, -s], [s, c]] };
}

function collisionVolumes(item: Element, resources: Resource[], overFloor = false) {
    const space = !isSurface(item) && resources.find(r => r.id === item.resource)?.space;
    return space ? space.colliders.filter(box => !overFloor || !space.floors.some(floor => JSON.stringify(floor) === JSON.stringify(box))).map(box => volume(item, resources, box)) : [volume(item, resources)];
}

function insideModule(child: Instance, parent: Instance, resources: Resource[]): boolean {
    const space = resources.find(r => r.id === parent.resource)?.space;
    if (!space) return false;
    const bounds = volume(child, resources);
    return space.floors.some(box => {
        const floor = volume(parent, resources, box);
        return bounds.low >= floor.high - .03 && bounds.high <= volume(parent, resources).high + .03 &&
            floor.axes.every(([x, z]) => {
                const edge = floor.points.map(p => p[0] * x + p[1] * z);
                return bounds.points.every(p => p[0] * x + p[1] * z >= Math.min(...edge) - .015 && p[0] * x + p[1] * z <= Math.max(...edge) + .015);
            });
    });
}

function overlaps(a: ReturnType<typeof volume>, b: ReturnType<typeof volume>): boolean {
    const tolerance = .015;
    if (a.high <= b.low + tolerance || b.high <= a.low + tolerance) return false;
    return [...a.axes, ...b.axes].every(([x, z]) => {
        const av = a.points.map(p => p[0] * x + p[1] * z), bv = b.points.map(p => p[0] * x + p[1] * z);
        return Math.min(Math.max(...av), Math.max(...bv)) - Math.max(Math.min(...av), Math.min(...bv)) > tolerance;
    });
}

function supportedBy(child: ReturnType<typeof volume>, parent: ReturnType<typeof volume>): boolean {
    if (parent.high - parent.low < .05 || Math.abs(child.low - parent.high) > .03) return false;
    return parent.axes.every(([x, z]) => {
        const edge = parent.points.map(p => p[0] * x + p[1] * z);
        return child.points.every(p => p[0] * x + p[1] * z >= Math.min(...edge) - .015 && p[0] * x + p[1] * z <= Math.max(...edge) + .015);
    });
}

export function validateInteractions(actions: Interaction[], object: Resource, resources: Resource[]): void {
    if (actions.length > 32) throw new Error('Máximo 32 acciones por objeto.');
    const ids = new Set<string>();
    for (const action of actions) {
        if (!action.id || ids.has(action.id) || !action.name.trim() || action.name.length > 100 || !action.group.trim() || action.group.length > 100) throw new Error('Nombre, identificador o grupo de ocupación inválido.');
        ids.add(action.id);
        if (action.point.length !== 3 || !action.point.every(v => Number.isFinite(v) && Math.abs(v) <= 100) || !Number.isFinite(action.orientation)) throw new Error('Punto de interacción inválido.');
        if (!action.conditions.includes('SLOT_FREE') || !action.conditions.includes('REACHABLE') || action.conditions.some(c => !['SLOT_FREE', 'REACHABLE', 'OBJECT_ENABLED'].includes(c))) throw new Error('La acción requiere plaza libre y ruta disponible.');
        if (!action.steps.length || action.steps.length > 32) throw new Error('Definí entre 1 y 32 pasos.');
        const actor = resources.find(r => r.id === action.actorResource && r.type === 'PERSONAJE');
        for (const step of action.steps) {
            if (!Number.isFinite(step.duration) || step.duration <= 0 || step.duration > 3600) throw new Error('Duración inválida: usá entre 0 y 3600 segundos.');
            if (step.kind === 'ACTOR_CLIP' && !(actor ? actor.clips?.includes(step.clip) : resources.some(r => r.type === 'PERSONAJE' && r.clips?.includes(step.clip)))) throw new Error('Ningún personaje disponible contiene esta animación.');
            else if (step.kind === 'OBJECT_CLIP' && !object.clips?.includes(step.clip)) throw new Error('El objeto no contiene esa animación.');
            else if (!['WAIT', 'ACTOR_CLIP', 'OBJECT_CLIP', 'MOVE_LOCAL', 'SET_STATE'].includes(step.kind)) throw new Error('Comportamiento no admitido.');
            if (step.kind === 'MOVE_LOCAL' && (!step.point || step.point.length !== 3 || step.point.some(n => !Number.isFinite(n) || Math.abs(n) > 100))) throw new Error('Destino local inválido.');
            if (step.kind === 'SET_STATE' && typeof step.open !== 'boolean') throw new Error('Definí abierto o cerrado.');
        }
    }
}

export class Construction {
    private past: SceneDocument[] = [];
    private future: SceneDocument[] = [];
    private current: SceneDocument;
    constructor(scene: SceneDocument, private readonly resources: Resource[]) { this.current = structuredClone(scene); }
    get document(): SceneDocument { return structuredClone(this.current); }
    acceptSaved(document: SceneDocument): void { this.current = structuredClone(document); }
    savedWorkplaces(document: SceneDocument): void {
        for (const item of this.current.instances) {
            const saved = document.instances.find(i=>i.id===item.id);
            if (item.actor && saved?.actor) item.actor.workplaceId = saved.actor.workplaceId;
        }
    }
    syncBehavior(document: SceneDocument): void {
        for (const state of [this.current, ...this.past, ...this.future]) for (const item of state.instances) {
            const saved = document.instances.find(i => i.id === item.id);
            if (!saved) continue;
            item.interactions = structuredClone(saved.interactions);
            if (item.actor && saved.actor) {
                item.actor.speed = saved.actor.speed; item.actor.radius = saved.actor.radius;
                item.actor.autonomous = saved.actor.autonomous;
            }
        }
    }
    rename(name: string): void { for (const document of [this.current, ...this.past, ...this.future]) document.name = name; }
    get canUndo(): boolean { return this.past.length > 0; }
    get canRedo(): boolean { return this.future.length > 0; }
    execute(edit: Edit): SceneDocument {
        const next = this.document;
        if (edit.kind === 'room') {
            for (const item of next.instances) if (item.control?.kind === edit.control && (!edit.zone || item.control.zone === edit.zone)) item.control.active = edit.active;
        }
        else if (edit.kind === 'clear') { next.instances = []; next.surfaces = []; }
        else if (edit.kind === 'remove') {
            next.instances = next.instances.filter(i => i.id !== edit.id);
            next.surfaces = next.surfaces.filter(i => i.id !== edit.id);
        } else {
            const item = structuredClone(edit.item);
            if (!item.name.trim() || item.name.length > 150 || item.position.some(v => !Number.isFinite(v) || Math.abs(v) > 100) || !Number.isFinite(item.rotation ?? 0) || Math.abs(item.rotation ?? 0) > 360000) throw new Error('Nombre o posición fuera de los límites del editor (100 m).');
            if (next.instances.length + next.surfaces.length >= 500 && !findElement(next, item.id)) throw new Error('Máximo 500 elementos por escena.');
            if (isSurface(item)) {
                if (item.size.some(v => !Number.isFinite(v) || v < .01 || v > 100) || !/^#[\da-f]{6}$/i.test(item.color)) throw new Error('Dimensiones o color inválidos.');
                if (item.repeat && item.repeat.some(v => !Number.isFinite(v) || v <= 0 || v > 100)) throw new Error('Repetición de textura inválida.');
            } else {
                if (item.scale < .1 || item.scale > 10) throw new Error('Escala uniforme permitida: 0,1 a 10.');
                const resource = this.resources.find(r => r.id === item.resource);
                if (!resource) throw new Error('Recurso no disponible.');
                validateInteractions(item.interactions ?? [], resource, this.resources);
                if (item.actor) {
                    const a = item.actor;
                    if (resource.type !== 'PERSONAJE' || !resource.clips?.includes(a.idleClip) || !resource.clips?.includes(a.walkClip)) throw new Error('Elegí clips de reposo y caminar compatibles.');
                    if (!Number.isFinite(a.radius) || a.radius < .1 || a.radius > 1 || !Number.isFinite(a.speed) || a.speed < .1 || a.speed > 3) throw new Error('Radio o velocidad fuera de rango.');
                    if (a.agentId && next.instances.some(i => i.id !== item.id && i.actor?.agentId === a.agentId)) throw new Error('El agente ya tiene otro personaje en esta apariencia.');
                }
            }
            const old = findElement(next, item.id);
            const spatialChange = !old || JSON.stringify([old.position, old.rotation, isSurface(old) ? old.size : old.scale]) !== JSON.stringify([item.position, item.rotation, isSurface(item) ? item.size : item.scale]);
            if (spatialChange) {
                if (!isSurface(item)) {
                    const base = volume(item, this.resources);
                    let support = base.low;
                    for (const surface of next.surfaces) {
                        if (surface.kind === 'photo' || surface.size[1] > .03) continue;
                        const floor = volume(surface, this.resources);
                        if (floor.high > base.low && floor.high - base.low <= .03 && base.low >= floor.low - .015 && overlaps({ ...base, low: floor.low - 1, high: floor.high + 1 }, floor)) support = Math.max(support, floor.high);
                    }
                    for (const module of next.instances) for (const box of this.resources.find(r => r.id === module.resource)?.space?.floors ?? []) {
                        const floor = volume(module, this.resources, box);
                        if (floor.high > base.low && floor.high - base.low <= .03 && base.low >= floor.low - .015 && overlaps({...base, low: floor.low-1, high: floor.high+1},floor)) support=Math.max(support,floor.high);
                    }
                    item.position[1] += support - base.low;
                }
                const bounds = volume(item, this.resources);
                if (bounds.low < -.25) throw new Error('El elemento quedaría debajo del suelo.');
                const carried: Instance[] = [];
                const moving = new Set([item.id]);
                if (old && !isSurface(old) && !isSurface(item)) {
                    const supports: Element[] = [old];
                    for (let index = 0; index < supports.length; index++) {
                        const support = volume(supports[index], this.resources);
                        for (const child of next.instances) {
                            if (moving.has(child.id) || this.resources.find(r => r.id === child.resource)?.type === 'PERSONAJE') continue;
                            if (supportedBy(volume(child, this.resources), support) || (!isSurface(supports[index]) && insideModule(child, supports[index] as Instance, this.resources))) { moving.add(child.id); supports.push(child); carried.push(child); }
                        }
                    }
                    const angle = (item.rotation - old.rotation) * Math.PI / 180, c = Math.cos(angle), s = Math.sin(angle), ratio = item.scale / old.scale;
                    for (const child of carried) {
                        const x = (child.position[0] - old.position[0]) * ratio, z = (child.position[2] - old.position[2]) * ratio;
                        child.position = [item.position[0] + x * c + z * s, item.position[1] + (child.position[1] - old.position[1]) * ratio, item.position[2] - x * s + z * c];
                        child.rotation += item.rotation - old.rotation;
                        child.scale *= ratio;
                        if (child.scale < .1 || child.scale > 10 || child.position.some(v => !Number.isFinite(v) || Math.abs(v) > 100)) throw new Error('El cambio deja un objeto apoyado fuera de los límites permitidos: ' + child.name);
                    }
                }
                for (const moved of [item, ...carried]) {
                    for (const other of [...next.instances, ...next.surfaces]) {
                        if (moving.has(other.id) || (isSurface(moved) && moved.kind === 'photo') || (isSurface(other) && other.kind === 'photo')) continue;
                        if (isSurface(moved) && isSurface(other) && moved.kind === 'wall' && other.kind === 'wall') continue;
                        if (collisionVolumes(moved, this.resources, isSurface(other) && (other.kind === 'floor' || (!other.kind && other.size[1] <= .3))).some(a => collisionVolumes(other, this.resources, isSurface(moved) && (moved.kind === 'floor' || (!moved.kind && moved.size[1] <= .3))).some(b => overlaps(a, b)))) throw new Error('«' + moved.name + '» colisiona con «' + other.name + '». Ajustá la posición o la altura de apoyo.');
                    }
                }
            }
            if (isSurface(item)) { next.surfaces = next.surfaces.filter(i => i.id !== item.id); next.surfaces.push(item); }
            else { next.instances = next.instances.filter(i => i.id !== item.id); next.instances.push(item); }
        }
        validateScene(next, this.resources);
        const remaining = new Set(next.instances.map(i => i.id));
        next.instances.forEach(i => { if (i.actor?.workplaceId && !remaining.has(i.actor.workplaceId)) i.actor.workplaceId = null; });
        this.past.push(this.current);
        if (this.past.length > 80) this.past.shift();
        this.future = [];
        this.current = next;
        return this.document;
    }
    undo(): SceneDocument { if (this.past.length) { this.future.push(this.current); this.current = this.past.pop()!; } return this.document; }
    redo(): SceneDocument { if (this.future.length) { this.past.push(this.current); this.current = this.future.pop()!; } return this.document; }
}

