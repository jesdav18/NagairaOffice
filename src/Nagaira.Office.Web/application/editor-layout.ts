export function startEditorLayout() {
    const el = (id: string) => document.getElementById(id)!;
    const editor = el('editor'), form = el('edit-properties'), placement = el('cancel-placement');
    document.body.classList.add('contextual-ui');
    const menu = document.createElement('details'); menu.className = 'office-menu';
    menu.innerHTML = '<summary class="menu-trigger" aria-label="Más opciones" title="Más opciones"><svg viewBox="0 0 24 24" width="22" height="22" fill="currentColor" aria-hidden="true"><circle cx="12" cy="5" r="2"/><circle cx="12" cy="12" r="2"/><circle cx="12" cy="19" r="2"/></svg></summary><div class="office-menu-content"></div>';
    document.querySelector('.top-actions')!.append(menu);
    const menuContent = menu.lastElementChild!;
    for (const id of ['open-appearances', 'open-catalog', 'open-settings', 'session-button']) menuContent.append(el(id));
    menuContent.append(document.querySelector('.bottom-left')!);
    menuContent.addEventListener('click', e => { if (e.isTrusted && (e.target as HTMLElement).closest('#open-catalog')) delete el('catalog-dialog').dataset.filter; if ((e.target as HTMLElement).closest('button')) menu.open = false; });
    document.addEventListener('pointerdown', e => { if (!menu.contains(e.target as Node)) menu.open = false; });
    const construction = editor.querySelector('details')!;
    const add = document.createElement('section'); add.id = 'add-panel'; add.className = 'compact-panel'; add.hidden = true;
    add.innerHTML = '<div class="compact-heading"><h2>Agregar</h2><button id="close-add" aria-label="Cerrar agregar">&times;</button></div><div class="add-categories"><button data-library="OBJETO">Muebles</button><button id="add-architecture">Pisos y paredes</button><button data-library="DECORACION">Decoración</button><button data-library="PERSONAJE">Personajes</button></div>';
    add.append(construction); construction.open = false;
    const advanced = document.createElement('section'); advanced.id = 'advanced-panel'; advanced.className = 'compact-panel'; advanced.hidden = true;
    advanced.innerHTML = '<div class="compact-heading"><h2>Más opciones</h2><button id="close-advanced" aria-label="Cerrar propiedades">&times;</button></div>';
    advanced.append(form, el('editor-snap').parentElement!);
    editor.append(advanced);
    const bar = document.createElement('section'); bar.id = 'object-actions'; bar.className = 'context-bar'; bar.hidden = true;
    bar.innerHTML = '<strong id="context-name"></strong><div id="selected-actions"></div><button id="object-size">Tamaño</button><button id="object-image" hidden>Cambiar imagen</button><button id="object-more">Más opciones</button><button id="placement-rotate" hidden>Girar ↻</button>';
    editor.append(bar);
    const selectedActions = bar.querySelector('#selected-actions')!;
    for (const id of ['editor-move','editor-rotate','editor-copy','editor-delete']) selectedActions.append(el(id));
    selectedActions.insertBefore(el('object-size'), el('editor-copy'));
    el('editor-move').textContent = 'Mover'; el('editor-rotate').textContent = 'Girar';
    bar.append(el('placement-size'), placement);
    const size = document.createElement('section'); size.id = 'object-size-panel'; size.className = 'compact-panel'; size.hidden = true;
    size.innerHTML = '<div class="compact-heading"><h2>Tamaño</h2><button id="close-size" aria-label="Cerrar tamaño">&times;</button></div><label>Escala uniforme<input id="quick-scale" type="number" min=".1" max="10" step="any"></label><button id="apply-size">Aplicar tamaño</button>';
    const bottom = document.createElement('div'); bottom.className = 'build-dock';
    bottom.innerHTML = '<button id="open-add" class="primary-action">+ Agregar</button>';
    bottom.append(el('editor-undo'),el('editor-redo'));
    const save = document.createElement('div'); save.className = 'save-dock';
    save.append(el('editor-state')); const saveButton = document.createElement('button'); saveButton.id = 'quick-save'; saveButton.className = 'primary-action'; saveButton.textContent = 'Guardar cambios'; save.append(saveButton);
    const notice = el('editor-notice'); notice.classList.add('context-notice');
    editor.replaceChildren(add, advanced, size, bar, bottom, save, notice, el('editor-no-selection'));
    const closePanels = () => { add.hidden = advanced.hidden = size.hidden = true; };
    el('open-add').onclick = () => { const open = add.hidden; closePanels(); add.hidden = !open; };
    el('close-add').onclick = () => add.hidden = true;
    el('close-advanced').onclick = () => advanced.hidden = true;
    el('close-size').onclick = () => size.hidden = true;
    el('object-image').onclick = () => {
        closePanels(); el('catalog-dialog').dataset.filter = 'FOTO'; el('open-catalog').click();
    };
    el('object-more').onclick = () => { const open = advanced.hidden; closePanels(); advanced.hidden = !open; };
    el('object-size').onclick = () => {
        closePanels();
        if (!el('surface-properties').hidden) { advanced.hidden = false; (form.querySelector('[name=width]') as HTMLInputElement).focus(); return; }
        size.hidden = false; (el('quick-scale') as HTMLInputElement).value = (form.querySelector('[name=scale]') as HTMLInputElement).value;
    };
    el('apply-size').onclick = () => {
        const input = el('quick-scale') as HTMLInputElement; if (!input.reportValidity() || !input.value) return;
        (form.querySelector('[name=scale]') as HTMLInputElement).value = input.value; (form as HTMLFormElement).requestSubmit();
    };
    el('placement-rotate').onclick = () => el('editor-rotate').click();
    el('quick-save').onclick = () => el('open-appearances').click();
    el('add-architecture').onclick = () => { construction.open = !construction.open; };
    add.querySelectorAll<HTMLButtonElement>('[data-library]').forEach(button => button.onclick = () => {
        el('catalog-dialog').dataset.filter = button.dataset.library; add.hidden = true; el('open-catalog').click();
    });
    el('open-editor').addEventListener('click', () => { el('ambient-panel').hidden = true; closePanels(); });
    el('open-ambient').addEventListener('click', () => { if (!editor.hidden) { el('open-editor').click(); el('ambient-panel').hidden = false; } });
    let lastSelection = '';
    const setHidden = (node: HTMLElement, value: boolean) => { if (node.hidden !== value) node.hidden = value; };
    function sync() {
        const moving = !placement.hidden, selected = !form.hidden;
        setHidden(el('object-image'), moving || !selected || form.dataset.kind !== 'photo');
        setHidden(bar, !moving && !selected); setHidden(selectedActions as HTMLElement, moving);
        setHidden(el('object-size'), moving); setHidden(el('object-more'), moving); setHidden(el('placement-rotate'), !moving);
        const name = (form.querySelector('[name=name]') as HTMLInputElement).value;
        el('context-name').textContent = moving ? 'Colocando objeto' : name;
        if (moving || !selected || name !== lastSelection) closePanels(); lastSelection = name;
        if (!editor.hidden) el('ambient-panel').hidden = true;
    }
    const observer = new MutationObserver(sync);
    for (const target of [form, placement, editor]) observer.observe(target, {attributes:true, attributeFilter:['hidden','data-kind']});
    document.querySelector('#scene canvas')?.addEventListener('pointerup', sync);
    sync();
}
