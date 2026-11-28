import type { SceneDocument } from '../domain/scene';

export function startRoomControls(workspace: {
    capture(): SceneDocument;
    controlRoom(zone: string | undefined, kind: 'light' | 'blind', active: boolean): Promise<boolean>;
}) {
    const open = document.createElement('button');
    open.id = 'open-room-controls';
    open.textContent = 'Ambiente'; open.setAttribute('aria-expanded', 'false');
    open.setAttribute('aria-controls', 'room-controls-panel');
    document.querySelector('.top-actions')!.prepend(open);
    const panel = document.createElement('aside');
    panel.id = 'room-controls-panel';
    panel.className = 'ambient-panel'; panel.hidden = true;
    panel.setAttribute('aria-label', 'Luces y persianas');
    document.body.append(panel);
    function render() {
        const scrollTop = panel.querySelector('.room-controls-body')?.scrollTop ?? 0;
        panel.replaceChildren();
        const header = document.createElement('div'); header.className = 'room-controls-header';
        const body = document.createElement('div'); body.className = 'room-controls-body';
        const footer = document.createElement('div'); footer.className = 'room-controls-footer';
        panel.append(header, body, footer);
        const title = document.createElement('h2'); title.textContent = 'Luces y persianas'; header.append(title);
        const close = document.createElement('button'); close.className = 'icon-button room-controls-close';
        close.setAttribute('aria-label', 'Cerrar luces y persianas'); close.title = 'Cerrar';
        close.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m6 6 12 12M6 18 18 6"/></svg>';
        close.onclick = () => { panel.hidden = true; open.setAttribute('aria-expanded', 'false'); open.focus(); }; header.append(close);
        let scene: SceneDocument;
        try { scene = workspace.capture(); } catch { return; }
        const controls = scene.instances.flatMap(i => i.control ? [i.control] : []);
        const notice = document.createElement('p'); notice.setAttribute('role', 'status');
        const button = (zone: string | undefined, kind: 'light' | 'blind', row: HTMLElement) => {
            const matches = controls.filter(c => c.kind === kind && (!zone || c.zone === zone));
            if (!matches.length) return;
            const active = matches.every(c => c.active);
            const action = document.createElement('button');
            action.textContent = kind === 'light' ? active ? 'Apagar luces' : 'Encender luces' : active ? 'Cerrar persianas' : 'Abrir persianas';
            action.setAttribute('aria-label', action.textContent + ' · ' + (zone ?? 'Toda la oficina'));
            action.onclick = async () => {
                panel.querySelectorAll('button').forEach(b => b.disabled = true);
                try {
                    if (!await workspace.controlRoom(zone, kind, !active)) throw new Error('Esperá a que termine la operación actual.');
                    render();
                    const replacement = Array.from(panel.querySelectorAll<HTMLButtonElement>('[data-control-kind]')).find(b => b.dataset.controlKind === kind && b.dataset.controlZone === (zone ?? ''));
                    replacement?.focus({preventScroll: true});
                } catch (error) { notice.textContent = String(error instanceof Error ? error.message : error); panel.querySelectorAll('button').forEach(b => b.disabled = false); }
            };
            action.dataset.controlKind = kind; action.dataset.controlZone = zone ?? '';
            row.append(action);
        };
        for (const zone of [undefined, ...new Set(controls.map(c => c.zone))]) {
            const section = document.createElement('section');
            const heading = document.createElement('h3'); heading.textContent = zone ?? 'Toda la oficina';
            const row = document.createElement('div'); row.className = 'room-controls-actions';
            section.append(heading, row); body.append(section);
            button(zone, 'light', row); button(zone, 'blind', row);
        }
        if (!controls.length) notice.textContent = 'Esta oficina no tiene luces ni persianas configuradas.';
        footer.append(notice);
        if (controls.length) {
            const save = document.createElement('button'); save.textContent = 'Guardar cambios'; save.className = 'room-controls-save primary-action';
            save.onclick = () => { panel.hidden = true; open.setAttribute('aria-expanded', 'false'); document.getElementById('open-appearances')!.click(); }; footer.append(save);
        }
        body.scrollTop = scrollTop;
    }
    open.onclick = () => { panel.hidden = !panel.hidden; open.setAttribute('aria-expanded', String(!panel.hidden)); if (!panel.hidden) { document.getElementById('ambient-panel')!.hidden = true; render(); } };
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && !panel.hidden) { panel.hidden = true; open.setAttribute('aria-expanded', 'false'); open.focus(); } });
    for (const id of ['open-editor', 'open-ambient', 'open-appearances']) document.getElementById(id)!.addEventListener('click', () => { panel.hidden = true; open.setAttribute('aria-expanded', 'false'); });
}
