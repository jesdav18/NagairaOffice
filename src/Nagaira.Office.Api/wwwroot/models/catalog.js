import { collator, configuration, esc, normalize, number } from './presentation.js';

const columns = [
    ['name', 'Modelo'], ['provider', 'Proveedor'], ['capabilities', 'Capacidades'],
    ['input', 'Entrada'], ['output', 'Salida'], ['context', 'Contexto'],
    ['configuration', 'Configuraci\u00f3n'], ['active', 'Estado']
];

export function catalogRows(data) {
    return data.models.map(model => {
        const relations = data.relations.filter(item => item.modeloId === model.id);
        const capabilities = relations.map(relation => data.capabilities.find(item => item.id === relation.capacidadId))
            .filter(Boolean).sort((left, right) => collator.compare(left.nombre, right.nombre));
        return {
            model,
            provider: data.providers.find(item => item.id === model.proveedorId)?.nombre || 'Proveedor no disponible',
            capabilities,
            configuration: configuration(model, relations)
        };
    });
}

function value(row, key) {
    const model = row.model;
    switch (key) {
        case 'name': return model.nombre;
        case 'provider': return row.provider;
        case 'capabilities': return row.capabilities.map(item => item.nombre).join(', ');
        case 'context': return model.ventanaContexto;
        case 'configuration': return row.configuration.label;
        case 'active': return model.activo ? 'Activo' : 'Inactivo';
        case 'input': return model.costoEntrada != null && model.unidadPrecioTokens && model.moneda
            ? model.costoEntrada / model.unidadPrecioTokens : null;
        case 'output': return model.costoSalida != null && model.unidadPrecioTokens && model.moneda
            ? model.costoSalida / model.unidadPrecioTokens : null;
        default: return model.nombre;
    }
}

export function filterRows(rows, state) {
    const query = normalize(state.search);
    return rows.filter(row => {
        const model = row.model;
        return (!query || normalize([model.nombre, model.identificador, row.provider,
            ...row.capabilities.map(item => item.nombre)].join(' ')).includes(query))
            && (!state.provider || model.proveedorId === state.provider)
            && (!state.capability || row.capabilities.some(item => item.id === state.capability))
            && (!state.active || model.activo === (state.active === 'active'))
            && (!state.configuration || row.configuration.complete === (state.configuration === 'complete'));
    }).sort((left, right) => {
        const first = value(left, state.sort);
        const second = value(right, state.sort);
        if (first == null || second == null) return first == null && second == null ? collator.compare(left.model.nombre, right.model.nombre) : first == null ? 1 : -1;
        let comparison = 0;
        if (state.sort === 'input' || state.sort === 'output') comparison = collator.compare(left.model.moneda, right.model.moneda);
        comparison ||= typeof first === 'number' && typeof second === 'number' ? first - second : collator.compare(first, second);
        return comparison * state.direction || collator.compare(left.model.nombre, right.model.nombre)
            || collator.compare(left.model.id, right.model.id);
    });
}

function options(items, selected) {
    return items.map(item => `<option value="${esc(item.id)}" ${item.id === selected ? 'selected' : ''}>${esc(item.nombre)}</option>`).join('');
}

export function catalogMarkup(data, state) {
    const providers = data.providers.filter(provider => data.models.some(model => model.proveedorId === provider.id))
        .sort((left, right) => collator.compare(left.nombre, right.nombre));
    const capabilities = [...data.capabilities].sort((left, right) => collator.compare(left.nombre, right.nombre));
    return `<div class="model-heading"><div><p class="model-eyebrow">CONFIGURACI\u00d3N</p><h1>Modelos</h1>
        <p>Cat\u00e1logo real de los proveedores conectados a esta oficina.</p></div><span class="model-count">${number(data.models.length)} modelos</span></div>
        ${data.models.length ? '' : '<p class="model-note">El cat\u00e1logo est\u00e1 vac\u00edo. Conect\u00e1 un proveedor y sincroniz\u00e1 sus modelos. <button type="button" data-providers class="secondary">Ir a proveedores</button></p>'}
        <div class="model-filters" role="search" aria-label="Buscar modelos">
            <label class="model-search">Buscar<input type="search" data-filter="search" placeholder="Nombre, identificador o capacidad" value="${esc(state.search)}"></label>
            <label>Proveedor<select data-filter="provider"><option value="">Todos</option>${options(providers, state.provider)}</select></label>
            <label>Capacidad<select data-filter="capability"><option value="">Todas</option>${options(capabilities, state.capability)}</select></label>
            <label>Configuraci\u00f3n<select data-filter="configuration"><option value="">Todas</option><option value="complete" ${state.configuration === 'complete' ? 'selected' : ''}>Configurado</option><option value="pending" ${state.configuration === 'pending' ? 'selected' : ''}>Requiere datos</option></select></label>
            <label>Estado<select data-filter="active"><option value="">Todos</option><option value="active" ${state.active === 'active' ? 'selected' : ''}>Activo</option><option value="inactive" ${state.active === 'inactive' ? 'selected' : ''}>Inactivo</option></select></label>
            <button type="button" data-clear class="secondary">Limpiar</button>
        </div>
        <div class="model-table-scroll" tabindex="0" role="region" aria-label="Cat\u00e1logo de modelos"><table class="model-table"><thead></thead><tbody></tbody></table></div>
        <div class="model-pagination"></div>
        <p class="model-footnote">Precios en la moneda y unidad informadas por cada modelo. Al ordenar costos se agrupan por moneda y se compara el precio por token. \u00abConfigurado\u00bb indica datos b\u00e1sicos completos; no garantiza elegibilidad para todos los agentes.</p>`;
}

export function headings(state) {
    return `<tr>${columns.map(([key, label]) => `<th scope="col" aria-sort="${state.sort === key ? state.direction === 1 ? 'ascending' : 'descending' : 'none'}"><button type="button" data-sort="${key}" aria-label="${esc(label)}: ordenar ${state.sort === key && state.direction === 1 ? 'descendente' : 'ascendente'}">${esc(label)}<span aria-hidden="true">${state.sort === key ? state.direction === 1 ? '\u2191' : '\u2193' : '\u2195'}</span></button></th>`).join('')}<th scope="col">Acci\u00f3n</th></tr>`;
}

function price(model, key) {
    if (model[key] == null) return '<span class="model-muted">Sin informar</span>';
    return `${number(model[key])} ${esc(model.moneda || '')}<small>${model.unidadPrecioTokens ? `por ${number(model.unidadPrecioTokens)} tokens` : 'Unidad sin informar'}${model.moneda ? '' : ' \u00b7 Moneda sin informar'}</small>`;
}

export function rowsMarkup(rows) {
    return rows.map(row => `<tr>
        <th scope="row"><button class="model-name" type="button" data-edit="${esc(row.model.id)}">${esc(row.model.nombre)}</button><small>${esc(row.model.identificador)}</small></th>
        <td>${esc(row.provider)}</td>
        <td><div class="model-tags">${row.capabilities.map(item => `<span title="${esc(item.descripcion || item.codigo)}">${esc(item.nombre)}</span>`).join('') || '<span class="model-muted">Sin confirmar</span>'}</div></td>
        <td class="model-number">${price(row.model, 'costoEntrada')}</td>
        <td class="model-number">${price(row.model, 'costoSalida')}</td>
        <td class="model-number">${number(row.model.ventanaContexto)}${row.model.ventanaContexto ? '<small>tokens</small>' : ''}</td>
        <td><span class="model-status ${row.configuration.complete ? 'complete' : 'pending'}" title="${esc(row.configuration.description)}">${esc(row.configuration.label)}</span></td>
        <td><span class="model-status ${row.model.activo ? 'active' : 'inactive'}">${row.model.activo ? 'Activo' : 'Inactivo'}</span></td>
        <td><button class="secondary" type="button" data-edit="${esc(row.model.id)}">${row.model.activo ? 'Editar' : 'Consultar'}</button></td>
    </tr>`).join('') || '<tr><td colspan="9" class="model-empty">No hay modelos que coincidan con los filtros.</td></tr>';
}

export function pagination(state, count) {
    const start = state.page * state.size;
    return `<label>Filas por p\u00e1gina<input aria-label="Filas por p\u00e1gina" data-page-size type="number" min="1" step="1" value="${state.size}"></label>
        <span role="status">${number(count ? start + 1 : 0)}\u2013${number(Math.min(start + state.size, count))} de ${number(count)}</span>
        <button type="button" data-page="${state.page - 1}" ${state.page === 0 ? 'disabled' : ''} class="secondary">Anterior</button>
        <button type="button" data-page="${state.page + 1}" ${start + state.size >= count ? 'disabled' : ''} class="secondary">Siguiente</button>`;
}
