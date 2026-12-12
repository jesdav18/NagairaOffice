import { repairRepeatedCopyNames } from '../domain/element-names';
import { startConstruction } from './construction-editor';
import type { CatalogRepository } from '../domain/catalog';
import type { SceneLoadProgress, ScenePayload, SceneRenderer, SceneRepository, Selection } from '../domain/scene';

export function startOfficeViewer(repository: SceneRepository, createRenderer: (host: HTMLElement, select: (selection: Selection | null) => void, error: (message: string) => void) => SceneRenderer, ensureSession: () => Promise<boolean>, catalog: CatalogRepository, restoreSaved = false) {

    const element = <T extends HTMLElement>(id: string) => document.getElementById(id) as T;
    const host = element('scene');
    const status = element('load-status');
    const loader = element('office-loader');
    function report(progress: SceneLoadProgress): void {
        const labels = {download: 'Descargando recursos', prepare: 'Preparando iluminación y materiales', objects: 'Preparando oficina', ready: 'Oficina disponible'};
        element('loader-title').textContent = labels[progress.phase];
        status.hidden = false;
        status.textContent = progress.phase === 'objects' || progress.phase === 'download' ? `${progress.completed} de ${progress.total}` : '';
        performance.clearMarks('office:loading');
        performance.mark('office:loading', {detail: progress});
    }
    function protectScene(value: boolean): void {
        element('scene').inert = value;
        document.querySelectorAll<HTMLElement>('.toolbar, #open-editor, #open-catalog, #open-ambient, #ambient-global-controls').forEach(control => control.inert = value);
    }
    function beginLoading() {
        protectScene(true);
        document.body.classList.add('office-loading');
        loader.inert = false;
        loader.classList.remove('is-ready', 'has-error');
        element('loader-title').textContent = 'Cargando oficina';
        status.hidden = false;
        status.textContent = 'Podés seguir usando Solicitudes y Configuración.';
        element('retry').hidden = true;
        host.setAttribute('aria-busy', 'true');
    }
    async function reveal() {
        await new Promise<void>(resolve => requestAnimationFrame(() => requestAnimationFrame(() => resolve())));
        document.body.classList.remove('office-loading');
        protectScene(false);
        host.setAttribute('aria-busy', 'false');
        loader.classList.add('is-ready');
        loader.inert = true;
    }

    const selector = element<HTMLSelectElement>('scene-choice');
    const details = element('selection');
    const settings = element<HTMLDialogElement>('settings');
    let renderer: SceneRenderer;
    let editor: ReturnType<typeof startConstruction>;
    let activePayload: ScenePayload | undefined;
    let pendingPayload: ScenePayload | undefined;
    selector.value = '/scene/templates/estudio-calido.json';
    let activeUri = selector.value;
    let controller: AbortController | undefined;
    let loading = false;
    let disposed = false;
    let selectionHandler: ((selection: Selection | null) => void) | undefined;
    let resetHandler: (() => void) | undefined;
    let readyResolve: () => void;
    const ready = new Promise<void>(resolve => { readyResolve = resolve; });
    function updateContrast(payload: ScenePayload): void {
        const hex = payload.document.environment.background.replace('#', '');
        const channels = [0, 2, 4].map(offset => parseInt(hex.slice(offset, offset + 2), 16));
        document.body.classList.toggle('dark-scene', channels[0] * .2126 + channels[1] * .7152 + channels[2] * .0722 < 120);
    }

    function select(selection: Selection | null): void {
        editor?.select(selection);
        selectionHandler?.(selection);
        details.hidden = !selection;
        if (!selection) return;
        element('selection-name').textContent = selection.name;
        const instance = selection.kind === 'object' ? editor.capture().instances.find(i => i.id === selection.id) : undefined;
        const character = !!instance && (instance.actor !== undefined || activePayload?.resources.find(r => r.id === instance.resource)?.type === 'PERSONAJE');
        element('selection-type').textContent = character ? 'Personaje' : selection.kind === 'object' ? 'Objeto independiente' : 'Espacio / arquitectura';
        element('selection-position').hidden = character;
        element('selection-chat').hidden = !character;
        element('selection-chat').dataset.actor = character ? selection.id : '';
        element('selection-position').textContent = selection.position.map(v => v.toFixed(2)).join(' \u00b7 ') + ' m';
        element('selection-description').textContent = character ? instance?.actor?.jobTitle?.trim() || 'Sin puesto asignado' : 'Selecci\u00f3n y ubicaci\u00f3n en la escena. Activ\u00e1 Construir para editar este elemento.';
    }
    function error(message: string): void {
        loader.inert = false;
        loader.classList.remove('is-ready');
        loader.classList.add('has-error');
        element('loader-title').textContent = 'No pudimos abrir la oficina';
        host.setAttribute('aria-busy', 'false');
        status.hidden = true;
        status.hidden = false;
        status.classList.add('failed');
        status.textContent = message;
        element('retry').hidden = false;
        host.dataset.state = 'error';
        document.body.classList.remove('office-loading');
    }
    async function load(): Promise<void> {
        if (loading) return;
        loading = true;
        editor?.loading(true);
        selector.disabled = true;
        host.dataset.state = 'loading';
        beginLoading();
        status.classList.remove('failed');
        element('retry').hidden = true;
        controller?.abort();
        controller = new AbortController();
        try {
            const payload = await repository.load(selector.value, controller.signal, {progressive: true, progress: report});
            pendingPayload = payload;
            if (disposed) { payload.preparation?.cancel(); await payload.preparation?.complete.catch(() => {}); payload.images.forEach(image => image.close()); return; }
            repairRepeatedCopyNames([...payload.document.instances, ...payload.document.surfaces]);
            status.textContent = '';
            await renderer.load(payload, {signal: controller?.signal, progress: report});
            activePayload?.images.forEach(image => image.close());
            activePayload = payload;
            updateContrast(payload);
            activeUri = selector.value;
            editor.reset(payload);
            resetHandler?.();
            element('office-name').textContent = payload.document.name;
            if (payload.document.instances.length === 0) element('grid').setAttribute('aria-pressed', 'true');
            renderer.showGrid(element('grid').getAttribute('aria-pressed') === 'true');
            host.dataset.state = 'ready';
            await reveal();
        } catch (cause) { if (!disposed) error(cause instanceof Error ? cause.message : 'No se pudo cargar la escena.'); }
        finally {
            if (pendingPayload && pendingPayload !== activePayload) {
                pendingPayload.preparation?.cancel();
                await pendingPayload.preparation?.complete.catch(() => {});
                pendingPayload.images.forEach(image => image.close());
            }
            pendingPayload = undefined;
            loading = false;
            selector.disabled = false;
            editor?.loading(false);
            protectScene(!activePayload);
            readyResolve();
        }
    }
    try {
        renderer = createRenderer(host, select, error);
        editor = startConstruction(renderer, catalog, () => {});
        selector.addEventListener('change', () => { if (editor.canLeave()) void load(); else selector.value = activeUri; });
        element('home').addEventListener('click', () => renderer.home());
        element('rotate-left').addEventListener('click', () => renderer.rotate(-1));
        element('rotate-right').addEventListener('click', () => renderer.rotate(1));
        element('zoom-in').addEventListener('click', () => renderer.zoom(1.2));
        element('zoom-out').addEventListener('click', () => renderer.zoom(1 / 1.2));
        element('grid').addEventListener('click', event => {
            const button = event.currentTarget as HTMLButtonElement;
            const enabled = button.getAttribute('aria-pressed') !== 'true';
            button.setAttribute('aria-pressed', String(enabled));
            renderer.showGrid(enabled);
        });
        element('deselect').addEventListener('click', () => renderer.select(null));
        element('retry').addEventListener('click', () => location.reload());
        window.addEventListener('pagehide', () => { disposed = true; controller?.abort(); pendingPayload?.preparation?.cancel(); renderer.dispose(); activePayload?.images.forEach(image => image.close()); });
        window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
        if (restoreSaved) {
            beginLoading();
            readyResolve!();
        } else void load();
    } catch (cause) { error('No se pudo iniciar WebGL. ' + (cause instanceof Error ? cause.message : '')); }

    element('open-settings').addEventListener('click', async () => {
        if (!await ensureSession()) return;
        const frame = element<HTMLIFrameElement>('settings-frame');
        if (!frame.getAttribute('src')) frame.src = frame.dataset.src!;
        settings.showModal();
    });
    element('open-requests').addEventListener('click', async () => {
        if (!await ensureSession()) return;
        const office = localStorage.getItem('nagaira.office');
        const destination = new URL('/requests.html', location.origin);
        if (office) destination.searchParams.set('office', office);
        location.assign(destination);
    });
    element('close-settings').addEventListener('click', () => settings.close());
    return {
        controlRoom: (zone: string | undefined, kind: 'light' | 'blind', active: boolean) => editor.controlRoom(zone, kind, active),
        ready: () => ready,
        async ensureScene() { if (!activePayload && !loading) await load(); },
        resources: () => activePayload?.resources ?? [],
        dirty: () => editor.dirty(),
        poses: (poses: import('../domain/scene').RuntimePose[] | null, playback?: import('../domain/scene').RuntimePlayback) => renderer.animate(poses, playback),
        async configureActor(id: string, actor: import('../domain/scene').ActorConfiguration) {
            const applied = await editor.configureActor(id, actor);
            if (applied && element('selection-chat').dataset.actor === id) {
                element('selection-description').textContent = actor.jobTitle?.trim() || 'Sin puesto asignado';
            }
            return applied;
        },
        onSelection(handler: (selection: Selection | null) => void) { selectionHandler = handler; },
        use: (resource: Parameters<typeof editor.use>[0], version: Parameters<typeof editor.use>[1]) => editor.use(resource, version),
        addCharacter: (resource: Parameters<typeof editor.use>[0], version: Parameters<typeof editor.use>[1], character: {name: string; agentId: string | null; workplaceId?: string | null}) => editor.use(resource, version, character),
        syncBehavior: (document: ScenePayload['document']) => editor.syncBehavior(document),
        capture: () => editor.capture(),
        freeze(value: boolean) { editor.loading(value); selector.disabled = value; },
        restoring(value: boolean) {
            if (value) { beginLoading(); }
            else if (activePayload) {
                document.body.classList.remove('office-loading');
                protectScene(false);
                host.setAttribute('aria-busy', 'false');
                loader.classList.add('is-ready');
                loader.inert = true;
            }
        },
        canReplace: () => !loading && editor.canLeave(),
        rename(name: string) { editor.rename(name); element('office-name').textContent = name; },
        saved(document: ScenePayload['document']) { editor.saved(document); element('office-name').textContent = document.name; },
        onReset(handler: () => void) { resetHandler = handler; },
        async present(payload: ScenePayload, draft = false) {
            if (loading || disposed) { payload.preparation?.cancel(); await payload.preparation?.complete.catch(() => {}); payload.images.forEach(image => image.close()); throw new Error('Espera a que termine la carga actual.'); }
            loading = true;
            controller?.abort();
            controller = new AbortController();
            pendingPayload = payload;
            host.dataset.state = 'loading';
            beginLoading();
            try {
                repairRepeatedCopyNames([...payload.document.instances, ...payload.document.surfaces]);
                await renderer.load(payload, {signal: controller?.signal, progress: report});
                activePayload?.images.forEach(image => image.close()); activePayload = payload;
                updateContrast(payload);
                editor.reset(payload, draft);
                element('office-name').textContent = payload.document.name;
                renderer.showGrid(element('grid').getAttribute('aria-pressed') === 'true');
                host.dataset.state = 'ready'; await reveal();
                selector.value = '';
                activeUri = '';
            } catch (cause) {
                payload.preparation?.cancel();
                await payload.preparation?.complete.catch(() => {});
                payload.images.forEach(image => image.close());
                if (!disposed) error(cause instanceof Error ? cause.message : 'No se pudo cargar la oficina.');
                throw cause;
            }
            finally { pendingPayload = undefined; loading = false; protectScene(!activePayload); }
        }
    };

}
