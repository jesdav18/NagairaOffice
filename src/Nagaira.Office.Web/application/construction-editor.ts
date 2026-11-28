import { nextCopyName } from '../domain/element-names';
import { Construction, findElement, isSurface, snap, type Element, type Edit } from '../domain/construction';
import type { ScenePayload, SceneRenderer, Selection, Vector, Resource, Interaction, InteractionStep } from '../domain/scene';
import type { CatalogRepository, CatalogResource, CatalogVersion } from '../domain/catalog';

export function startConstruction(renderer: SceneRenderer, catalog: CatalogRepository, changed: (payload: ScenePayload) => void) {
    const el = <T extends HTMLElement>(id: string) => document.getElementById(id) as T;
    const panel = el('editor'), form = el<HTMLFormElement>('edit-properties');
    const input = (name: string) => form.elements.namedItem(name) as HTMLInputElement;
    const number = (name: string) => Number(input(name).value);
    let payload: ScenePayload | undefined, history: Construction | undefined, selected = '', enabled = false, busy = false, dirty = false;
    let savedDocument = '';
    let pending: Element | undefined, actionDraft: Interaction[] = [], actionIndex = -1;
    const notice = (message: unknown) => {
        const text = message instanceof Error ? message.message : String(message);
        el('editor-notice').textContent = text;
        el('placement-feedback').textContent = message instanceof Error ? text : '';
        el('placement-feedback').hidden = !(message instanceof Error);
    };
    const step = () => Number(el<HTMLSelectElement>('editor-snap').value);
    const item = () => payload && findElement(payload.document, selected);
    function cancelPlacement() { pending = undefined; renderer.pointer(null); renderer.preview(null, step()); el('cancel-placement').hidden = true; el('placement-size').hidden = true; el('placement-feedback').hidden = true; }
    function resizePlacement(value: number) {
        if (busy || !pending || isSurface(pending)) return;
        if (!Number.isFinite(value) || value < .1 || value > 10) { notice('La escala debe estar entre 0.1 y 10.'); return; }
        pending.scale = value;
        el<HTMLInputElement>('placement-scale').value = String(value);
        renderer.preview(pending, step());
        notice('Tamaño actualizado. Elegí dónde colocar el objeto.');
    }
    function refreshSelection() {
        const current = item();
        form.hidden = !current;
        form.dataset.kind = current && isSurface(current) ? current.kind ?? 'surface' : 'object';
        el('editor-no-selection').hidden = !!current;
        if (!current) return;
        input('name').value = current.name;
        ['x', 'y', 'z'].forEach((key, i) => input(key).value = current.position[i].toFixed(3));
        input('rotation').value = String(current.rotation ?? 0);
        el('surface-properties').hidden = !isSurface(current);
        el('instance-properties').hidden = isSurface(current);
        el('surface-properties').querySelectorAll<HTMLInputElement>('input').forEach(field => field.disabled = !isSurface(current));
        el('instance-properties').querySelectorAll<HTMLInputElement>('input').forEach(field => field.disabled = isSurface(current));
        if (isSurface(current)) {
            ['width', 'height', 'depth'].forEach((key, i) => input(key).value = String(current.size[i]));
            input('color').value = current.color;
            input('roughness').value = String(current.roughness);
            input('opacity').value = String(current.opacity);
            input('repeat').value = String(current.repeat?.[0] ?? 1);
        } else { input('scale').value = String(current.scale); input('enabled').checked = current.enabled ?? true; }
    }
    function refresh() {
        if (!payload || !history) return;
        el<HTMLButtonElement>('editor-undo').disabled = !history.canUndo || busy;
        el<HTMLButtonElement>('editor-redo').disabled = !history.canRedo || busy;
        el('editor-state').textContent = dirty ? 'Cambios temporales · sin guardar' : 'Sin cambios pendientes';
        changed(payload);
        refreshSelection();
    }
    async function render(document: ScenePayload['document'], selection = selected) {
        if (!payload) return;
        const previous = payload.document;
        payload.document = document;
        try { await renderer.update(payload); }
        catch (error) { payload.document = previous; throw error; }
        selected = selection;
        renderer.select(selected || null);
        dirty = JSON.stringify(payload.document) !== savedDocument;
        refresh();
    }
    async function execute(edit: Edit, selection = selected) {
        if (busy || !history || !payload) return false;
        busy = true;
        let applied = false;
        try {
            const next = history.execute(edit); applied = true;
            await render(next, selection);
            notice('Cambio aplicado. Podés deshacerlo.');
            return true;
        } catch (error) { if (applied) history.undo(); notice(error); return false; }
        finally { busy = false; refresh(); }
    }
    function activate() {
        if (!payload) return;
        enabled = true; panel.hidden = false; document.body.classList.add('building');
        window.dispatchEvent(new Event('nagaira-construction-changed'));
        el('open-editor').setAttribute('aria-pressed', 'true');
        renderer.showGrid(true); el('grid').setAttribute('aria-pressed', 'true'); refresh();
    }
    function place(element: Element) {
        activate(); pending = structuredClone(element);
        el('placement-size').hidden = isSurface(pending);
        if (!isSurface(pending)) el<HTMLInputElement>('placement-scale').value = String(pending.scale);
        renderer.preview(pending, step());
        el('cancel-placement').hidden = false;
        notice('Hacé clic en la cuadrícula para colocar «' + element.name + '». Escape cancela.');
        renderer.pointer(point => {
            if (busy || !pending) return;
            const next = structuredClone(pending);
            next.position[0] = snap(point[0], step()); next.position[2] = snap(point[2], step());
            void execute({ kind: 'put', item: next }, next.id).then(success => {
                if (success) cancelPlacement();
            });
        }, point => {
            if (!pending || !payload || busy) return false;
            const candidate = structuredClone(pending);
            candidate.position[0] = snap(point[0], step()); candidate.position[2] = snap(point[2], step());
            try { new Construction(payload.document, payload.resources).execute({kind:'put', item:candidate}); notice('Espacio disponible. Hacé clic para colocar.'); return true; }
            catch (error) { notice(error); return false; }
        });
    }
    el('open-editor').addEventListener('click', () => {
        if (enabled) { enabled = false; panel.hidden = true; document.body.classList.remove('building'); el('open-editor').setAttribute('aria-pressed', 'false'); cancelPlacement(); window.dispatchEvent(new Event('nagaira-construction-changed')); }
        else activate();
    });
    el('cancel-placement').addEventListener('click', () => { cancelPlacement(); notice('Colocación cancelada.'); });
    el('placement-scale').addEventListener('input', () => resizePlacement(Number(el<HTMLInputElement>('placement-scale').value)));
    el('placement-smaller').addEventListener('click', () => { if (pending && !isSurface(pending)) resizePlacement(Math.max(.1, pending.scale / 2)); });
    el('placement-larger').addEventListener('click', () => { if (pending && !isSurface(pending)) resizePlacement(Math.min(10, pending.scale * 2)); });
    el('editor-floor').addEventListener('click', () => place({ id: crypto.randomUUID(), name: 'Piso', kind: 'floor', position: [0, -.05, 0], size: [Number(el<HTMLInputElement>('build-width').value), .1, Number(el<HTMLInputElement>('build-depth').value)], color: el<HTMLInputElement>('build-color').value, roughness: .8, opacity: 1 }));
    el('editor-wall').addEventListener('click', () => place({ id: crypto.randomUUID(), name: 'Pared', kind: 'wall', position: [0, Number(el<HTMLInputElement>('build-height').value) / 2, 0], size: [Number(el<HTMLInputElement>('build-width').value), Number(el<HTMLInputElement>('build-height').value), .15], color: el<HTMLInputElement>('build-color').value, roughness: .9, opacity: 1 }));
    el('editor-library').addEventListener('click', () => el('open-catalog').click());
    el('editor-move').addEventListener('click', () => { const current = item(); if (current) place(current); });
    el('editor-copy').addEventListener('click', () => { const current = item(); if (current) place({ ...structuredClone(current), id: crypto.randomUUID(), name: current.name + ' · copia' }); });
    el('editor-delete').addEventListener('click', () => { if (item()) void execute({ kind: 'remove', id: selected }, ''); });
    el('editor-rotate').addEventListener('click', () => {
        if (pending) { pending.rotation = ((pending.rotation ?? 0) + 90) % 360; renderer.preview(pending, step()); notice('Rotación de colocación: ' + pending.rotation + '°'); }
        else { const current = item(); if (current) void execute({ kind: 'put', item: { ...current, rotation: ((current.rotation ?? 0) + 90) % 360 } }); }
    });
    async function travel(direction: 'undo' | 'redo') {
        if (busy || !history) return;
        cancelPlacement(); busy = true;
        try { await render(history[direction]()); notice(direction === 'undo' ? 'Cambio deshecho.' : 'Cambio rehecho.'); }
        catch (error) { history[direction === 'undo' ? 'redo' : 'undo'](); notice(error); }
        finally { busy = false; refresh(); }
    }
    el('editor-undo').addEventListener('click', () => void travel('undo'));
    el('editor-redo').addEventListener('click', () => void travel('redo'));
    form.addEventListener('submit', event => {
        event.preventDefault(); const current = item(); if (!current) return;
        const next = structuredClone(current);
        next.name = input('name').value.trim(); next.position = ['x', 'y', 'z'].map(key => number(key)) as Vector; next.rotation = number('rotation');
        if (isSurface(next)) {
            next.size = ['width', 'height', 'depth'].map(key => number(key)) as Vector;
            if ((next.kind === 'wall' || (!next.kind && next.cutawayNormal && next.cutawayNormal[1] === 0)) && isSurface(current) && number('y') === Number(current.position[1].toFixed(3))) {
                next.position[1] = current.position[1] + (next.size[1] - current.size[1]) / 2;
            }
            next.color = input('color').value; next.roughness = number('roughness'); next.opacity = number('opacity'); next.repeat = [number('repeat'), number('repeat')];
        } else { next.scale = number('scale'); next.enabled = input('enabled').checked; }
        void execute({ kind: 'put', item: next });
    });
    el('editor-remove-texture').addEventListener('click', () => { const current = item(); if (current && isSurface(current)) { const next = structuredClone(current); delete next.texture; void execute({ kind: 'put', item: next }); } });
    window.addEventListener('keydown', event => {
        if (!enabled || document.querySelector('dialog[open]') || (event.target as HTMLElement).closest('input,select,textarea')) return;
        if (event.key === 'Escape') { cancelPlacement(); notice('Colocación cancelada.'); }
        if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'z') { event.preventDefault(); void travel(event.shiftKey ? 'redo' : 'undo'); }
        else if (event.key.toLowerCase() === 'r') el('editor-rotate').click();
        else if (event.key === 'Delete') el('editor-delete').click();
    });
    window.addEventListener('beforeunload', event => { if (dirty) event.preventDefault(); });

    const actions = el<HTMLDialogElement>('interactions-dialog'), actionForm = el<HTMLFormElement>('interaction-form');
    const af = (name: string) => actionForm.elements.namedItem(name) as HTMLInputElement;
    function updateGuide() {
        const current = item(); if (!current || isSurface(current) || !payload) return;
        const pivot = payload.resources.find(r => r.id === current.resource)!.pivot;
        const local = ['x', 'y', 'z'].map((key, i) => (Number(af(key).value) - pivot[i]) * current.scale);
        const angle = current.rotation * Math.PI / 180;
        renderer.guide([current.position[0] + local[0] * Math.cos(angle) + local[2] * Math.sin(angle), current.position[1] + local[1], current.position[2] - local[0] * Math.sin(angle) + local[2] * Math.cos(angle)], current.rotation + Number(af('orientation').value));
    }
    actionForm.addEventListener('input', updateGuide);
    function showActions() {
        const list = el('interaction-list'); list.replaceChildren();
        actionDraft.forEach((action, index) => {
            const button = document.createElement('button'); button.type = 'button'; button.textContent = action.name;
            button.addEventListener('click', () => editAction(index)); list.append(button);
        });
    }
    function clipOptions(select: HTMLSelectElement, clips: string[], value: string) {
        select.replaceChildren(new Option('Elegí un clip', ''), ...clips.map(c => new Option(c, c))); select.value = value;
    }
    function addStep(step: InteractionStep) {
        const row = document.createElement('div'); row.className = 'interaction-step';
        const kind = document.createElement('select'); kind.setAttribute('aria-label', 'Tipo de paso');
        kind.append(new Option('Esperar', 'WAIT'), new Option('Animación personaje', 'ACTOR_CLIP'), new Option('Animación objeto', 'OBJECT_CLIP')); kind.value = step.kind;
        const clip = document.createElement('select'); clip.setAttribute('aria-label', 'Animación');
        const duration = document.createElement('input'); duration.type = 'number'; duration.min = '.01'; duration.max = '3600'; duration.step = '.01'; duration.value = String(step.duration); duration.required = true; duration.setAttribute('aria-label', 'Duración en segundos');
        const points = [0, 1, 2].map(i => { const input = document.createElement('input'); input.type = 'number'; input.step = '.01'; input.min = '-100'; input.max = '100'; input.value = String(step.point?.[i] ?? 0); input.dataset.point = String(i); input.setAttribute('aria-label', 'Destino local ' + ['X', 'Y', 'Z'][i]); return input; });
        const open = document.createElement('input'); open.type = 'checkbox'; open.checked = step.open ?? false; open.dataset.open = 'true'; open.setAttribute('aria-label', 'Paso abierto');
        const stateLabel = document.createElement('label'); stateLabel.textContent = 'Paso abierto'; stateLabel.append(open);
        const remove = document.createElement('button'); remove.type = 'button'; remove.textContent = 'Quitar'; remove.addEventListener('click', () => row.remove());
        const up = document.createElement('button'); up.type = 'button'; up.textContent = '↑'; up.setAttribute('aria-label', 'Subir paso'); up.addEventListener('click', () => { if (row.previousElementSibling) row.parentElement!.insertBefore(row, row.previousElementSibling); });
        const update = () => {
            const current = item();
            const resourceId = kind.value === 'ACTOR_CLIP' ? af('actor').value : current && !isSurface(current) ? current.resource : '';
            clipOptions(clip, payload?.resources.find(r => r.id === resourceId)?.clips ?? [], clip.value || step.clip);
            clip.disabled = !['ACTOR_CLIP', 'OBJECT_CLIP'].includes(kind.value); clip.required = !clip.disabled;
            points.forEach(input => { input.hidden = kind.value !== 'MOVE_LOCAL'; input.required = kind.value === 'MOVE_LOCAL'; }); stateLabel.hidden = kind.value !== 'SET_STATE';
        };
        kind.addEventListener('change', update); row.append(kind, clip, duration, up, remove, ...points, stateLabel); el('interaction-steps').append(row); update();
    }
    function editAction(index: number) {
        actionIndex = index;
        const action = actionDraft[index]; actionForm.reset();
        af('name').value = action?.name ?? ''; af('group').value = action?.group ?? 'puesto-1';
        ['x', 'y', 'z'].forEach((key, i) => af(key).value = String(action?.point[i] ?? 0));
        af('orientation').value = String(action?.orientation ?? 0);
        const actor = af('actor') as unknown as HTMLSelectElement;
        actor.replaceChildren(new Option('Sin personaje vinculado', ''), ...(payload?.resources.filter(r => r.type === 'PERSONAJE').map(r => new Option(r.name ?? r.id, r.id)) ?? [])); actor.value = action?.actorResource ?? '';
        af('enabled').checked = action?.conditions.includes('OBJECT_ENABLED') ?? true;
        el('interaction-steps').replaceChildren(); (action?.steps ?? [{ kind: 'WAIT' as const, clip: '', duration: 1 }]).forEach(addStep);
        updateGuide();
    }
    el('editor-interactions').addEventListener('click', () => {
        const current = item(); if (!current || isSurface(current)) return;
        actionDraft = structuredClone(current.interactions ?? []); showActions(); editAction(-1); el('interaction-notice').textContent = ''; actions.showModal();
    });
    el('interaction-new').addEventListener('click', () => editAction(-1));
    el('interaction-add-step').addEventListener('click', () => addStep({ kind: 'WAIT', clip: '', duration: 1 }));
    af('actor').addEventListener('change', () => el('interaction-steps').querySelectorAll<HTMLSelectElement>('.interaction-step > select:first-child').forEach(select => select.dispatchEvent(new Event('change'))));
    el('interaction-remove').addEventListener('click', () => { if (actionIndex >= 0) actionDraft.splice(actionIndex, 1); showActions(); editAction(-1); });
    actionForm.addEventListener('submit', event => {
        event.preventDefault();
        const action: Interaction = { id: actionDraft[actionIndex]?.id ?? crypto.randomUUID(), name: af('name').value.trim(), point: ['x', 'y', 'z'].map(k => Number(af(k).value)) as Vector, orientation: Number(af('orientation').value), actorResource: af('actor').value, group: af('group').value.trim(), conditions: ['SLOT_FREE', 'REACHABLE', ...(af('enabled').checked ? ['OBJECT_ENABLED' as const] : [])], steps: [...el('interaction-steps').children].map(row => { const controls = row.querySelectorAll('select,input'); return { kind: (controls[0] as HTMLSelectElement).value as InteractionStep['kind'], clip: (controls[1] as HTMLSelectElement).value, duration: Number((controls[2] as HTMLInputElement).value), point: [...row.querySelectorAll<HTMLInputElement>('[data-point]')].map(input => Number(input.value)) as Vector, open: row.querySelector<HTMLInputElement>('[data-open]')!.checked }; }) };
        if (actionIndex < 0) actionDraft.push(action); else actionDraft[actionIndex] = action;
        showActions(); editAction(-1); el('interaction-notice').textContent = 'Acción añadida al borrador. Aplicá al objeto para validar y confirmar.';
    });
    el('interaction-apply').addEventListener('click', async () => {
        const current = item(); if (!current || isSurface(current)) return;
        await execute({ kind: 'put', item: { ...current, interactions: structuredClone(actionDraft) } });
        el('interaction-notice').textContent = el('editor-notice').textContent;
    });
    el('interaction-close').addEventListener('click', () => actions.close());
    actions.addEventListener('close', () => renderer.guide(null));

    return {
        async controlRoom(zone: string | undefined, control: 'light' | 'blind', active: boolean) {
            if (busy || !history || !payload) return false;
            payload.document = history.execute({kind: 'room', zone, control, active});
            renderer.roomControls(payload.document);
            dirty = JSON.stringify(payload.document) !== savedDocument;
            refresh();
            return true;
        },
        dirty() { return dirty; },
        async configureActor(id: string, actor: import('../domain/scene').ActorConfiguration) {
            const current = payload?.document.instances.find(i => i.id === id);
            if (!current) return false;
            return execute({kind:'put', item: {...current, actor}}, id);
        },
        rename(name: string) {
            if (!payload) return;
            payload.document.name = name; history?.rename(name);
            if (savedDocument) { const baseline = JSON.parse(savedDocument); baseline.name = name; savedDocument = JSON.stringify(baseline); }
            refresh();
        },
        syncBehavior(document: ScenePayload['document']) {
            if (!payload || !history) return;
            const wasDirty = dirty;
            history.syncBehavior(document); payload.document = history.document;
            if (!wasDirty) savedDocument = JSON.stringify(payload.document);
            refresh();
        },
        saved(document: ScenePayload['document']) { history?.acceptSaved(document); if (payload) payload.document = history?.document ?? structuredClone(document); savedDocument = JSON.stringify(payload?.document ?? document); dirty = false; refresh(); },
        capture() { if (!payload || !history) throw new Error('La escena todavia no esta lista.'); return structuredClone(payload.document); },
        loading(value: boolean) { busy = value; panel.inert = value; el<HTMLButtonElement>('open-editor').disabled = value; if (value) cancelPlacement(); },
        reset(next: ScenePayload, draft = false) { cancelPlacement(); payload = next; history = new Construction(next.document, next.resources); savedDocument = draft ? '' : JSON.stringify(next.document); selected = ''; dirty = draft; refresh(); },
        select(selection: Selection | null) { selected = selection?.id ?? ''; refreshSelection(); },
        canLeave() { return !busy && (!dirty || confirm('Hay cambios temporales. ¿Descartarlos y cambiar de escena?')); },
        async use(resource: CatalogResource, version: CatalogVersion, character?: {name: string; agentId: string | null; workplaceId?: string | null}) {
            if (!payload || busy) throw new Error('Esperá a que termine la carga de la escena.');
            if (version.estado !== 'PUBLICADA') throw new Error('Publicá la versión antes de utilizarla.');
            const used = new Set([...payload.document.instances.flatMap(i => [i.resource, ...(i.interactions ?? []).map(a => a.actorResource)]), ...payload.document.surfaces.flatMap(s => s.texture ? [s.texture] : [])]);
            const owners = payload.resources.filter(r => r.scope === 'OFICINA' && used.has(r.id)).map(r => r.officeId);
            if (resource.oficinaId && owners.some(id => id !== resource.oficinaId)) throw new Error('No se pueden mezclar recursos privados de distintas oficinas. Empezá una escena nueva.');
            busy = true;
            try {
                const bytes = await catalog.file(version.id);
                const hash = [...new Uint8Array(await crypto.subtle.digest('SHA-256', bytes))].map(v => v.toString(16).padStart(2, '0')).join('');
                if (hash !== version.hash) throw new Error('El archivo no coincide con la versión publicada.');
                const metadata = JSON.parse(version.manifiestoJson);
                if (!payload.resources.some(r => r.id === version.id)) {
                    const entry: Resource = { id: version.id, name: resource.nombre, uri: '', sha256: hash, scope: resource.oficinaId ? 'OFICINA' : 'GLOBAL', officeId: resource.oficinaId ?? undefined, pivot: metadata.pivote ?? [0, 0, 0], bounds: metadata.minimo && metadata.maximo ? { min: metadata.minimo, max: metadata.maximo } : undefined, type: resource.tipo, space: metadata.espacio ?? undefined, clips: (metadata.animaciones ?? []).map((a: { nombre: string }) => a.nombre) };
                    payload.resources.push(entry);
                }
                if (version.mime === 'model/gltf-binary') {
                    payload.binaries.set(version.id, bytes);
                    await renderer.update(payload);
                    const clips = payload.resources.find(r => r.id === version.id)?.clips ?? [];
                    if (character && (!clips.includes('idle') || !clips.includes('walk'))) throw new Error('Este personaje necesita animaciones idle y walk para las rutinas compartidas.');
                    place({ id: crypto.randomUUID(), name: character?.name || resource.nombre, resource: version.id, position: [0, Number(el<HTMLInputElement>('build-elevation').value), 0], rotation: 0, scale: 1,
                        ...(character ? {actor:{agentId:character.agentId,workplaceId:character.workplaceId??null,idleClip:'idle',walkClip:'walk',radius:.22,speed:.85,autonomous:true}} : {}) });
                } else {
                    if (!payload.images.has(version.id)) payload.images.set(version.id, await createImageBitmap(new Blob([bytes], { type: version.mime }), { imageOrientation: 'flipY' }));
                    if (resource.tipo === 'TEXTURA') {
                        const current = item();
                        if (!current || !isSurface(current)) throw new Error('Seleccioná primero el piso o pared que querés revestir.');
                        busy = false; await execute({ kind: 'put', item: { ...current, texture: version.id, color: '#ffffff' } });
                    } else {
                        const bitmap = payload.images.get(version.id)!;
                        const current = item();
                        if (current && isSurface(current) && current.kind === 'photo') {
                            busy = false;
                            await execute({ kind: 'put', item: { ...current, texture: version.id, color: '#ffffff' } });
                        } else {
                            place({ id: crypto.randomUUID(), name: resource.nombre, kind: 'photo', position: [0, 1.5, 0], size: [1, bitmap.height / bitmap.width, .015], color: '#ffffff', roughness: .8, opacity: 1, texture: version.id });
                        }
                    }
                }
                activate();
            } finally { busy = false; refresh(); }
        }
    };
}
