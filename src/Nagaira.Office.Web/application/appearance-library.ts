import type { Appearance, AppearanceRepository, AppearanceState, AppearanceWorkspace } from '../domain/appearances';
import type { CatalogConfiguration, CatalogRepository } from '../domain/catalog';
import { showOfficeTemplates } from './office-templates';
import type { OfficeTemplateRepository } from '../domain/office-templates';
import Swal from 'sweetalert2';

export function startAppearances(repository: AppearanceRepository, catalog: CatalogRepository, workspace: AppearanceWorkspace, ensureSession: () => Promise<boolean>, context: (office: string, revision: string) => void, templates: OfficeTemplateRepository, ensureInitialSession = ensureSession) {
    const el = <T extends HTMLElement>(id: string) => document.getElementById(id) as T;
    const dialog = el<HTMLDialogElement>('appearances-dialog'), office = el<HTMLSelectElement>('appearance-office'), choices = el<HTMLSelectElement>('appearance-choice');
    const name = el<HTMLInputElement>('appearance-name');
    let configuration: CatalogConfiguration, state: AppearanceState = { seleccionadaId: null, apariencias: [] }, active: Appearance | undefined, expected: string | null = null, busy = false;
    let disposed = false;
    let preloadKey = '';
    let preloadController: AbortController | undefined;
    let loadController: AbortController | undefined;
    function cancelPreload(): void {
        preloadController?.abort();
        preloadController = undefined;
        preloadKey = '';
    }
    function preloadSelection(): void {
        if (busy || disposed || !dialog.open || !office.value || !choices.value) return;
        const revision = state.apariencias.find(item => item.id === choices.value)?.revisionActualId;
        const key = JSON.stringify([office.value, choices.value, revision]);
        if (preloadKey === key) return;
        cancelPreload();
        preloadKey = key;
        const controller = new AbortController();
        preloadController = controller;
        void repository.preload(office.value, choices.value, controller.signal).catch(() => {
            if (preloadController === controller) preloadKey = '';
        }).finally(() => {
            if (preloadController === controller) preloadController = undefined;
        });
    }
    window.addEventListener('pagehide', () => {
        disposed = true;
        repository.cancelPreparation();
        cancelPreload();
        loadController?.abort();
    });
    dialog.addEventListener('close', cancelPreload);
    const message = (value: unknown) => {
        const notice = el('appearance-notice');
        notice.textContent = value instanceof Error ? value.message : String(value);
        notice.hidden = !notice.textContent;
    };
    const editable = () => configuration?.oficinas.some(o => o.id === office.value && o.puedeEditar) ?? false;
    async function savedAlert(title: string) {
        message('');
        dialog.close();
        await Swal.fire({
            icon: 'success', titleText: title, confirmButtonText: 'Aceptar',
            background: '#ffffff', color: '#24282c', confirmButtonColor: '#34483d',
            customClass: { popup: 'office-alert' }, heightAuto: false,
            returnFocus: false,
        });
        el('office-name').focus();
    }
    function controls() {
        dialog.querySelectorAll<HTMLInputElement | HTMLButtonElement | HTMLSelectElement>('input,button,select').forEach(control => control.disabled = busy);
        el<HTMLButtonElement>('appearance-save').disabled = busy || !editable();
        const inUse = choices.value === state.seleccionadaId || choices.value === active?.id;
        el<HTMLButtonElement>('appearance-delete').disabled = busy || !editable() || !choices.value || inUse;
        el('appearance-delete').title = inUse ? 'El diseño en uso no se puede eliminar' : 'Eliminar diseño';
        name.readOnly = !editable();
        el<HTMLButtonElement>('appearance-load').disabled = busy || !choices.value;
    }
    async function run(action: () => Promise<void>, restoring = false) {
        if (busy) return false;
        busy = true; controls(); workspace.freeze(true);
        if (restoring) workspace.restoring?.(true);
        try { await action(); return true; } catch (error) {
            if (disposed) return false;
            workspace.restoring?.(false);
            workspace.freeze(false);
            message(error);
            if (!dialog.open) {
                const answer = await Swal.fire({
                    icon: 'error', titleText: 'No se pudo abrir tu oficina',
                    text: error instanceof Error ? error.message : String(error),
                    confirmButtonText: 'Reintentar', showCancelButton: true, cancelButtonText: 'Cerrar',
                    background: '#ffffff', color: '#24282c', confirmButtonColor: '#34483d',
                    customClass: {popup: 'office-alert'}, heightAuto: false,
                });
                if (answer.isConfirmed) location.reload();
            }
            return false;
        }
        finally { busy = false; workspace.freeze(false); if (restoring) workspace.restoring?.(false); controls(); }
    }
    async function refresh(id = choices.value, prefetched?: AppearanceState) {
        state = prefetched ?? await repository.list(office.value);
        const designs = state.apariencias.filter(a => a.revisionActualId);
        choices.replaceChildren(...designs.map(a => new Option(a.nombre, a.id)));
        choices.value = designs.some(a => a.id === id) ? id : state.seleccionadaId ?? designs[0]?.id ?? '';
        el('saved-designs').hidden = designs.length === 0 || (designs.length === 1 && designs[0].id === state.seleccionadaId);
        controls();
    }
    async function open(automatic = false) {
        await workspace.ready();
        if (busy || !await (automatic ? ensureInitialSession() : ensureSession())) return;
        if (!automatic && !dialog.open) dialog.showModal();
        if (!automatic) name.value = workspace.capture().name;
        message('');
        return await run(async () => {
            const previous = office.value || localStorage.getItem('nagaira-office-id') || '';
            if (automatic && previous) repository.prepare(previous);
            const [configResult, listResult] = await Promise.allSettled([
                catalog.configuration(),
                automatic && previous ? repository.list(previous) : Promise.resolve(undefined),
            ]);
            if (configResult.status === 'rejected') throw configResult.reason;
            configuration = configResult.value;
            if (!automatic) await showOfficeTemplates(el('office-templates'), templates, async loadTemplate => {
                if (busy || !workspace.canReplace()) return;
                await run(async () => {
                    dialog.close();
                    const payload = await loadTemplate();
                    await workspace.present(payload, true);
                    active = undefined; expected = null; applyOfficeName();
                    context('', ''); dialog.close();
                });
            });
            office.replaceChildren(...configuration.oficinas.map(o => new Option(o.nombre, o.id)));
            if (configuration.oficinas.some(o => o.id === previous)) office.value = previous;
            el('appearance-office-field').hidden = configuration.oficinas.length < 2;
            if (!office.value) { message('Primero crea una oficina desde Configuracion.'); return; }
            applyOfficeName();
            if (automatic && office.value === previous && listResult.status === 'rejected') throw listResult.reason;
            await refresh(choices.value, office.value === previous && listResult.status === 'fulfilled' ? listResult.value : undefined);
            if (!editable()) message('Solo lectura: no tienes permiso para guardar en esta oficina.');
        }, automatic);
    }
    async function load(automatic = false) {
        const choice = state.apariencias.find(a => a.id === choices.value);
        if (!choice?.revisionActualId || !workspace.canReplace()) return;
        await run(async () => {
            dialog.close();
            cancelPreload();
            loadController?.abort();
            loadController = new AbortController();
            const loaded = await repository.load(office.value, choice.id, undefined, {progressive: true, signal: loadController.signal});
            if (automatic && loaded.payload.document.instances.length === 0) {
                loaded.payload.preparation?.cancel();
                await loaded.payload.preparation?.complete.catch(() => {});
                loaded.payload.images.forEach(image => image.close()); return;
            }
            loaded.payload.document.name = currentOfficeName();
            await workspace.present(loaded.payload);
            active = loaded.saved.apariencia; expected = loaded.saved.revision.id; name.value = currentOfficeName();
            localStorage.setItem('nagaira-office-id', office.value);
            if (!automatic && editable() && state.seleccionadaId !== active.id) {
                await repository.select(office.value, active.id, state.seleccionadaId);
                state.seleccionadaId = active.id;
            }
            context(office.value, loaded.saved.revision.id);
            dialog.close();
        }, true);
    }
    function currentOfficeName() { return configuration?.oficinas.find(o => o.id === office.value)?.nombre ?? workspace.capture().name; }
    function applyOfficeName() { name.value = currentOfficeName(); workspace.rename(name.value); }
    async function removeDesign() {
        const choice = state.apariencias.find(a => a.id === choices.value);
        if (busy || !editable() || !choice || choice.id === state.seleccionadaId || choice.id === active?.id) return;
        await run(async () => {
            message(''); dialog.close();
            try {
                const answer = await Swal.fire({
                    icon: 'warning', titleText: '¿Eliminar diseño?', text: choice.nombre,
                    showCancelButton: true, confirmButtonText: 'Eliminar', cancelButtonText: 'Cancelar', focusCancel: true,
                    background: '#ffffff', color: '#24282c', confirmButtonColor: '#b42318',
                    customClass: { popup: 'office-alert' }, heightAuto: false, returnFocus: false,
                });
                if (!answer.isConfirmed) return;
                await repository.remove(office.value, choice.id);
                await refresh('');
                await savedAlert('Diseño eliminado');
            } finally { if (!dialog.open) dialog.showModal(); }
        });
        if (!el<HTMLButtonElement>('appearance-delete').disabled) el('appearance-delete').focus();
        else el('appearance-choice').focus();
    }
    async function save(silent = false) {
        let succeeded = false;
        if (!editable() || !office.value) return;
        const value = name.value.trim();
        if (!value) { message('Escribe el nombre de la oficina.'); name.focus(); return; }
        await run(async () => {
            const nameChanged = value !== currentOfficeName();
            const designChanged = workspace.dirty();
            if (nameChanged) {
                message('Guardando nombre...');
                await repository.rename(office.value, value);
                configuration.oficinas.find(o => o.id === office.value)!.nombre = value;
                office.selectedOptions[0].textContent = value;
                workspace.rename(value); name.value = value;
                localStorage.setItem('nagaira-office-id', office.value);
            }
            if (designChanged) {
                message('Guardando cambios...');
                const snapshot = workspace.capture(); snapshot.name = currentOfficeName();
                const target = active?.oficinaId === office.value ? active : undefined;
                try {
                    const saved = await repository.save(office.value, target?.id ?? null, target ? expected : null, snapshot.name, snapshot);
                    active = saved.apariencia; expected = saved.revision.id;
                    workspace.saved(saved.documento);
                    localStorage.setItem('nagaira-office-id', office.value);
                } catch (error) {
                    message((nameChanged ? 'Nombre guardado. El diseño sigue sin guardar. ' : '') + (error instanceof Error ? error.message : String(error)));
                    return;
                }
            }
            // Retry activation independently if a previous save succeeded but selection failed.
            if (active?.oficinaId === office.value && state.seleccionadaId !== active.id) {
                message('Activando los cambios guardados...');
                try {
                    await repository.select(office.value, active.id, state.seleccionadaId);
                    state.seleccionadaId = active.id;
                } catch (error) {
                    message('Diseño guardado, pero no se pudo activar al iniciar. ' + (error instanceof Error ? error.message : String(error)));
                    await refresh(active.id); return;
                }
            }
            if (designChanged && active) await refresh(active.id);
            if (designChanged && active) context(office.value, expected!);
            succeeded = !workspace.dirty();
            if (!silent) await savedAlert(nameChanged || designChanged ? 'Cambios guardados' : 'Sin cambios pendientes');
        });
        return succeeded;
    }
    el('open-appearances').addEventListener('click', () => void open());
    const title = el('office-name');
    title.tabIndex = 0; title.setAttribute('role', 'button'); title.setAttribute('aria-label', 'Cambiar nombre de la oficina'); title.title = 'Cambiar nombre de la oficina';
    const rename = async () => { await open(); if (dialog.open) { name.focus(); name.select(); } };
    title.addEventListener('click', () => void rename());
    title.addEventListener('keydown', event => { if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); void rename(); } });
    el('appearances-close').addEventListener('click', () => { if (!busy) dialog.close(); });
    dialog.addEventListener('cancel', event => { if (busy) event.preventDefault(); });
    office.addEventListener('change', () => { cancelPreload(); void run(async () => { applyOfficeName(); await refresh(''); message(''); }); });
    choices.addEventListener('change', () => { controls(); preloadSelection(); });
    el('appearance-load').addEventListener('pointerenter', preloadSelection);
    el('appearance-load').addEventListener('focus', preloadSelection);
    el('appearance-delete').addEventListener('click', () => void removeDesign());
    el('appearance-load').addEventListener('click', () => void load());
    el('appearance-form').addEventListener('submit', event => { event.preventDefault(); void save(); });
    workspace.onReset(() => { active = undefined; expected = null; name.value = workspace.capture().name; });
    if (localStorage.getItem('nagaira-office-id')) {
        void (async () => {
            const started = performance.now();
            try {
                const opened = await open(true);
                if (opened && state.seleccionadaId && choices.value === state.seleccionadaId) {
                    await load(true);
                    if (active) performance.measure('office:restore', {start: started});
                }
            } finally {
                repository.cancelPreparation();
                // Only build the template if no usable saved office was restored.
                await workspace.ensureScene?.();
            }
        })();
    }
    return { async saveCurrent() {
        if (busy || !await ensureSession()) return false;
        if (!editable() || !office.value) throw new Error('No tenés permiso para guardar esta oficina.');
        name.value = currentOfficeName();
        const saved = await save(true);
        if (!saved) throw new Error(el('appearance-notice').textContent || 'No se pudieron guardar los cambios.');
        return true;
    } };
}
