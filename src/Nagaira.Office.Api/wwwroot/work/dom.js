export function preserve(region, change) {
    const drafts = new Map([...region.querySelectorAll('[data-draft]')].map(element => [element.dataset.draft, element.value]));
    const expanded = new Set([...region.querySelectorAll('details[open][data-preserve]')].map(element => element.dataset.preserve));
    const focused = region.contains(document.activeElement) ? document.activeElement : null;
    const focusId = focused?.id;
    const selection = focused?.tagName === 'TEXTAREA' ? [focused.selectionStart, focused.selectionEnd] : null;
    const top = region.scrollTop;
    change();
    for (const element of region.querySelectorAll('[data-draft]')) {
        if (drafts.has(element.dataset.draft)) element.value = drafts.get(element.dataset.draft);
    }
    for (const element of region.querySelectorAll('details[data-preserve]')) {
        if (expanded.has(element.dataset.preserve)) element.open = true;
    }
    if (focusId) {
        const next = document.getElementById(focusId);
        if (next && next !== focused) {
            next.focus({ preventScroll: true });
            if (selection) next.setSelectionRange(...selection);
        }
    }
    region.scrollTop = top;
}

export function updateRegion(region, html) {
    if (region.savedMarkup === html) return;
    preserve(region, () => {
        region.innerHTML = html;
        region.savedMarkup = html;
    });
}

export function reconcileMessages(region, items, render) {
    const existing = new Map([...region.children].map(element => [element.dataset.message, element]));
    const wanted = new Set(items.map(item => item.id));
    preserve(region, () => {
        for (const [id, element] of existing) {
            if (!wanted.has(id)) element.remove();
        }
        let previous = null;
        for (const item of items) {
            const html = render(item);
            let element = existing.get(item.id);
            if (!element || element.savedMarkup !== html) {
                const template = document.createElement('template');
                template.innerHTML = html;
                const next = template.content.firstElementChild;
                next.savedMarkup = html;
                if (element) element.replaceWith(next);
                element = next;
            }
            const target = previous ? previous.nextElementSibling : region.firstElementChild;
            if (target !== element) region.insertBefore(element, target);
            previous = element;
        }
    });
}
