import Swal from 'sweetalert2';
import type { CatalogCategory, CatalogRepository, CatalogResource, CatalogVersion, CatalogConfiguration, ResourcePreview } from '../domain/catalog';

export function startCatalog(repository: CatalogRepository, createPreview: (host: HTMLElement) => ResourcePreview, ensureSession: () => Promise<boolean>, use: (resource: CatalogResource, version: CatalogVersion) => Promise<void>): void {
    const el = <T extends HTMLElement>(id: string) => document.getElementById(id) as T;
    const dialog = el<HTMLDialogElement>('catalog-dialog'), form = el<HTMLFormElement>('catalog-import');
    const notifySaved = (text: string) => { notice.textContent = ''; notice.hidden = true; void Swal.fire({ icon: 'success', titleText: 'Listo', text, target: dialog, confirmButtonText: 'Aceptar', customClass: { popup: 'office-alert' }, heightAuto: false }); };
    const office = el<HTMLSelectElement>('catalog-office'), owner = el<HTMLSelectElement>('import-office');
    const type = el<HTMLSelectElement>('catalog-type');
    const versionChoice = el<HTMLSelectElement>('catalog-version'), clips = el<HTMLSelectElement>('catalog-clips');
    const notice = el('catalog-notice'), list = el('catalog-list');
    let configuration: CatalogConfiguration, page = 0, resources: CatalogResource[] = [];
    let selected: CatalogResource | undefined, current: CatalogVersion | undefined, preview: ResourcePreview | undefined;
    const category = el<HTMLSelectElement>('import-category');
    let categories: CatalogCategory[] = [], categoryGeneration = 0, categoriesLoading = false;
    let editingCategory: CatalogCategory | null = null;
    const categoryWritable = (item: CatalogCategory) => configuration.administrador || configuration.oficinas.some(o => o.id === item.oficinaId && o.puedeEditar);
    function categoryControls(): void {
        category.disabled = busy || categoriesLoading || !!selected || !(configuration.administrador || owner.options.length > 0);
        el<HTMLButtonElement>('category-edit').disabled = busy || categoriesLoading || !categories.some(c => c.id === category.value && categoryWritable(c));
    }
    async function loadCategories(value = selected?.categoriaId ?? category.value): Promise<void> {
        const token = ++categoryGeneration;
        categoriesLoading = true;
        categories = [];
        category.replaceChildren(new Option('Cargando categor\u00edas...', ''));
        categoryControls();
        let items: CatalogCategory[];
        try { items = await repository.categories(selected?.oficinaId ?? owner.value); }
        catch (error) {
            if (token === categoryGeneration) { category.replaceChildren(new Option('No se pudieron cargar las categor\u00edas', '')); }
            throw error;
        }
        if (token !== categoryGeneration) return;
        categoriesLoading = false;
        categories = items;
        category.replaceChildren(new Option('Seleccionar categor\u00eda', ''), ...items.map(c => new Option(c.nombre + (c.oficinaId ? ' (oficina)' : ''), c.id)));
        category.value = items.some(c => c.id === value) ? value : '';
        categoryControls();
    }
    let generation = 0, busy = false, previewReady = false;
    const canWrite = (resource: CatalogResource) => configuration.administrador || configuration.oficinas.some(o => o.id === resource.oficinaId && o.puedeEditar);
    const message = (value: unknown) => { notice.textContent = value instanceof Error ? value.message : String(value); };
    function clearPreview(): void { generation++; preview?.dispose(); preview = undefined; previewReady = false; el<HTMLButtonElement>('catalog-publish').disabled = true; }
    function controls(disabled: boolean): void {
        busy = disabled;
        const permitted = configuration.administrador || (selected ? canWrite(selected) : owner.options.length > 0);
        form.querySelectorAll<HTMLInputElement | HTMLButtonElement | HTMLSelectElement>('input,button,select').forEach(control => control.disabled = disabled || !permitted);
        if (!disabled && selected) { owner.disabled = true; el<HTMLSelectElement>('import-type').disabled = true; }
        categoryControls();
    }
    async function showVersion(): Promise<void> {
        clearPreview();
        if (!selected) return;
        current = selected.versiones.find(v => v.id === versionChoice.value);
        if (!current) return;
        el<HTMLButtonElement>('catalog-use').disabled = current.estado !== 'PUBLICADA';
        const version = current, token = generation;
        el('catalog-version-info').textContent = 'v' + version.numero + ' · ' + version.estado.replaceAll('_', ' ') + ' · ' + (version.bytes / 1048576).toFixed(1) + ' MB';
        el('catalog-report').textContent = JSON.stringify(JSON.parse(version.manifiestoJson), null, 2) + '\n\n' + JSON.stringify(JSON.parse(version.informeJson), null, 2) + '\n\n' + version.autor + ' · ' + version.licencia;
        el<HTMLInputElement>('catalog-reviewed').checked = false;
        clips.replaceChildren(new Option('Sin animación', '-1'));
        try {
            const bytes = await repository.file(version.id);
            if (token !== generation || !dialog.open) return;
            const hash = [...new Uint8Array(await crypto.subtle.digest('SHA-256', bytes))].map(v => v.toString(16).padStart(2, '0')).join('');
            if (hash !== version.hash) throw new Error('El archivo descargado no coincide con la versión registrada.');
            if (token !== generation || !dialog.open) return;
            const view = createPreview(el('catalog-preview')); preview = view;
            if (version.mime === 'model/gltf-binary') {
                const names = await view.model(bytes);
                if (token !== generation) return;
                clips.append(...names.map((name, index) => new Option(name, String(index))));
            } else await view.image(bytes, version.mime);
            if (token !== generation) return;
            previewReady = true;
            message('Vista previa lista. Revisá el recurso antes de publicarlo.');
        } catch (error) { if (token === generation) message(error); }
    }
    async function select(resource: CatalogResource): Promise<void> {
        el('category-editor').hidden = true;
        selected = resource; el('catalog-detail').hidden = false;
        el('catalog-name').textContent = resource.nombre;
        versionChoice.replaceChildren(...resource.versiones.filter(v => canWrite(resource) || v.estado === 'PUBLICADA').map(v => new Option('Versión ' + v.numero + ' · ' + v.estado, v.id)));
        el('catalog-publish').hidden = !canWrite(resource);
        el('catalog-archive').hidden = !canWrite(resource);
        el('catalog-reviewed').parentElement!.hidden = !canWrite(resource);
        el('import-title').textContent = 'Nueva versión de ' + resource.nombre;
        (form.elements.namedItem('nombre') as HTMLInputElement).value = resource.nombre;
        (form.elements.namedItem('nombre') as HTMLInputElement).readOnly = true;
        el<HTMLSelectElement>('import-type').value = resource.tipo;
        owner.value = resource.oficinaId ?? '';
        owner.disabled = true; el<HTMLSelectElement>('import-type').disabled = true;
        controls(false);
        await loadCategories(resource.categoriaId);
        await showVersion();
    }
    async function refresh(): Promise<void> {
        clearPreview(); selected = undefined; current = undefined;
        el('catalog-detail').hidden = true;
        resources = await repository.list(office.value, page, type.value);
        list.replaceChildren();
        for (const resource of resources) {
            const button = document.createElement('button'); button.className = 'resource-card';
            const badge = document.createElement('span'); badge.className = 'resource-badge'; badge.textContent = resource.tipo;
            const name = document.createElement('strong'); name.textContent = resource.nombre;
            const detail = document.createElement('small'); detail.textContent = resource.categoria + ' · ' + (resource.alcance === 'GLOBAL' ? 'Global' : 'Privado');
            button.append(badge, name, detail); button.addEventListener('click', () => { if (!busy) void select(resource).catch(message); });
            const entry = document.createElement('div'); entry.className = 'catalog-entry'; entry.append(button);
            if (canWrite(resource)) {
                const remove = document.createElement('button'); remove.type = 'button'; remove.className = 'catalog-remove';
                remove.textContent = 'Eliminar del cat\u00e1logo';
                remove.setAttribute('aria-label', 'Eliminar del cat\u00e1logo: ' + resource.nombre);
                remove.addEventListener('click', () => void removeResource(resource)); entry.append(remove);
            }
            list.append(entry);
        }
        if (list.childElementCount === 0) { const empty = document.createElement('p'); empty.textContent = 'Todavía no hay recursos en esta página. Importá el primero.'; list.append(empty); }
        el<HTMLButtonElement>('catalog-prev').disabled = page === 0;
        el<HTMLButtonElement>('catalog-next').disabled = resources.length < configuration.tamanoPagina;
        el('catalog-page').textContent = 'Página ' + (page + 1);
        await resetImport();
    }
    async function resetImport(): Promise<void> {
        clearPreview(); selected = undefined; current = undefined; el('catalog-detail').hidden = true;
        el('category-editor').hidden = true;
        form.reset();
        if (dialog.dataset.filter === 'FOTO') el<HTMLSelectElement>('import-type').value = 'FOTO';
        owner.disabled = false; el<HTMLSelectElement>('import-type').disabled = false;
        (form.elements.namedItem('nombre') as HTMLInputElement).readOnly = false;
        owner.value = [...owner.options].some(option => option.value === office.value) ? office.value : owner.options[0]?.value ?? '';
        el('import-title').textContent = 'Importar recurso nuevo';
        if (configuration) { controls(false); await loadCategories(''); }
    }
    el('open-catalog').addEventListener('click', async () => {
        if (!await ensureSession()) return;
        type.value = dialog.dataset.filter ?? '';
        dialog.showModal(); message('Cargando catálogo…');
        try {
            configuration = await repository.configuration();
            office.replaceChildren(new Option('Recursos globales', ''), ...configuration.oficinas.map(o => new Option(o.nombre, o.id)));
            owner.replaceChildren(...(configuration.administrador ? [new Option('Global · todas las oficinas', '')] : []), ...configuration.oficinas.filter(o => o.puedeEditar).map(o => new Option('Privado · ' + o.nombre, o.id)));
            el('import-limits').textContent = 'GLB autocontenido o PNG/JPEG · máximo ' + Math.round(configuration.maxArchivoBytes / 1048576) + ' MB';
            page = 0; await refresh(); message('Elegí un recurso o importá uno nuevo.');
        } catch (error) { message(error); }
    });
    el('catalog-use').addEventListener('click', async () => {
        if (!selected || !current || busy) return;
        const resource = selected, version = current;
        controls(true);
        el<HTMLButtonElement>('catalog-use').disabled = true;
        try { await use(resource, version); dialog.close(); }
        catch (error) { message(error); }
        finally { controls(false); el<HTMLButtonElement>('catalog-use').disabled = current?.estado !== 'PUBLICADA'; }
    });
    el('catalog-close').addEventListener('click', () => dialog.close());
    dialog.addEventListener('close', clearPreview);
    type.addEventListener('change', () => { dialog.dataset.filter = type.value; page = 0; void refresh().catch(message); });
    office.addEventListener('change', () => { page = 0; void refresh().catch(message); });
    el('catalog-prev').addEventListener('click', () => { page = Math.max(0, page - 1); void refresh().catch(message); });
    el('catalog-next').addEventListener('click', () => { page++; void refresh().catch(message); });
    el('catalog-new').addEventListener('click', () => void resetImport().catch(message));
    owner.addEventListener('change', () => { el('category-editor').hidden = true; void loadCategories('').catch(message); });
    category.addEventListener('change', categoryControls);
    function editCategory(edit: boolean): void {
        editingCategory = edit ? categories.find(c => c.id === category.value) ?? null : null;
        if (edit && (!editingCategory || !categoryWritable(editingCategory))) return;
        el<HTMLInputElement>('category-name').value = editingCategory?.nombre ?? '';
        el('category-scope').textContent = (editingCategory ? editingCategory.oficinaId : owner.value) ? 'Categor\u00eda privada de esta oficina.' : 'Categor\u00eda global. El nombre cambia en todos sus recursos.';
        el('category-editor').hidden = false;
        el<HTMLInputElement>('category-name').focus();
    }
    el('category-new').addEventListener('click', () => editCategory(false));
    el('category-edit').addEventListener('click', () => editCategory(true));
    el('category-cancel').addEventListener('click', () => { el('category-editor').hidden = true; });
    el('category-save').addEventListener('click', async () => {
        if (busy) return;
        const name = el<HTMLInputElement>('category-name').value.trim();
        if (!name) { message('Escrib\u00ed el nombre de la categor\u00eda.'); return; }
        controls(true);
        try {
            const saved = await repository.saveCategory(editingCategory?.id ?? null, name, editingCategory ? editingCategory.oficinaId : owner.value || null);
            await loadCategories(selected?.categoriaId ?? saved.id);
            for (const resource of resources) if (resource.categoriaId === saved.id) {
                resource.categoria = saved.nombre;
                const card = [...list.querySelectorAll('.resource-card')][resources.indexOf(resource)];
                const detail = card?.querySelector('small');
                if (detail) detail.textContent = saved.nombre + ' \u00b7 ' + (resource.alcance === 'GLOBAL' ? 'Global' : 'Privado');
            }
            el('category-editor').hidden = true;
            notifySaved('Categor\u00eda guardada.');
        } catch (error) { message(error); }
        finally { controls(false); }
    });
    versionChoice.addEventListener('change', () => void showVersion());
    clips.addEventListener('change', () => preview?.animate(Number(clips.value)));
    el('catalog-reviewed').addEventListener('change', () => { el<HTMLButtonElement>('catalog-publish').disabled = !previewReady || !el<HTMLInputElement>('catalog-reviewed').checked || current?.estado === 'PUBLICADA'; });
    el('catalog-publish').addEventListener('click', async () => {
        if (!current || !previewReady || !el<HTMLInputElement>('catalog-reviewed').checked) return;
        el<HTMLButtonElement>('catalog-publish').disabled = true;
        try { await repository.publish(current.id); await refresh(); notifySaved('Versión publicada.'); } catch (error) { message(error); }
    });
    async function removeResource(resource: CatalogResource): Promise<void> {
        if (busy || !canWrite(resource)) return;
        if (!confirm('\u00bfEliminar del cat\u00e1logo \u00ab' + resource.nombre + '\u00bb?\n\nDejar\u00e1 de aparecer para nuevas colocaciones. Los objetos ya colocados y las apariencias guardadas se conservar\u00e1n.')) return;
        controls(true);
        list.querySelectorAll<HTMLButtonElement>('button').forEach(button => button.disabled = true);
        el<HTMLButtonElement>('catalog-archive').disabled = true;
        try {
            await repository.archive(resource.id);
            page = 0;
            await refresh();
            notifySaved('\u00ab' + resource.nombre + '\u00bb eliminado del cat\u00e1logo. Las apariencias existentes se conservan.');
        } catch (error) { message(error); }
        finally {
            controls(false);
            list.querySelectorAll<HTMLButtonElement>('button').forEach(button => button.disabled = false);
            el<HTMLButtonElement>('catalog-archive').disabled = false;
        }
    }
    el('catalog-archive').addEventListener('click', () => { if (selected) void removeResource(selected); });
    form.addEventListener('submit', async event => {
        event.preventDefault(); if (busy) return;
        const data = new FormData(form);
        data.set('categoriaId', category.value);
        data.set('tipo', el<HTMLSelectElement>('import-type').value);
        const ownerId = owner.value;
        if (ownerId) data.set('oficinaId', ownerId); else data.delete('oficinaId');
        if (selected) data.set('recursoId', selected.id);
        data.set('confirmaEstandar', String(el<HTMLInputElement>('import-standard').checked));
        const file = data.get('archivo') as File;
        if (!file?.size || file.size > configuration.maxArchivoBytes) { message('Elegí un archivo dentro del límite indicado.'); return; }
        controls(true); message('Validando y guardando la versión…');
        try {
            const resource = await repository.import(data);
            office.value = resource.oficinaId ?? ''; page = 0; await refresh(); await select(resource);
            notifySaved('Versión importada. Revisá su vista previa antes de publicar.');
        } catch (error) { message(error); }
        finally { controls(false); }
    });
}
