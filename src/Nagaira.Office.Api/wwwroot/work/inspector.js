import { badge, costSummary, date, esc, json, labels, number } from './presentation.js';
import { agentName } from './timeline.js';

export const inspectionTabs = [
    ['runs', 'Ejecuciones'], ['tools', 'Herramientas'], ['costs', 'Consumo y costos'],
    ['context', 'Contexto'], ['sessions', 'Sesiones'], ['decisions', 'Decisiones'], ['audit', 'Auditoría']
];

const outcomes = {
    Exito: 'Éxito funcional',
    FalloRecuperable: 'Fallo recuperable',
    FalloDefinitivo: 'Fallo definitivo',
    Incierto: 'Resultado incierto'
};

function artifactValue(artifact) {
    return artifact?.ubicacion?.startsWith('json:') ? json(artifact.ubicacion.slice(5)) : artifact;
}

export function inspectionRecords(tab, data, config) {
    const artifacts = data.artefactos || [];
    const artifact = id => artifactValue(artifacts.find(item => item.id === id));
    const record = (item, title, description, raw = item) => ({
        id: item.id, title, description, state: item.estado,
        time: item.fechaHoraInicio || item.fechaCreacion || item.fechaEvento || item.fechaEnvio,
        raw
    });
    if (tab === 'runs') {
        return (data.ejecuciones || []).map(item => record(item, agentName(config, item.agenteId),
            item.tipo, { ejecucion: item, activaciones: (data.activaciones || []).filter(value => value.ejecucionId === item.id) }));
    }
    if (tab === 'tools') {
        return (data.invocaciones || []).map(item => ({ ...record(item,
            (data.accionesHerramientas || []).find(action => action.id === item.accionHerramientaId)?.nombre || 'Operación de herramienta',
            `${outcomes[json(item.efectosExternos)?.resultado] || 'Resultado funcional no informado'} \u00b7 Costo confirmado: ${number(item.costoConfirmado)} ${item.moneda || ''}`,
            { invocacion: item, parametros: artifact(item.parametrosArtefactoId),
                configuracion: artifact(item.configuracionEfectivaArtefactoId), resultado: artifact(item.resultadoArtefactoId) }),
        retry: item.estado === 'INCIERTA' && item.costoReservado === 0 }));
    }
    if (tab === 'costs') {
        return (data.llamadasModelo || []).map(item => {
            const input = artifactValue(artifacts.find(value => value.nombre === `entrada-modelo:${item.id}`));
            const receipt = (data.eventos || []).filter(event => event.tipo === 'CONSUMO_MODELO')
                .map(event => json(event.detalle)).find(event => event?.llamadaId === item.id)?.detalle;
            const output = artifactValue(artifacts.find(value => value.nombre === `respuesta-modelo:${item.id}`));
            return record(item, `${item.modelo} · intento ${item.numeroIntento}`,
                `${number(item.tokensEntrada)} entrada · ${number(item.tokensSalida)} salida · ${number(item.costoTotal)} ${item.moneda || ''}`,
                { llamada: item, tarifaHistorica: input?.tarifa || receipt,
                    configuracionHistorica: input?.configuracionRuntime, consumoProveedor: receipt,
                    entrada: input, respuesta: output });
        });
    }
    if (tab === 'context') {
        return [
            ...(data.entradas || []).map(item => record(item, 'Contexto del ciclo', 'Instrucciones e historial enviados',
                { ...item, contenido: json(item.contenido) || item.contenido })),
            ...artifacts.filter(item => item.nombre?.startsWith('entrada-modelo:'))
                .map(item => record(item, 'Entrada efectiva al modelo', 'Configuración y parámetros de la llamada', artifactValue(item))),
            ...(data.conversation ? [record({ id: data.conversation.id }, 'Resumen del chat',
                'Contexto conservado por el agente', data.conversation)] : [])
        ];
    }
    if (tab === 'sessions') {
        return (data.sesiones || []).map(item => record(item, agentName(config, item.agenteId),
            item.motivoCierre || (item.secuenciaCheckpoint ? 'Progreso guardado' : 'Sin progreso confirmado')));
    }
    if (tab === 'decisions') {
        return (data.decisiones || []).map(item => record(item, 'Decisión del dominio', item.motivo || 'Validación de la propuesta',
            { ...item, respuesta: (data.mensajes || []).find(message => message.id === item.mensajeRespuestaId) }));
    }
    return [
        ...(data.eventos || []).map(item => record(item, item.tipo, 'Evento registrado',
            { ...item, detalle: json(item.detalle) || item.detalle })),
        ...(data.mensajes || []).map(item => record(item, item.tipo || 'Mensaje', 'Registro original',
            { ...item, contenido: json(item.contenido) || item.contenido })),
        ...artifacts.map(item => record(item, item.nombre || 'Documento', 'Artefacto conservado', artifactValue(item))),
        ...(data.turns || []).map(item => record(item, 'Turno de conversación', 'Solicitud y respuesta originales', item))
    ];
}

const inspectionColumns = [
    ['ordinal', '#'], ['time', 'Fecha'], ['title', 'Registro'],
    ['description', 'Resumen'], ['state', 'Estado']
];

const inspectionCollator = new Intl.Collator('es', { numeric: true, sensitivity: 'base' });

function sortValue(record, key) {
    if (key === 'time') {
        const timestamp = record.time ? Date.parse(record.time) : NaN;
        return Number.isFinite(timestamp) ? timestamp : null;
    }
    if (key === 'state') return labels[record.state] || record.state || null;
    return record[key] ?? null;
}

export function sortInspectionRecords(records, sort) {
    const indexed = records.map((record, index) => ({ ...record, ordinal: index + 1 }));
    if (!sort || !inspectionColumns.some(([key]) => key === sort.key)) return indexed;
    const direction = sort.direction === 'descending' ? -1 : 1;
    return indexed.sort((left, right) => {
        const first = sortValue(left, sort.key);
        const second = sortValue(right, sort.key);
        if (first == null && second == null) return left.ordinal - right.ordinal;
        if (first == null) return 1;
        if (second == null) return -1;
        const comparison = typeof first === 'number' && typeof second === 'number'
            ? first - second : inspectionCollator.compare(String(first), String(second));
        return comparison * direction || left.ordinal - right.ordinal;
    });
}

function inspectionHeading(key, label, sort) {
    const active = sort?.key === key;
    const direction = active ? sort.direction : 'none';
    const next = active && direction === 'ascending' ? 'descendente' : 'ascendente';
    const indicator = active ? (direction === 'ascending' ? '\u2191' : '\u2193') : '\u2195';
    return `<th scope="col" aria-sort="${direction}">
        <button type="button" id="inspection-sort-${key}" data-inspect-sort="${key}"
            aria-label="${esc(label)}: ordenar ${next}">${esc(label)} <span aria-hidden="true">${indicator}</span></button>
    </th>`;
}

export function inspectorMarkup(records, tab, data, page, size, sort) {
    const start = page * size;
    const visible = records.slice(start, start + size);
    const calls = data.llamadasModelo || [];
    const tokens = calls.reduce((sum, call) => sum + (call.tokensEntrada || 0) + (call.tokensSalida || 0), 0);
    return `${tab === 'costs' ? `<div class="inspector-summary"><strong>${esc(costSummary(data.llamadasModelo, data.invocaciones))}</strong>
        <p>Modelos: ${esc(costSummary(data.llamadasModelo))}</p>
        ${data.invocaciones?.length ? `<p>Herramientas: ${esc(costSummary([], data.invocaciones))}</p>` : ''}
        <p>${number(calls.length)} llamadas \u00b7 ${number(tokens)} tokens informados</p>
        ${calls.some(call => call.tokensEntrada == null || call.tokensSalida == null) ? '<p>Hay consumos de tokens sin confirmar.</p>' : ''}
        <p>Tarifas conservadas por intento. Los cambios del catálogo no alteran el historial.</p></div>` : ''}
        ${visible.length ? `<table class="inspection-grid" aria-label="Registros del inspector">
            <thead><tr>
                ${inspectionColumns.map(([key, label]) => inspectionHeading(key, label, sort)).join('')}
                <th scope="col">Detalle</th>
            </tr></thead>
            ${visible.map((record, index) => `<tbody class="inspection-record">
                <tr>
                    <td class="inspection-index">${record.ordinal}</td>
                    <td class="inspection-date"><time>${esc(date(record.time))}</time></td>
                    <th scope="row">${esc(record.title)}</th>
                    <td>${esc(record.description)}</td>
                    <td>${record.state ? badge(record.state) : '\u2014'}</td>
                    <td class="inspection-actions">
                        <details data-record="${start + index}" data-preserve="inspection-${tab}-${esc(record.id)}">
                            <summary aria-controls="inspection-detail-${start + index}" aria-label="Inspeccionar ${esc(record.title)}">Ver</summary>
                        </details>
                        ${record.retry ? `<button type="button" data-retry-tool="${esc(record.id)}">Solicitar reintento seguro</button>` : ''}
                    </td>
                </tr>
                <tr class="inspection-expanded">
                    <td colspan="6"><div id="inspection-detail-${start + index}" data-record-content></div></td>
                </tr>
            </tbody>`).join('')}
        </table>` : '<p class="empty-state">No hay registros disponibles en esta secci\u00f3n.</p>'}
        <nav class="pagination" aria-label="Páginas del inspector">
            <button type="button" data-inspect-page="${page - 1}" ${page === 0 ? 'disabled' : ''}>Anterior</button>
            <span>${records.length ? start + 1 : 0}–${Math.min(start + size, records.length)} de ${records.length}</span>
            <button type="button" data-inspect-page="${page + 1}" ${start + size >= records.length ? 'disabled' : ''}>Siguiente</button>
        </nav>`;
}
