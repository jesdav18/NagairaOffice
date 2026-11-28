// Shared action icons for static forms and dynamically rendered panels.
(() => {
    const paths = {
        chat: 'M21 11a8 8 0 0 1-8 8H7l-4 3V11a9 9 0 0 1 18 0ZM7 10h10M7 14h6',
        send: 'm3 3 18 9-18 9 4-9-4-9Zm4 9h14',
        save: 'M5 3h12l4 4v14H3V3h2Zm2 0v6h10V3M7 21v-8h10v8',
        trash: 'M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7m4-7v7',
        close: 'm6 6 12 12M6 18 18 6',
        plus: 'M12 5v14M5 12h14',
        check: 'm5 12 4 4L19 6',
        home: 'm3 10 9-7 9 7v11h-6v-7H9v7H3Z',
        users: 'M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M16 4a4 4 0 0 1 0 8m6 9v-2a4 4 0 0 0-3-4M13 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0',
        folder: 'M3 7V4h6l2 3h10v14H3ZM3 11h18',
        refresh: 'M20 7V3m0 4h-4M4 17v4m0-4h4M4 9a8 8 0 0 1 13-5l3 3M4 17l3 3a8 8 0 0 0 13-5',
        settings: 'M4 7h16M4 17h16M8 4v6m8 4v6',
        copy: 'M8 8h13v13H8ZM16 8V3H3v13h5',
        edit: 'm4 16 12-12 4 4L8 20H4ZM13 7l4 4',
        light: 'M9 18h6m-5 3h4M8 14a6 6 0 1 1 8 0l-1 2H9ZM12 1v1',
        blind: 'M3 3h18v18H3ZM3 7h18M3 11h18M3 15h18M17 15v4',
        play: 'm8 4 12 8-12 8Z',
        left: 'm14 5-7 7 7 7',
        right: 'm10 5 7 7-7 7',
        upload: 'M12 16V3m-5 5 5-5 5 5M3 15v6h18v-6',
        move: 'M12 2v20M2 12h20m-13-7 3-3 3 3m-6 14 3 3 3-3M5 9l-3 3 3 3m14-6 3 3-3 3',
        grid: 'M3 3h18v18H3ZM3 9h18M3 15h18M9 3v18M15 3v18',
        minus: 'M5 12h14',
        login: 'M14 3h7v18h-7M3 12h12m-4-4 4 4-4 4',
        history: 'M3 3v6h6M3 9a9 9 0 1 1 0 6M12 7v5l3 2',
    };
    const rules = [
        [/enviar/, 'send'], [/chat|conversacion/, 'chat'], [/instrucciones/, 'edit'], [/contexto/, 'history'],
        [/eliminar|borrar|quitar|archivar/, 'trash'], [/cancelar|cerrar|volver|salir/, 'close'],
        [/guardar/, 'save'], [/copi|duplicar/, 'copy'], [/actualizar|sincron|reintentar|intentar|girar|rotar|rehacer/, 'refresh'],
        [/deshacer|historial/, 'history'], [/persiana|ventana/, 'blind'], [/luz|luces|ambiente/, 'light'],
        [/personaje|agente|acceso|equipo/, 'users'], [/configura|propiedad|opcion|menu|politica|comportamiento|perfil|limite|capacidad/, 'settings'],
        [/construir|editar|renombrar/, 'edit'], [/importar|publicar|archivo/, 'upload'],
        [/mover/, 'move'], [/reducir|alejar/, 'minus'], [/tamano|acercar|agregar|nuev|crear|anadir/, 'plus'],
        [/anterior|izquierda/, 'left'], [/siguiente|derecha/, 'right'], [/ejecutar|iniciar|reproducir|rutina/, 'play'],
        [/ingresar|sesion/, 'login'], [/aplicar|aceptar|usar|confirmar/, 'check'],
        [/oficina|inicio|encuadrar/, 'home'], [/catalogo|biblioteca|abrir|proveedor/, 'folder'],
    ];
    function decorate(button) {
        if (!(button instanceof HTMLElement)) return;
        const label = (button.getAttribute('aria-label') || button.textContent || '').trim();
        const text = label.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
        const icon = button.id === 'rotate-left' ? 'history' : rules.find(([pattern]) => pattern.test(text))?.[1] || 'grid';
        const tone = /eliminar|borrar|archivar/.test(text) ? 'danger' : /guardar|aplicar|crear|publicar|ingresar|aceptar|ejecutar/.test(text) ? 'primary' : 'neutral';
        if (button.dataset.uiTone !== tone) button.dataset.uiTone = tone;
        if (button.querySelector('svg')) return;
        if (button.dataset.uiIcon === icon) return;
        button.dataset.uiIcon = icon;
        const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="black" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="${paths[icon]}"/></svg>`;
        button.style.setProperty('--action-icon', `url("data:image/svg+xml,${encodeURIComponent(svg)}")`);
        if (/^[×+−↶↷⌂▦]$/.test(button.textContent.trim())) button.classList.add('ui-glyph');
    }
    function scan(root) {
        if (!(root instanceof Element)) return;
        if (root.matches('button,summary')) decorate(root);
        root.querySelectorAll('button,summary').forEach(decorate);
    }
    scan(document.body);
    new MutationObserver(records => {
        for (const record of records) {
            const target = record.target instanceof Element ? record.target : record.target.parentElement;
            const button = target?.closest('button,summary');
            if (button) decorate(button);
            record.addedNodes.forEach(scan);
        }
    }).observe(document.body, {childList: true, subtree: true, characterData: true});
})();
