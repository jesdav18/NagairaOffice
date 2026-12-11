import { date, esc, field, help, input, numeric } from './presentation.js';

export const tabs = [
    ['general', 'General'], ['capabilities', 'Capacidades'], ['prices', 'Precios y cach\u00e9'],
    ['context', 'Contexto y tokenizaci\u00f3n'], ['generation', 'Generaci\u00f3n adaptativa']
];

function general(model, provider) {
    return `<div class="model-fields">
        ${input('nombre', 'Nombre', model.nombre, 'Nombre visible del modelo en el cat\u00e1logo y en la selecci\u00f3n de agentes.', 'required')}
        ${input('proveedor', 'Proveedor', provider, 'Proveedor al que pertenece el modelo. Esta asociaci\u00f3n no se modifica desde el editor.', 'readonly')}
        ${input('identificador', 'Identificador del proveedor', model.identificador, 'Identificador utilizado en las llamadas al proveedor. Se conserva el valor registrado.', 'readonly')}
        ${numeric('calidadEstimada', 'Calidad estimada', model.calidadEstimada, 'Evaluaci\u00f3n usada por las estrategias Calidad y Equilibrado. Vac\u00edo significa que no hay evaluaci\u00f3n; Prioridad no la exige.', 0)}
        <div class="model-span">${field('descripcion', 'Descripci\u00f3n', `<textarea id="model-descripcion" name="descripcion" rows="3">${esc(model.descripcion)}</textarea>`, 'Descripci\u00f3n del modelo para quienes configuran la oficina.')}</div>
        ${input('origen', 'Origen de los datos', model.origenDatos, 'Origen registrado por el cat\u00e1logo. Se conserva al guardar.', 'readonly')}
        ${input('sincronizacion', '\u00daltima sincronizaci\u00f3n', date(model.fechaUltimaSincronizacion), 'Fecha informada por el sistema al sincronizar el proveedor.', 'readonly')}
    </div>`;
}

function capabilitiesPanel(model, data) {
    const assigned = new Set(data.relations.filter(item => item.modeloId === model.id).map(item => item.capacidadId));
    const available = data.capabilities.filter(item => item.activo || assigned.has(item.id));
    return `<p class="model-note">Confirm\u00e1 \u00fanicamente capacidades verificadas. La selecci\u00f3n no concede permisos al agente ni garantiza que el adaptador admita todas las opciones.</p>
        <div class="model-capabilities">${available.map(item => `<div class="model-capability">
            <label class="model-check"><input type="checkbox" name="capability" value="${esc(item.id)}" ${assigned.has(item.id) ? 'checked' : ''} ${item.activo ? '' : 'disabled'}><span>${esc(item.nombre)}<small>${esc(item.codigo)}${item.activo ? '' : ' \u00b7 Inactiva'}</small></span></label>
            ${help(`cap-${item.id}`, item.descripcion || 'Capacidad registrada en el cat\u00e1logo del sistema.')}
        </div>`).join('') || '<p>No hay capacidades disponibles en el cat\u00e1logo.</p>'}</div>
        ${[...assigned].some(id => !data.capabilities.some(item => item.id === id)) ? '<p class="model-note">Hay asociaciones sin definici\u00f3n disponible. Se conservar\u00e1n al guardar.</p>' : ''}`;
}

function prices(model) {
    const runtime = model.configuracionRuntime || {};
    return `<div class="model-fields">
        ${numeric('costoEntrada', 'Costo de entrada', model.costoEntrada, 'Precio por la unidad de tokens indicada, en la moneda configurada. Vac\u00edo significa desconocido; cero significa gratuito.', 0)}
        ${numeric('costoSalida', 'Costo de salida', model.costoSalida, 'Precio de los tokens generados por la misma unidad. No se deduce del precio de entrada.', 0)}
        ${input('moneda', 'Moneda', model.moneda, 'C\u00f3digo de moneda de la tarifa del proveedor. Debe ser compatible con la pol\u00edtica de presupuesto de la oficina.')}
        ${numeric('unidadPrecioTokens', 'Tokens por unidad de precio', model.unidadPrecioTokens, 'Cantidad de tokens a la que corresponden los precios de entrada y salida. Us\u00e1 la unidad publicada por el proveedor.', 1, true)}
    </div>
    <fieldset data-runtime><legend>Tarifas de cach\u00e9</legend><div class="model-fields">
        ${numeric('multiplicadorCacheLectura', 'Multiplicador de lectura', runtime.multiplicadorCacheLectura, 'Factor aplicado al precio base de entrada cuando el proveedor informa lectura de cach\u00e9. Vac\u00edo indica tarifa desconocida; cero indica lectura gratuita.', 0)}
        ${numeric('multiplicadorCacheEscritura', 'Multiplicador de escritura', runtime.multiplicadorCacheEscritura, 'Factor aplicado al precio base para crear cach\u00e9. Solo se liquida con el consumo real informado por el proveedor.', 0)}
        ${numeric('maxEntradaTarifa', 'Alcance de la tarifa en tokens de entrada', runtime.maxEntradaTarifa, 'M\u00e1ximo de tokens de entrada cubierto por esta tarifa. Permite distinguir una tarifa verificada de un contexto fuera de su alcance.', 1, true)}
        ${input('referenciaTarifa', 'Fuente de la tarifa', runtime.referenciaTarifa, 'Referencia que respalda los precios configurados. Las llamadas anteriores conservan sus tarifas hist\u00f3ricas.')}
    </div></fieldset>`;
}

function context(model) {
    const runtime = model.configuracionRuntime || {};
    return `<div class="model-fields">
        ${numeric('ventanaContexto', 'Ventana de contexto', model.ventanaContexto, 'Capacidad total verificada en tokens para la entrada y la salida. No representa un aumento del presupuesto autorizado.', 1, true)}
        ${numeric('maxTokensSalida', 'M\u00e1ximo de tokens de salida', model.maxTokensSalida, 'Capacidad m\u00e1xima del modelo. Cada solicitud sigue limitada por su propia pol\u00edtica.', 1, true)}
    </div>
    <fieldset data-runtime><legend>Tokenizaci\u00f3n y estimaci\u00f3n</legend><div class="model-fields">
        ${field('codificacion', 'Codificaci\u00f3n', `<select id="model-codificacion" name="codificacion" required><option value="">Seleccionar</option>${['o200k_base', 'cl100k_base'].map(value => `<option value="${value}" ${runtime.codificacion === value ? 'selected' : ''}>${value}</option>`).join('')}</select>`, 'Codificaciones admitidas por el contador local existente. Seleccion\u00e1 la que corresponda al modelo; la estimaci\u00f3n no sustituye el uso informado por el proveedor.')}
        ${numeric('factorEstimacionEntrada', 'Factor de estimaci\u00f3n de entrada', runtime.factorEstimacionEntrada, 'Multiplica el conteo local para reservar tokens de forma conservadora. El dominio no permite un factor inferior a uno.', 1)}
        ${numeric('tokensAdicionalesEntrada', 'Tokens adicionales de entrada', runtime.tokensAdicionalesEntrada, 'Margen para el formato del proveedor. Se a\u00f1ade al conteo local antes de reservar; admite cero.', 0, true)}
    </div></fieldset>`;
}

function generation(model) {
    const configuration = model.configuracionRuntime?.generacionAdaptativa;
    return `<fieldset data-runtime><legend>Respuestas incompletas</legend>
        <div class="model-field-title"><label class="model-check"><input type="checkbox" name="generationEnabled" ${configuration ? 'checked' : ''}>Adaptar las respuestas incompletas</label>
        ${help('generationEnabled', 'Activa la estrategia existente del router. Cada intento cuenta dentro de la pol\u00edtica del agente y requiere reserva de presupuesto.')}</div>
        <fieldset data-generation><div class="model-fields">
            ${numeric('tokensSalidaIniciales', 'Tokens de salida iniciales', configuration?.tokensSalidaIniciales, 'Salida solicitada en el primer intento. Se ajusta a los l\u00edmites autorizados y a la capacidad del modelo.', 1, true)}
            ${numeric('incrementoTokensSalida', 'Incremento por truncamiento', configuration?.incrementoTokensSalida, 'Aumento permitido cuando el proveedor confirma que alcanz\u00f3 el l\u00edmite de salida. Nunca ampl\u00eda el tope autorizado de la solicitud.', 1, true)}
        </div><div class="model-field-title"><label class="model-check"><input type="checkbox" name="regenerarRespuestaConcisa" ${configuration?.regenerarRespuestaConcisa ? 'checked' : ''}>Regenerar una respuesta m\u00e1s concisa al alcanzar el tope</label>
        ${help('regenerarRespuestaConcisa', 'Permite pedir una nueva respuesta completa. No une fragmentos ni ejecuta acciones de una respuesta parcial. Requiere intentos y presupuesto disponibles.')}</div></fieldset>
        <p class="model-note">Los intentos m\u00e1ximos y el cambio de modelo se configuran en Agentes. Los l\u00edmites de cada solicitud se conservan.</p>
    </fieldset>`;
}

export function editorMarkup(model, data) {
    const provider = data.providers.find(item => item.id === model.proveedorId)?.nombre || 'Proveedor no disponible';
    const panels = { general: general(model, provider), capabilities: capabilitiesPanel(model, data),
        prices: prices(model), context: context(model), generation: generation(model) };
    return `<form class="model-editor" novalidate>
        <div class="model-editor-heading"><div><p class="model-eyebrow">MODELO \u00b7 ${esc(provider)}</p><h1>${esc(model.nombre)}</h1><p>${esc(model.identificador)} \u00b7 ${model.activo ? 'Activo' : 'Inactivo'}</p></div>
            <div class="model-editor-actions"><button type="button" data-cancel class="secondary">Cancelar</button><button type="submit" data-save ${model.activo ? '' : 'disabled'}>Guardar</button></div></div>
        <div class="model-tabs" role="tablist" aria-label="Configuraci\u00f3n del modelo">${tabs.map(([key, label], index) => `<button type="button" role="tab" id="model-tab-${key}" aria-controls="model-panel-${key}" aria-selected="${index === 0}" tabindex="${index === 0 ? '0' : '-1'}" data-tab="${key}">${label}</button>`).join('')}</div>
        <div class="model-runtime-bar"><label class="model-check"><input type="checkbox" name="runtimeEnabled" ${model.configuracionRuntime ? 'checked' : ''} ${model.activo ? '' : 'disabled'}>Configurar tokenizaci\u00f3n, cach\u00e9 y generaci\u00f3n para este modelo</label>
            ${help('runtimeEnabled', 'Desactivado conserva la configuraci\u00f3n t\u00e9cnica de compatibilidad. Al activarlo, los campos de estas pesta\u00f1as la sustituyen en intentos nuevos. Los costos hist\u00f3ricos no cambian.')}</div>
        <p class="model-feedback" role="status" aria-live="polite" hidden></p>
        ${model.activo ? '' : '<p class="model-note">Este modelo est\u00e1 inactivo. El endpoint existente permite consultarlo, pero no editarlo.</p>'}
        <div class="model-editor-scroll"><fieldset class="model-editor-fields" ${model.activo ? '' : 'disabled'}>
            ${tabs.map(([key, label], index) => `<section id="model-panel-${key}" role="tabpanel" aria-labelledby="model-tab-${key}" ${index ? 'hidden' : ''}><h2>${label}</h2>${panels[key]}</section>`).join('')}
        </fieldset></div>
    </form>`;
}

function numberOrNull(value) {
    if (value == null || value === '') return null;
    const number = Number(value);
    if (!Number.isFinite(number)) throw new Error('Revis\u00e1 los valores num\u00e9ricos del formulario.');
    return number;
}

export function readEditor(form, model, data) {
    const fields = Object.fromEntries(new FormData(form));
    const { id, activo, ...original } = model;
    let configuracionRuntime = null;
    if (fields.runtimeEnabled) {
        configuracionRuntime = {
            ...(model.configuracionRuntime || {}),
            codificacion: fields.codificacion,
            factorEstimacionEntrada: Number(fields.factorEstimacionEntrada),
            tokensAdicionalesEntrada: Number(fields.tokensAdicionalesEntrada),
            multiplicadorCacheLectura: numberOrNull(fields.multiplicadorCacheLectura),
            multiplicadorCacheEscritura: numberOrNull(fields.multiplicadorCacheEscritura),
            maxEntradaTarifa: numberOrNull(fields.maxEntradaTarifa),
            referenciaTarifa: fields.referenciaTarifa?.trim() || null,
            generacionAdaptativa: fields.generationEnabled ? {
                tokensSalidaIniciales: Number(fields.tokensSalidaIniciales),
                incrementoTokensSalida: Number(fields.incrementoTokensSalida),
                regenerarRespuestaConcisa: Boolean(fields.regenerarRespuestaConcisa)
            } : null
        };
    }
    const values = {
        ...original,
        nombre: fields.nombre.trim(),
        descripcion: fields.descripcion.trim() || null,
        configuracionRuntime,
        moneda: fields.moneda.trim().toUpperCase() || null
    };
    for (const key of ['calidadEstimada', 'costoEntrada', 'costoSalida', 'unidadPrecioTokens', 'ventanaContexto', 'maxTokensSalida']) {
        values[key] = numberOrNull(fields[key]);
    }
    const capabilityIds = new Set(new FormData(form).getAll('capability'));
    const editable = new Set(data.capabilities.filter(item => item.activo).map(item => item.id));
    for (const relation of data.relations.filter(item => item.modeloId === model.id)) {
        if (!editable.has(relation.capacidadId)) capabilityIds.add(relation.capacidadId);
    }
    return { values, capabilityIds };
}
