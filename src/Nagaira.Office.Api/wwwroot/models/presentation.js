export const collator = new Intl.Collator('es', { numeric: true, sensitivity: 'base' });

export function esc(value) {
    return String(value ?? '').replace(/[&<>"']/g, character => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    })[character]);
}

export function number(value) {
    return value == null ? 'Sin informar' : Number(value).toLocaleString('es', { maximumFractionDigits: 12 });
}

export function date(value) {
    return value && Number.isFinite(Date.parse(value)) ? new Date(value).toLocaleString('es') : 'Sin informar';
}

export function normalize(value) {
    return String(value ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLocaleLowerCase('es');
}

export function same(first, second) {
    if (first === second) return true;
    if (!first || !second || typeof first !== 'object' || typeof second !== 'object') return false;
    const keys = new Set([...Object.keys(first), ...Object.keys(second)]);
    return [...keys].every(key => same(first[key], second[key]));
}

export function configuration(model, capabilities) {
    const missing = [];
    if (!capabilities.length) missing.push('capacidades verificadas');
    if (model.costoEntrada == null || model.costoSalida == null) missing.push('precios');
    if (!model.moneda || !model.unidadPrecioTokens) missing.push('moneda y unidad de precio');
    if (!model.ventanaContexto || !model.maxTokensSalida) missing.push('contexto y salida');
    return {
        complete: missing.length === 0,
        label: missing.length ? 'Requiere datos' : 'Configurado',
        description: missing.length ? `Falta completar: ${missing.join(', ')}.`
            : 'Capacidades, precios y l\u00edmites informados. La elegibilidad depende de las pol\u00edticas y permisos del agente.'
    };
}

export function help(id, text) {
    return `<details class="model-help"><summary aria-label="Ayuda del par\u00e1metro" aria-controls="help-${id}">?</summary><p id="help-${id}">${esc(text)}</p></details>`;
}

export function field(name, label, control, hint) {
    return `<div class="model-field"><div class="model-field-title"><label for="model-${name}">${esc(label)}</label>${help(name, hint)}</div>${control}</div>`;
}

export function input(name, label, value, hint, attributes = '') {
    return field(name, label, `<input id="model-${name}" name="${name}" value="${esc(value)}" ${attributes}>`, hint);
}

export function numeric(name, label, value, hint, minimum, integer = false) {
    return input(name, label, value, hint, `type="number" min="${minimum}" step="${integer ? '1' : 'any'}"`);
}
