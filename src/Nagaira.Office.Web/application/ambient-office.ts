import { AmbientRequestError, type AmbientRepository, type AmbientWorkspace, type AmbientFrame, type AgentState } from '../domain/ambient';
import type { ActorConfiguration } from '../domain/scene';
import Swal from 'sweetalert2';
import { AmbientPresentation } from './ambient-presentation';
import type { PlaybackPhase } from './ambient-playback';

export function startAmbient(repository: AmbientRepository, workspace: AmbientWorkspace, ensure: () => Promise<boolean>, saveCurrent?: () => Promise<boolean>) {
    const el = <T extends HTMLElement>(id: string) => document.getElementById(id) as T;
    const panel = el('ambient-panel'), actors = el<HTMLSelectElement>('ambient-actor'), actions = el<HTMLSelectElement>('ambient-action');
    const config = el<HTMLDialogElement>('actor-dialog'), form = el<HTMLFormElement>('actor-form');
    const field = (name: string) => form.elements.namedItem(name) as HTMLInputElement;
    let latestFrame = '';
    let actorStateKey = '';
    let showLabels = false;
    const presentation = new AmbientPresentation(workspace, () => showLabels, renderActorState, renderPlaybackPhase);
    let manuallyStopped = false, starting = false;
    let office = '', revision = '', token = 0, timer: ReturnType<typeof setTimeout> | undefined, observing = false, frame: AmbientFrame | undefined, agents: AgentState[] = [];
    const message = (error: unknown) => el('ambient-notice').textContent = error instanceof Error ? error.message : String(error);
    async function openSave() {
        if (!saveCurrent) return;
        const button = el<HTMLButtonElement>('ambient-save');
        button.disabled = true; button.textContent = 'Guardando…';
        try {
            if (await saveCurrent()) { choices(); if (!observing && !starting) await observe(true); }
        } catch (error) { await Swal.fire({icon:'error',titleText:'No se pudo guardar',text:error instanceof Error ? error.message : String(error),heightAuto:false,customClass:{popup:'office-alert'}}); }
        finally { button.disabled = false; button.textContent = 'Guardar y activar personajes'; }
    }
    el('ambient-save').addEventListener('click', openSave);
    el('character-chat-close').onclick = () => el<HTMLDialogElement>('character-chat-dialog').close();
    async function openCharacterChat(actorId: string) {
        if (!await ensure()) return;
        const selected = workspace.capture().instances.find(i => i.id === actorId);
        const agentId = selected?.actor?.agentId;
        if (!agentId) { await Swal.fire({icon:'info',titleText:'Asigna un agente al personaje',text:'Abre Configurar personaje y agente y selecciona su agente.',heightAuto:false}); return; }
        const frame = el<HTMLIFrameElement>('character-chat-frame');
        const url = '/character-chat.html?v=orchestration-er-2&office=' + encodeURIComponent(office) + '&agent=' + encodeURIComponent(agentId) + '&name=' + encodeURIComponent(selected!.name);
        if (frame.getAttribute('src') !== url) frame.src = url;
        el('character-chat-title').textContent = selected!.name;
        el<HTMLDialogElement>('character-chat-dialog').showModal();
    }
    el('ambient-chat').addEventListener('click', () => void openCharacterChat(actors.value));
    el('selection-chat').addEventListener('click', () => {
        const actorId = el('selection-chat').dataset.actor;
        if (actorId) void openCharacterChat(actorId);
    });
    function detach() {
        repository.release?.(office);
        token++; starting = false; observing = false; clearTimeout(timer); presentation.clear(); latestFrame = '';
        el('ambient-session').textContent = workspace.dirty() ? 'Cambios sin guardar' : manuallyStopped ? 'Ambiente detenido' : 'Sin conexi\u00f3n al ambiente';
        el('ambient-stop').hidden = true;
        el('ambient-states').replaceChildren();
        actorStateKey = '';
        el('ambient-save').hidden = !workspace.dirty();
        el('ambient-start').hidden = workspace.dirty();
        el<HTMLButtonElement>('ambient-do').disabled = true; el<HTMLButtonElement>('ambient-cancel').disabled = true;
        message('');
    }
    function choices() {
        const document = workspace.capture(), resources = workspace.resources(), previous = actors.value, previousAction = actions.value;
        actors.replaceChildren(...document.instances.filter(i => resources.find(r => r.id === i.resource)?.type === 'PERSONAJE').map(i => new Option(i.name, i.id)));
        if ([...actors.options].some(o => o.value === previous)) actors.value = previous;
        const selected=document.instances.find(i=>i.id===actors.value);
        const actorResource=resources.find(r=>r.id===selected?.resource);
        actions.replaceChildren(new Option('Elegí una actividad', ''), ...document.instances.flatMap(i => (i.interactions ?? []).filter(a=>(!a.actorResource||a.actorResource===actorResource?.id)&&a.steps.every(s=>s.kind!=='ACTOR_CLIP'||actorResource?.clips?.includes(s.clip))).map(action => new Option(i.name + ' · ' + action.name, i.id + '/' + action.id))));
        if ([...actions.options].some(option => option.value === previousAction)) actions.value = previousAction;
        for(const id of ['ambient-configure','ambient-do','ambient-cancel','ambient-start'])el<HTMLButtonElement>(id).disabled=!selected;
        el<HTMLButtonElement>('ambient-do').disabled = !observing || !actions.value;
        el<HTMLButtonElement>('ambient-cancel').disabled = !observing || !selected;
        renderRuntimeStatus();
    }
    actors.addEventListener('change', () => { choices(); if (observing) presentation.refresh(); });
    actions.addEventListener('change', () => {
        el<HTMLButtonElement>('ambient-do').disabled = !observing || !actions.value;
        renderRuntimeStatus();
    });
    el('ambient-close').onclick = () => { panel.hidden = true; el('open-ambient').focus(); };
    for (const prefix of ['ambient', 'actor']) {
        const button = el(prefix + '-info'), help = el(prefix + '-help');
        button.onclick = () => { help.hidden = !help.hidden; button.setAttribute('aria-expanded', String(!help.hidden)); };
    }

    function renderRuntimeStatus(): boolean {
        const status = repository.runtimeStatus?.(office);
        if (!status) return false;
        const suspended = !status.permiteReproduccion;
        if (suspended) presentation.suspend();
        const labels: Record<string, string> = {
            RECUPERANDO: 'Recuperando el ambiente...',
            PREPARANDO: 'Preparando el ambiente...',
            CARGANDO: 'Cargando el ambiente...',
            PERSISTIENDO: 'Confirmando la actividad...',
            CERRANDO: 'Cerrando el ambiente...',
            SUSPENDIDA: 'Ambiente suspendido',
            SUSPENDIDAPORPERSISTENCIA: 'Esperando confirmar el estado del ambiente',
            DEGRADADA: 'Ambiente con persistencia pendiente',
            DETENIDA: 'Ambiente detenido',
            SIN_CONEXION: 'Sin conexi?n con el ambiente'
        };
        const degraded = status.estadoAnfitrion === 'DEGRADADO' || status.estado === 'DEGRADADA' || status.estado === 'SIN_CONEXION';
        if (suspended || degraded) {
            el('ambient-session').textContent = status.estadoAnfitrion === 'RECUPERANDO'
                ? labels.RECUPERANDO : labels[status.estado] ?? 'Ambiente con recuperaci?n pendiente';
            if (degraded && !labels[status.estado]) el('ambient-session').textContent = 'Anfitri?n con servicio degradado';
            message(status.motivo ?? (suspended && status.estado !== 'DETENIDA'
                ? 'La reproducci?n se reanudar? cuando el anfitri?n confirme que puede continuar.' : ''));
        }
        el<HTMLButtonElement>('ambient-do').disabled = !observing || suspended || degraded || !actions.value;
        el<HTMLButtonElement>('ambient-cancel').disabled = !observing || suspended || degraded;
        return suspended || degraded;
    }

    repository.onRuntimeStatus?.((selectedOffice) => {
        if (selectedOffice === office && (observing || starting)) renderRuntimeStatus();
    });

    function renderPlaybackPhase(phase: PlaybackPhase) {
        if (renderRuntimeStatus()) return;
        const labels: Record<PlaybackPhase, string> = {
            preparing: 'Preparando reproducci\u00f3n...',
            playing: 'Reproduciendo actividades',
            waiting: 'Esperando nuevos cuadros'
        };
        el('ambient-session').textContent = labels[phase];
    }

    function render(next: AmbientFrame | null, interrupt = false) {
        if (!next) {
            renderRuntimeStatus();
            return;
        }
        if (next.generacion !== frame?.generacion || next.resincronizar) {
            latestFrame = '';
            interrupt = true;
        }
        if (next.revisionId !== revision) { detach(); message('La apariencia seleccionada cambió. Abrí su revisión actual para continuar.'); return; }
        if (frame?.sesionId === next.sesionId && latestFrame && Date.parse(next.horaServidor) < Date.parse(latestFrame)) return;
        latestFrame = next.horaServidor; frame = next; agents = next.agentes;
        message('');
        if (next.estado === 'ACTIVA') {
            if (repository.runtimeStatus?.(office)?.permiteReproduccion !== false) {
                presentation.receive(next, interrupt);
            } else {
                presentation.suspend();
            }
        } else {
            presentation.clear();
            el('ambient-session').textContent = 'Ambiente detenido';
        }
        el('ambient-stop').hidden = next.estado !== 'ACTIVA';
        el('ambient-save').hidden = true;
        el('ambient-start').hidden = next.estado === 'ACTIVA';
        el<HTMLButtonElement>('ambient-do').disabled = !observing || !actions.value;
        el<HTMLButtonElement>('ambient-cancel').disabled = !observing;
        renderRuntimeStatus();
    }
    function renderActorState(next: AmbientFrame) {
        const selected = next.actores.find(actor => actor.instanciaId === actors.value);
        const selectedAgent = next.agentes.find(agent => agent.id === selected?.agenteId);
        const key = JSON.stringify([selected?.instanciaId, selected?.detalle, selectedAgent?.nombre, selectedAgent?.estado]);
        if (key === actorStateKey) return;
        actorStateKey = key;
        const list = el('ambient-states');
        list.replaceChildren();
        for (const actor of next.actores.filter(actor => actor.instanciaId === actors.value)) {
            const row = document.createElement('div');
            row.className = 'character-status-card';
            const agent = next.agentes.find(a => a.id === actor.agenteId);
            const label = document.createElement('span');
            label.className = 'character-status-label'; label.textContent = 'Actividad actual';
            const activity = document.createElement('strong');
            activity.textContent = actor.detalle || 'En reposo';
            const footer = document.createElement('div'); footer.className = 'character-status-footer';
            const name = document.createElement('span'); name.textContent = agent ? agent.nombre : 'Personaje ambiental';
            const badge = document.createElement('span'); badge.className = 'character-status-badge';
            const labels: Record<string, string> = { EN_CURSO: 'En curso', COMPLETADA: 'Completada', FALLIDA: 'Fallida', PENDIENTE: 'Pendiente', CANCELADA: 'Cancelada' };
            badge.textContent = agent ? (agent.estado ? labels[agent.estado] ?? agent.estado.replaceAll('_', ' ').toLowerCase() : 'Sin tareas') : 'Autónomo';
            badge.dataset.state = agent?.estado ?? 'AMBIENTAL';
            footer.append(name, badge); row.append(label, activity, footer); list.append(row);
        }
    }
    async function poll(generation: number) {
        if (!observing || generation !== token) return;
        const requestedAt = performance.now();
        try { const next = await repository.state(office); if (generation === token) render(next); }
        catch (error) {
            if (generation !== token) return;
            if (!(error instanceof TypeError) && !(error instanceof AmbientRequestError && error.recoverable)) {
                detach();
                message(error);
                return;
            }
            message('Conexi\u00f3n interrumpida. Conservando el \u00faltimo estado mientras se recuperan los cuadros.');
        }
        if (observing && generation === token) timer = setTimeout(() => void poll(generation), Math.max(0, (repository.pollInterval?.(office) ?? 750) - (performance.now() - requestedAt)));
    }
    function canAutoStart() {
        if (!office || !revision || manuallyStopped || document.hidden || document.body.classList.contains('building') || config.open || workspace.dirty()) return false;
        const resources = workspace.resources();
        return workspace.capture().instances.some(i=>resources.find(r=>r.id===i.resource)?.type==='PERSONAJE');
    }
    function autoStart() { if (!starting && !observing && canAutoStart()) void observe(true); }
    async function observe(start: boolean) {
        if (!office || !revision || starting) return;
        if (workspace.dirty()) {
            detach();
            await openSave();
            return;
        }
        detach(); const generation = token, selectedOffice = office, selectedRevision = revision;
        starting = true;
        presentation.begin();
        el('ambient-session').textContent = 'Activando personajes...';
        try {
            if (!await ensure()) { if (generation === token) detach(); return; }
            if (generation !== token) return;
            const preferences = await fetch('/api/comportamiento/' + selectedOffice, {cache:'no-store'});
            if (!preferences.ok) throw new Error('No se pudo cargar la preferencia de etiquetas.');
            const settings = await preferences.json();
            if (generation !== token) return;
            showLabels = settings.environment.MostrarEtiquetasPersonajes === true;
            presentation.requesting();
            const next = start ? await repository.start(selectedOffice, selectedRevision) : await repository.state(selectedOffice);
            if (generation !== token) return;
            presentation.activated();
            observing = true;
            renderPlaybackPhase('preparing');
            render(next);
            if (observing) void poll(generation);
        } catch (error) {
            if (generation === token) {
                if ((error instanceof TypeError || error instanceof AmbientRequestError && error.recoverable)
                    && repository.runtimeStatus?.(office)) {
                    observing = true;
                    renderRuntimeStatus();
                    void poll(generation);
                } else {
                    detach();
                    message(error);
                }
            }
        }
        finally { if (generation === token) starting = false; }
    }
    el('open-ambient').addEventListener('click', () => {
        panel.hidden = !panel.hidden;
        if (!panel.hidden) { try { choices(); } catch { message('Esperá a que termine de cargar la escena.'); return; } if (workspace.dirty()) detach(); message(''); }
    });
    el('ambient-start').addEventListener('click', () => { manuallyStopped = false; void observe(true); });
    el('ambient-stop').addEventListener('click', async () => {
        if (!office || !await ensure()) return;
        const selectedOffice=office;manuallyStopped=true;detach();const generation=token;
        el<HTMLButtonElement>('ambient-start').disabled=true;
        try {
            const stopped=await repository.stop(selectedOffice);
            if(generation===token)render(stopped);
        } catch(error) { if(generation===token){message(error);el('ambient-session').textContent='No se pudo detener';} }
        finally { if(generation===token)el<HTMLButtonElement>('ambient-start').disabled=false; }
    });
    el('ambient-do').addEventListener('click', async () => {
        if (!observing || !actions.value) { message('Iniciá el ambiente y elegí una acción.'); return; }
        const [object, action] = actions.value.split('/');
        try { const generation = token; const next = await repository.order(office, actors.value, object, action, false); if (generation === token) { render(next, true); } } catch (error) { void Swal.fire({icon:'error',titleText:'No se pudo realizar la actividad',text:error instanceof Error ? error.message : String(error),heightAuto:false,customClass:{popup:'office-alert'}}); }
    });
    el('ambient-cancel').addEventListener('click', async () => {
        if (!observing) return;
        try { const generation = token; const next = await repository.order(office, actors.value, null, null, true); if (generation === token) { render(next, true); } } catch (error) { void Swal.fire({icon:'error',titleText:'No se pudo realizar la actividad',text:error instanceof Error ? error.message : String(error),heightAuto:false,customClass:{popup:'office-alert'}}); }
    });
    el('ambient-configure').addEventListener('click', async () => {
        const actor = workspace.capture().instances.find(i => i.id === actors.value); if (!actor) { message('Importá un personaje GLB animado desde el catálogo y colocalo en la escena.'); return; }
        detach();
        const clips = workspace.resources().find(r => r.id === actor.resource)?.clips ?? [];
        for (const key of ['idleClip','walkClip']) {
            const select = field(key) as unknown as HTMLSelectElement;
            select.replaceChildren(new Option('Elegí una animación', ''), ...clips.map(c => new Option(c,c))); select.value = actor.actor?.[key as 'idleClip' | 'walkClip'] ?? '';
        }
        field('jobTitle').value = actor.actor?.jobTitle ?? '';
        field('speed').value = String(actor.actor?.speed ?? 1); field('radius').value = String(actor.actor?.radius ?? .25); field('autonomous').checked = actor.actor?.autonomous ?? true;
        const workplaces = field('workplaceId') as unknown as HTMLSelectElement;
        workplaces.replaceChildren(new Option('Sin lugar asignado', ''), ...workspace.capture().instances.filter(i => i.id === actor.actor?.workplaceId || i.interactions?.some(a=>a.steps.some(s=>s.kind==='ACTOR_CLIP'&&s.clip==='work'))).map(i => new Option(i.name,i.id))); workplaces.value = actor.actor?.workplaceId ?? frame?.actores.find(a=>a.instanciaId===actor.id)?.puestoId ?? '';
        try { agents = office && await ensure() ? await repository.agents(office) : []; } catch (error) { message(error); return; }
        const selection = field('agentId') as unknown as HTMLSelectElement;
        selection.replaceChildren(new Option('Personaje ambiental · sin agente', ''), ...agents.map(a => new Option(a.nombre,a.id))); selection.value = actor.actor?.agentId ?? '';
        config.dataset.actor = actor.id; el('actor-notice').textContent = ''; config.showModal();
    });
    el('actor-close').addEventListener('click', () => config.close());
    form.addEventListener('submit', async event => {
        event.preventDefault();
        const actor: ActorConfiguration = {jobTitle:field('jobTitle').value.trim(), agentId:field('agentId').value || null, workplaceId:field('workplaceId').value || null, idleClip:field('idleClip').value, walkClip:field('walkClip').value, speed:Number(field('speed').value), radius:Number(field('radius').value), autonomous:field('autonomous').checked};
        const submit = form.querySelector<HTMLButtonElement>('button[type="submit"]')!;
        submit.disabled = true;
        el('actor-notice').textContent = '';
        try {
            if (!await workspace.configureActor(config.dataset.actor!, actor)) {
                el('actor-notice').textContent = 'Revisá clips, radio, velocidad y asignación única del agente.';
                return;
            }
            if (!saveCurrent || !await saveCurrent()) {
                el('actor-notice').textContent = 'No se pudo guardar. Los cambios siguen pendientes; intentá guardar nuevamente.';
                return;
            }
            config.close();
            await Swal.fire({icon:'success',titleText:'Personaje guardado',confirmButtonText:'Aceptar',heightAuto:false,customClass:{popup:'office-alert'}});
        } catch (error) {
            el('actor-notice').textContent = error instanceof Error ? error.message : String(error);
        } finally { submit.disabled = false; }
    });
    window.addEventListener('nagaira-construction-changed', () => { detach(); queueMicrotask(autoStart); });
    config.addEventListener('close', autoStart);
    el('scene-choice').addEventListener('change', () => { detach(); office = ''; revision = ''; });
    window.addEventListener('message', async event => {
        if (event.origin !== location.origin || event.source !== el<HTMLIFrameElement>('settings-frame').contentWindow || event.data?.type !== 'nagaira-behavior-saved' || event.data.officeId !== office) return;
        detach(); const generation = token;
        try {
            const response = await fetch('/api/comportamiento/' + office + '/document', {cache:'no-store'});
            if (!response.ok) throw new Error('No se pudo actualizar el comportamiento de la oficina.');
            const updated = await response.json();
            if (generation !== token || updated.revisionId !== revision) return;
            workspace.syncBehavior(updated.document); choices(); autoStart();
        } catch (error) { message(error); }
    });
    window.addEventListener('pagehide', detach);
    window.addEventListener('pageshow', autoStart);
    document.addEventListener('visibilitychange', () => { if (document.hidden) detach(); else autoStart(); });
    workspace.onSelection(selection => {
        if (selection && [...actors.options].some(o => o.value === selection.id)) actors.value = selection.id;
    });
    return { context(officeId: string, revisionId: string) { detach(); office = officeId; revision = revisionId; frame = undefined; manuallyStopped = false; choices(); autoStart(); } };
}
