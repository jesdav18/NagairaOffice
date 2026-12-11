export const labels = {
    ACTIVA: 'En curso', EN_CURSO: 'En curso', PENDIENTE: 'Pendiente',
    PAUSADA: 'Pausada', PAUSA_SOLICITADA: 'Pausando', BLOQUEADA: 'Bloqueada',
    INCIERTA: 'Sin confirmar', LISTA: 'Lista para ejecutar', DENEGADA: 'Denegada',
    PENDIENTE_APROBACION: 'Requiere aprobación', ESPERANDO_APROBACION: 'Esperando aprobación',
    FALLIDA: 'Fallida', COMPLETADA: 'Ejecución terminada', EN_REVISION: 'En revisión',
    ACEPTADA: 'Aceptada', CANCELADA: 'Cancelada', REQUIERE_CAMBIOS: 'Requiere cambios',
    APROBADA: 'Aprobada', RECHAZADA: 'Rechazada', CONFIRMADA: 'Confirmada',
    DESCARTADA: 'Descartada', CERRADA: 'Cerrada', RESERVADA: 'Reservada',
    LIQUIDADA: 'Liquidada', NO_APLICA: 'No aplica'
};

export function text(value) {
    return String(value ?? '');
}

export function esc(value) {
    return text(value).replace(/[&<>"']/g, character => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    })[character]);
}

export function json(value) {
    if (typeof value !== 'string') return value;
    try {
        return JSON.parse(value);
    } catch {
        return null;
    }
}

export function number(value) {
    return value == null ? 'No informado' : Number(value).toLocaleString('es', { maximumFractionDigits: 9 });
}

export function date(value) {
    const parsed = new Date(value);
    return value && Number.isFinite(parsed.getTime())
        ? parsed.toLocaleString('es', { dateStyle: 'short', timeStyle: 'short' }) : '';
}

export function badge(state) {
    const tone = ['ACEPTADA', 'APROBADA', 'COMPLETADA', 'LIQUIDADA'].includes(state) ? 'success'
        : ['BLOQUEADA', 'FALLIDA', 'RECHAZADA', 'DENEGADA'].includes(state) ? 'danger'
        : ['EN_REVISION', 'PENDIENTE_APROBACION', 'INCIERTA', 'REQUIERE_CAMBIOS'].includes(state) ? 'warning'
        : ['ACTIVA', 'EN_CURSO'].includes(state) ? 'active' : 'neutral';
    return `<span class="badge ${tone}">${esc(labels[state] || state || 'Sin estado')}</span>`;
}

export function initials(name) {
    return text(name).trim().split(/\s+/).slice(0, 2).map(part => part[0]).join('').toUpperCase();
}

export function avatar(name, user = false) {
    return `<span class="avatar ${user ? 'user-avatar' : ''}" aria-hidden="true">${esc(initials(name))}</span>`;
}

export function costSummary(modelCalls, invocations = []) {
    const tools = invocations.filter(invocation => invocation.estadoReserva !== 'NO_APLICA'
        || invocation.costoConfirmado != null).map(invocation => ({
        costoTotal: invocation.costoConfirmado,
        moneda: invocation.moneda,
        estadoReserva: invocation.estadoReserva === 'NO_APLICA' ? 'LIQUIDADA' : invocation.estadoReserva
    }));
    const calls = [...(modelCalls || []), ...tools];
    if (!calls.length) return 'Sin consumo registrado';
    const sums = new Map();
    for (const call of calls) {
        if (call.costoTotal == null || call.estadoReserva !== 'LIQUIDADA') continue;
        const currency = call.moneda || 'Moneda no informada';
        sums.set(currency, (sums.get(currency) || 0) + call.costoTotal);
    }
    const pending = calls.some(call => call.costoTotal == null || call.estadoReserva !== 'LIQUIDADA');
    return [...sums].map(([currency, amount]) => `${number(amount)} ${currency}`).join(' + ')
        + (pending ? `${sums.size ? ' · ' : ''}Costo pendiente` : '');
}

export function elapsed(data) {
    const start = data.solicitud?.fechaRegistro || data.conversacion?.fechaCreacion || data.conversation?.fecha;
    if (!start) return '';
    const state = data.solicitud?.estado || data.conversacion?.estado;
    const end = data.solicitud?.fechaFinalizacion || data.conversacion?.fechaCierre
        || (['ACEPTADA', 'CANCELADA'].includes(state) ? data.solicitud?.fechaModificacion || data.conversacion?.fechaModificacion : null);
    if (['ACEPTADA', 'CANCELADA'].includes(state) && !end) return `Creada ${date(start)}`;
    const minutes = Math.max(0, Math.floor(((end ? new Date(end) : new Date()) - new Date(start)) / 60000));
    return `${Math.floor(minutes / 60)} h ${minutes % 60} min transcurridos`;
}

export function blockage(reason) {
    const source = text(reason);
    if (/GENERACION_NO_COMPLETADA|RESPUESTA_VACIA|no produjo una decision|no devolvio una respuesta/i.test(source)) {
        return 'El modelo no logró completar una respuesta utilizable. El trabajo está conservado; revisá el detalle antes de continuar.';
    }
    if (/ocupado.*invocaci|INCIERTA|sin confirmar/i.test(source)) {
        return 'Hay una operación cuyo resultado todavía no está confirmado. Necesita revisión antes de repetirla.';
    }
    if (/presupuesto|costo|monetari/i.test(source)) {
        return 'El trabajo necesita una revisión del presupuesto o de los costos pendientes.';
    }
    if (/timeout|postgres|persistencia|conexi[oó]n/i.test(source)) {
        return 'Una operación no pudo confirmarse por un problema de conexión o persistencia. Consultá el detalle para conocer su estado.';
    }
    if (/limite|límite/i.test(source)) {
        return 'Se alcanzó un límite del trabajo. El detalle conserva el motivo informado por el motor.';
    }
    return 'El trabajo necesita atención para poder continuar. Abrí el detalle del bloqueo para revisar el motivo registrado.';
}

export function icon(name) {
    const paths = {
        menu: 'M4 6h16M4 12h16M4 18h16',
        plus: 'M12 5v14M5 12h14',
        chat: 'M5 4h14v12H9l-4 4V4Z',
        close: 'm6 6 12 12M6 18 18 6',
        panel: 'M3 4h18v16H3V4Zm12 0v16',
        search: 'M10 17a7 7 0 1 0 0-14 7 7 0 0 0 0 14Zm5-2 6 6',
        send: 'm3 3 18 9-18 9 4-9-4-9Zm4 9h14',
        copy: 'M8 8h12v13H8V8ZM4 16H3V3h13v1',
        inspect: 'm8 5-6 7 6 7m8-14 6 7-6 7m-3-16-2 18',
        back: 'm10 5-7 7 7 7M3 12h18',
        refresh: 'M20 7a9 9 0 1 0 1 8M20 2v6h-6'
    };
    return `<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${paths[name] || paths.chat}"/></svg>`;
}

export function button(action, label, symbol, extra = '') {
    return `<button type="button" data-action="${action}" ${extra}>${symbol ? icon(symbol) : ''}<span>${esc(label)}</span></button>`;
}
