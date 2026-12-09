"use strict";

const state = { page: "overview", office: null, config: null, data: {}, selectedAgent: "", selectedModel: "", result: null };
const content = document.querySelector("#content");
const officeSelect = document.querySelector("#office-select");
const titles = { overview: "Resumen", providers: "Proveedores", models: "Modelos", agents: "Agentes", behavior: "Comportamiento", run: "Chat", history: "Historial", orchestration: "Orquestacion" };
const escapeHtml = value => String(value ?? "").replace(/[&<>"']/g, character => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[character]));
const numberOrNull = value => value === "" ? null : Number(value);
const list = key => state.data[key] || [];
const officeItems = key => list(key).filter(item => item.oficinaId === state.office?.id && (key !== "Agente" || item.activo !== false));
const providerName = id => list("Proveedor").find(item => item.id === id)?.nombre || "Proveedor";
const officeModels = () => list("Modelo").filter(model => officeItems("ProveedorCredencial").some(item => item.proveedorId === model.proveedorId));
const route = key => "/" + (key === "Oficinas" ? state.config.oficinas : state.config.rutas[key]).replace(/^\//, "");
const dateText = value => value ? new Date(value).toLocaleString("es") : "En curso";
const moneyText = item => item.costoTotal == null ? "Desconocido" : `${item.costoTotal.toLocaleString("es", { maximumFractionDigits: 8 })} ${item.moneda || ""}`;

async function request(url, method = "GET", body, signal) {
    const response = await fetch(url, {
        method,
        headers: body === undefined ? {} : { "Content-Type": "application/json", "X-Nagaira-Request":"1" },
        body: body === undefined ? undefined : JSON.stringify(body),
        signal,
        cache: "no-store"
    });
    if (response.status === 204) return null;
    const data = await response.json().catch(() => null);
    if (!response.ok) {
        const validation = data?.errors ? Object.values(data.errors).flat().join("\n") : null;
        throw new Error(validation || data?.detail || data?.title || `La API devolvio ${response.status}.`);
    }
    return data;
}

function notice(message, error = false) {
    if (!message) return;
    return Swal.fire({
        icon: error ? "error" : "success",
        titleText: error ? "No se pudo completar" : "Listo",
        text: message,
        confirmButtonText: "Aceptar",
        target: document.querySelector("dialog[open]") || document.body,
        customClass: { popup: "office-alert" },
        heightAuto: false,
        returnFocus: false,
        confirmButtonColor: "#087f70"
    });
}

async function action(work) {
    const controls = [...document.querySelectorAll("button, select")].filter(item => !item.disabled);
    controls.forEach(item => item.disabled = true);
    notice("");
    try {
        await work();
    } catch (error) {
        notice(error.message || "No se pudo completar la operacion.", true);
    } finally {
        controls.forEach(item => item.disabled = false);
    }
}

async function load() {
    const keys = ["Oficinas", "Proveedor", "ProveedorCredencial", "Modelo", "Capacidad", "ModeloCapacidad", "Agente", "AgenteModelo", "PoliticaEnrutamiento", "LlamadaModelo"];
    const values = await Promise.all(keys.map(key => request(route(key))));
    keys.forEach((key, index) => state.data[key] = values[index]);
    const preferred = state.office?.id || new URLSearchParams(location.search).get("office") || localStorage.getItem("nagaira.office");
    state.office = list("Oficinas").find(item => item.id === preferred) || list("Oficinas")[0] || null;
    officeSelect.innerHTML = state.office
        ? list("Oficinas").map(item => `<option value="${item.id}">${escapeHtml(item.nombre)}</option>`).join("")
        : '<option value="">Crea tu primera oficina</option>';
    officeSelect.value = state.office?.id || "";
    render();
}

function intro(title, description, extra = "") {
    document.querySelector("#page-description").textContent = description;
    return extra;
}

function render() {
    window.closeOrchestration?.();
    window.closeCapabilities?.();
    document.querySelector('.settings-tools .behavior-tabs')?.remove();
    document.getElementById('office-settings-toggle')?.remove();
    document.querySelector("#page-help").open = false;
    document.querySelector("#page-description").textContent = state.office
        ? "Accesos para conectar proveedores, elegir modelos y configurar agentes."
        : "Crea una oficina para configurar sus proveedores, modelos y agentes.";
    document.querySelectorAll("nav button").forEach(button => button.classList.toggle("selected", button.dataset.page === state.page));
    if (!state.office) {
        content.innerHTML = '<div class="empty"><h1>Tu oficina empieza aqui</h1><p>Crea una oficina para conectar proveedores y ejecutar tus modelos.</p><button data-new-office>Crear mi oficina</button></div>';
        content.querySelector("button").onclick = () => document.querySelector("#office-dialog").showModal();
        return;
    }
    const views = { overview: overviewView, providers: providersView, models: modelsView, agents: agentsView, behavior: behaviorView, run: runView, history: historyView, orchestration: orchestrationView, capabilities: capabilitiesView };
    views[state.page]();
    content.querySelectorAll("[data-go]").forEach(button => button.onclick = () => navigate(button.dataset.go));
}

function navigate(page) {
    state.page = page;
    notice("");
    render();
}

function overviewView() {
    content.innerHTML = `<div class="card setup-card"><h2>Configuración inicial</h2>
        ${step("1", "Conecta un proveedor", "Registra su clave desde la oficina.", "providers")}
        ${step("2", "Elige tus modelos", "Sincroniza y completa sus capacidades.", "models")}
        ${step("3", "Configura un agente", "Define su política y autoriza modelos.", "agents")}
        </div>`;
}

function step(number, title, description, page) {
    return `<div class="step"><b>${number}</b><div><strong>${title}</strong><p>${description}</p></div><button class="secondary" data-go="${page}">Abrir</button></div>`;
}

function providersView() {
    content.innerHTML = intro("Proveedores", "Agrega una credencial para esta oficina. La clave se guarda cifrada y no se vuelve a mostrar.") +
        `<div class="grid"><form id="provider-form" class="card"><h2>Conectar proveedor</h2>
        <label>Proveedor<select name="codigo">${state.config.proveedores.map(code => `<option>${escapeHtml(code)}</option>`).join("")}</select></label>
        <label>Nombre de la credencial<input name="nombre" required placeholder="Por ejemplo, cuenta de produccion" maxlength="150"></label>
        <label>API Key<input name="apiKey" type="password" required autocomplete="new-password" spellcheck="false"></label>
        <p class="help">Se asociara solamente a ${escapeHtml(state.office.nombre)}. Puedes agregar varias credenciales del mismo proveedor.</p>
        <button type="submit">Guardar conexion</button></form><div class="card"><h2>Conexiones de esta oficina</h2>
        ${officeItems("ProveedorCredencial").filter(item => item.proveedorId).length ? officeItems("ProveedorCredencial").filter(item => item.proveedorId).map(item => `<div class="row"><div><strong>${escapeHtml(item.nombre)}</strong><p class="help">${escapeHtml(providerName(item.proveedorId))} <span class="badge">Configurada</span></p></div><button class="secondary" data-sync="${item.id}">Sincronizar modelos</button></div>`).join("") : '<p>No hay credenciales registradas. Agrega la primera usando el formulario.</p>'}
        <p class="help">Sincronizar consulta el catalogo del proveedor y permite verificar que la credencial funciona.</p></div></div>`;
    content.querySelector("#provider-form").onsubmit = event => {
        event.preventDefault();
        const form = event.currentTarget;
        const data = Object.fromEntries(new FormData(form));
        form.elements.apiKey.value = "";
        action(async () => {
            await request(route("OficinaUi") + "/proveedores", "POST", { ...data, oficinaId: state.office.id });
            data.apiKey = "";
            await load();
            notice("Credencial guardada. Ya puedes sincronizar los modelos de este proveedor.");
        });
    };
    content.querySelectorAll("[data-sync]").forEach(button => button.onclick = () => action(async () => {
        button.textContent = "Sincronizando...";
        try {
            const count = await request(route("Router") + "/sincronizar", "POST", { oficinaId: state.office.id, credencialId: button.dataset.sync });
            await load();
            notice(`Sincronizacion completa: ${count} modelos recibidos. Configura los que quieras utilizar en Modelos.`);
        } finally {
            button.textContent = "Sincronizar modelos";
        }
    }));
}

function modelsView() {
    const models = officeModels();
    if (!models.length) {
        content.innerHTML = intro("Modelos de tu oficina", "El catalogo se obtiene desde tus proveedores conectados.") + '<div class="empty"><h2>El catalogo todavia esta vacio</h2><p>Conecta una credencial y sincroniza sus modelos.</p><button data-go="providers">Ir a proveedores</button></div>';
        return;
    }
    const model = models.find(item => item.id === state.selectedModel) || models[0];
    state.selectedModel = model.id;
    const capabilities = [
        { codigo: "TEXTO", nombre: "Texto", descripcion: "Entrada y salida de texto verificadas por el operador" },
        { codigo: "LLAMADAS_FUNCIONES", nombre: "Llamadas nativas a funciones", descripcion: "El modelo admite el contrato nativo de funciones de su proveedor" },
        { codigo: "OBJETO_JSON", nombre: "Salida JSON", descripcion: "El modelo admite salida JSON mediante su proveedor" }
    ];
    const runtime = model.configuracionRuntime || {};
    const runtimeNumber = (name, label, minimum, integer = false) =>
        `<label>${label}<input name="${name}" type="number" min="${minimum}" step="${integer ? "1" : "any"}" value="${runtime[name] ?? ""}"></label>`;
    const supports = code => {
        const capability = list("Capacidad").find(item => item.codigo === code);
        return list("ModeloCapacidad").some(item => item.modeloId === model.id && item.capacidadId === capability?.id);
    };
    content.innerHTML = intro("Modelos", "Completa solamente los datos que hayas verificado. Los campos vacios permanecen como desconocidos. El catalogo es compartido; cada agente autoriza sus propios modelos.") +
        `<div class="card"><label>Modelo<select id="model-select">${models.map(item => `<option value="${item.id}" ${item.id === model.id ? "selected" : ""}>${escapeHtml(providerName(item.proveedorId))} / ${escapeHtml(item.nombre)}</option>`).join("")}</select></label><p class="help">Identificador: ${escapeHtml(model.identificador)}</p></div>
        <form id="model-form" class="card"><h2>Capacidades y criterios de seleccion</h2><div class="checks">${capabilities.map(capability => `<label><input type="checkbox" name="${capability.codigo}" ${supports(capability.codigo) ? "checked" : ""}> ${escapeHtml(capability.nombre)}</label>`).join("")}</div><p class="help">Activa solamente capacidades verificadas para este modelo. Las funciones nativas proponen decisiones; el motor sigue validando permisos y contratos.</p>
        <div class="grid"><label>Calidad estimada<input name="calidadEstimada" type="number" min="0" step="any" value="${model.calidadEstimada ?? ""}"></label><label>Moneda<input name="moneda" placeholder="USD" value="${escapeHtml(model.moneda || "")}"></label>
        <label>Costo de entrada<input name="costoEntrada" type="number" min="0" step="any" value="${model.costoEntrada ?? ""}"></label><label>Costo de salida<input name="costoSalida" type="number" min="0" step="any" value="${model.costoSalida ?? ""}"></label>
        <label>Tokens por unidad de precio<input name="unidadPrecioTokens" type="number" min="1" step="1" placeholder="Por ejemplo, 1000000" value="${model.unidadPrecioTokens ?? ""}"></label><label>Ventana de contexto (tokens)<input name="ventanaContexto" type="number" min="1" step="1" value="${model.ventanaContexto ?? ""}"></label><label>Maximo de tokens de salida<input name="maxTokensSalida" type="number" min="1" step="1" value="${model.maxTokensSalida ?? ""}"></label></div>
        <fieldset><legend>Tokenizacion y tarifas de cache</legend>
        <label><input id="runtime-enabled" type="checkbox" name="runtimeEnabled" ${model.configuracionRuntime ? "checked" : ""}> Configurar este modelo desde la interfaz</label>
        <p class="help">Sin configurar se conserva la compatibilidad con la configuracion tecnica existente. Al activar estos campos, sustituyen esa configuracion para los intentos nuevos. Los consumos anteriores conservan sus tarifas.</p>
        <fieldset id="runtime-fields" ${model.configuracionRuntime ? "" : "disabled"}>
        <div class="grid">
        <label>Codificacion<select name="codificacion"><option value="">Seleccionar</option>${["o200k_base", "cl100k_base"].map(code => `<option value="${code}" ${runtime.codificacion === code ? "selected" : ""}>${code}</option>`).join("")}</select></label>
        ${runtimeNumber("factorEstimacionEntrada", "Factor de estimacion de entrada", 1)}
        ${runtimeNumber("tokensAdicionalesEntrada", "Tokens adicionales del formato del proveedor", 0, true)}
        ${runtimeNumber("multiplicadorCacheLectura", "Multiplicador de precio para lectura de cache", 0)}
        ${runtimeNumber("multiplicadorCacheEscritura", "Multiplicador de precio para escritura de cache", 0)}
        ${runtimeNumber("maxEntradaTarifa", "Maximo de tokens de entrada cubiertos por esta tarifa", 1, true)}
        <label>Fuente o referencia de la tarifa<input name="referenciaTarifa" value="${escapeHtml(runtime.referenciaTarifa || "")}"></label>
        </div>
        <p class="help">El conteo local es estimado. El factor minimo es 1 y el margen puede ser 0. Los multiplicadores se aplican al precio base de entrada; vacio significa desconocido, 0 significa gratuito. La liquidacion usa el consumo informado por el proveedor.</p>
        </fieldset></fieldset>
        <p class="help">CALIDAD necesita una evaluacion. ECONOMIA y EQUILIBRADO necesitan tarifas, moneda y unidad. PRIORIDAD no usa precios para elegir el modelo, pero las solicitudes con presupuesto requieren tarifas y ventana de contexto.</p><button type="submit">Guardar modelo</button></form>`;
    content.querySelector("#model-select").onchange = event => { state.selectedModel = event.target.value; render(); };
    content.querySelector("#runtime-enabled").onchange = event => {
        content.querySelector("#runtime-fields").disabled = !event.target.checked;
    };
    content.querySelector("#model-form").onsubmit = event => {
        event.preventDefault();
        const fields = Object.fromEntries(new FormData(event.currentTarget));
        action(async () => {
            const { id, activo, ...body } = model;
            let configuracionRuntime = null;
            if (fields.runtimeEnabled) {
                if (!fields.codificacion || fields.factorEstimacionEntrada === "" || fields.tokensAdicionalesEntrada === "") {
                    throw new Error("Selecciona la codificacion e indica el factor y los tokens adicionales.");
                }
                configuracionRuntime = {
                    codificacion: fields.codificacion,
                    factorEstimacionEntrada: Number(fields.factorEstimacionEntrada),
                    tokensAdicionalesEntrada: Number(fields.tokensAdicionalesEntrada),
                    multiplicadorCacheLectura: numberOrNull(fields.multiplicadorCacheLectura),
                    multiplicadorCacheEscritura: numberOrNull(fields.multiplicadorCacheEscritura),
                    maxEntradaTarifa: numberOrNull(fields.maxEntradaTarifa),
                    referenciaTarifa: fields.referenciaTarifa?.trim() || null
                };
            }
            const values = { ...body, configuracionRuntime, ventanaContexto: numberOrNull(fields.ventanaContexto), calidadEstimada: numberOrNull(fields.calidadEstimada), moneda: fields.moneda || null, costoEntrada: numberOrNull(fields.costoEntrada), costoSalida: numberOrNull(fields.costoSalida), unidadPrecioTokens: numberOrNull(fields.unidadPrecioTokens), maxTokensSalida: numberOrNull(fields.maxTokensSalida) };
            await request(route("Modelo") + "/" + id, "PUT", values);
            const saved = await request(route("Modelo") + "/" + id);
            const verifiedFields = ["calidadEstimada", "moneda", "costoEntrada", "costoSalida", "unidadPrecioTokens", "ventanaContexto", "maxTokensSalida"];
            const runtimeMismatch = configuracionRuntime
                ? Object.keys(configuracionRuntime).some(key => saved.configuracionRuntime?.[key] !== configuracionRuntime[key])
                : saved.configuracionRuntime !== null;
            if (runtimeMismatch || verifiedFields.some(key => saved[key] !== values[key])) {
                throw new Error("Los datos leidos del servidor no coinciden con los enviados. Actualiza el modelo antes de continuar.");
            }
            for (const definition of capabilities) {
                const enabled = Boolean(fields[definition.codigo]);
                const existing = list("Capacidad").find(item => item.codigo === definition.codigo);
                if (enabled && !supports(definition.codigo)) {
                    const capability = existing || await request(route("Capacidad"), "POST", definition);
                    await request(route("ModeloCapacidad"), "POST", {
                        modeloId: id,
                        capacidadId: capability.id,
                        origenDato: "MANUAL",
                        fechaVerificacion: new Date().toISOString()
                    });
                } else if (!enabled && supports(definition.codigo)) {
                    await request(route("ModeloCapacidad") + "/" + id + "/" + existing.id, "DELETE");
                }
            }
            await load();
            notice("Modelo guardado y verificado en el servidor.");
        });
    };
}

function agentsView() {
    const agents = officeItems("Agente");
    const agent = agents.find(item => item.id === state.selectedAgent);
    const policy = list("PoliticaEnrutamiento").find(item => item.id === (agent?.politicaEnrutamientoId || state.office.politicaEnrutamientoId));
    const assignments = list("AgenteModelo").filter(item => item.agenteId === agent?.id);
    content.innerHTML = intro("Agentes", "Configura instrucciones, modelos, permisos y supervisi?n para el trabajo de tu oficina.") +
        `<div class="agent-picker"><label>Agente<select id="agent-select"><option value="">Crear un nuevo agente</option>${agents.map(item => `<option value="${item.id}" ${item.id === agent?.id ? "selected" : ""}>${escapeHtml(item.nombre)}</option>`).join("")}</select></label></div>
        <form id="agent-form" class="agent-editor"><div class="agent-columns"><div class="card agent-details"><h2>Datos del agente</h2><label>Nombre<input name="nombre" required value="${escapeHtml(agent?.nombre || "")}" placeholder="Ej. Analista de proyectos"></label>
        <label>Instrucciones del agente<textarea name="instrucciones" required maxlength="12000" rows="6">${escapeHtml(agent?.instrucciones || "Responder a la solicitud del usuario.")}</textarea></label>
        <details class="agent-policy"><summary>Opciones de ejecución</summary><label>Elegir modelo por<select name="estrategia">${Object.entries({PRIORIDAD:"Prioridad", CALIDAD:"Calidad", ECONOMIA:"Menor costo", EQUILIBRADO:"Equilibrio"}).map(([value, label]) => `<option value="${value}" ${value === policy?.estrategia ? "selected" : ""}>${label}</option>`).join("")}</select></label>
        <label>Intentos máximos<input name="intentos" required type="number" min="1" step="1" value="${policy?.intentosMaximos || 1}"></label>
        <label class="agent-check"><input name="fallback" type="checkbox" ${policy?.permitirFallback ? "checked" : ""}> Usar otro modelo si el intento puede repetirse</label></details></div>
        <div class="card agent-models"><div class="agent-models-heading"><h2>Modelos autorizados</h2><span id="agent-model-count" class="agent-count"></span></div><label class="agent-search">Buscar modelo<input id="agent-model-search" type="search" placeholder="Buscar por nombre…" autocomplete="off"></label><div class="agent-model-list">
        ${officeModels().length ? officeModels().map(model => {
            const assigned = assignments.find(item => item.modeloId === model.id);
            return `<div class="agent-model-row" data-model-name="${escapeHtml(model.nombre.toLocaleLowerCase())}"><label class="agent-check"><input type="checkbox" name="modelos" value="${model.id}" ${assigned ? "checked disabled" : ""}><span>${escapeHtml(model.nombre)}${assigned ? '<small>Ya autorizado</small>' : ''}</span></label><label class="agent-priority">Prioridad<input aria-label="Prioridad de ${escapeHtml(model.nombre)}" name="prioridad-${model.id}" type="number" min="0" step="1" value="${assigned?.prioridad ?? 1}"></label></div>`;
        }).join("") : '<p class="agent-empty">No hay modelos disponibles. Conecta un proveedor y sincroniza sus modelos.</p>'}<p id="agent-no-results" class="agent-empty" hidden>No se encontraron modelos.</p></div></div></div><div class="agent-save-bar"><button type="submit" class="primary-action"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="M19 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h12l4 4v12a2 2 0 0 1-2 2Z"/><path d="M7 3v6h10V3M7 21v-8h10v8"/></svg>Guardar agente</button></div></form>`;
    const updateModelCount = () => {
        const count = content.querySelectorAll('input[name="modelos"]:checked').length;
        content.querySelector("#agent-model-count").textContent = `${count} seleccionado${count === 1 ? "" : "s"}`;
    };
    updateModelCount();
    content.querySelectorAll('input[name="modelos"]').forEach(input => input.addEventListener("change", updateModelCount));
    content.querySelector("#agent-model-search").oninput = event => {
        const query = event.target.value.trim().toLocaleLowerCase();
        const rows = [...content.querySelectorAll(".agent-model-row")];
        rows.forEach(row => { row.hidden = !row.dataset.modelName.includes(query); });
        content.querySelector("#agent-no-results").hidden = !rows.length || rows.some(row => !row.hidden);
    };
    content.querySelector("#agent-select").onchange = event => { state.selectedAgent = event.target.value; render(); };
    if (agent) {
        const permissions=document.createElement('details');permissions.className='agent-policy';
        content.querySelector('.agent-details').append(permissions);
        window.openAgentPermissions({host:permissions,officeId:state.office.id,agentId:agent.id,request,notice});
        configureSupervision(content.querySelector(".agent-details"), agent, agents);
        const memory = document.createElement("details");
        memory.innerHTML='<summary>Memoria guardada para este agente</summary><textarea maxlength="6000" rows="5" aria-label="Memoria del agente" disabled></textarea><button type="button" class="secondary" disabled>Guardar memoria</button>';
        content.querySelector('.agent-details').append(memory);
        const endpoint='/api/chat/'+state.office.id+'/'+agent.id;
        request(endpoint).then(data=>{if(!memory.isConnected)return;memory.querySelector('textarea').value=data.memory;memory.querySelectorAll('textarea,button').forEach(e=>e.disabled=false);}).catch(error=>notice(error.message,true));
        memory.querySelector('button').onclick=()=>action(async()=>{await request(endpoint+'/memoria','PUT',{texto:memory.querySelector('textarea').value});notice('Memoria guardada.');});
        const remove = document.createElement("button");
        remove.type = "button";
        remove.id = "delete-agent";
        remove.className = "agent-delete";
        remove.innerHTML = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7m4-7v7"/></svg>Eliminar agente';
        content.querySelector(".agent-save-bar").prepend(remove);
        remove.onclick = async () => {
            remove.disabled = true;
            try {
                const answer = await Swal.fire({
                    icon: "warning", titleText: "¿Eliminar agente?",
                    text: `Se eliminará «${agent.nombre}» de los agentes disponibles. Sus registros anteriores se conservarán.`,
                    showCancelButton: true, confirmButtonText: "Eliminar", cancelButtonText: "Cancelar",
                    confirmButtonColor: "#b42332", focusCancel: true,
                    customClass: { popup: "office-alert" }, heightAuto: false
                });
                if (!answer.isConfirmed) return;
                await action(async () => {
                    await request(route("Agente") + "/" + agent.id, "DELETE");
                    state.data.Agente = list("Agente").filter(item => item.id !== agent.id);
                    state.selectedAgent = "";
                    render();
                    notice("Agente eliminado.");
                });
            } finally { remove.disabled = false; }
        };
    }
    content.querySelector("#agent-form").onsubmit = event => {
        event.preventDefault();
        const fields = new FormData(event.currentTarget);
        const chosen = [...new Set([...assignments.map(item => item.modeloId), ...fields.getAll("modelos")])];
        action(async () => {
            if (!chosen.length) throw new Error("Selecciona al menos un modelo para este agente.");
            const newPolicy = await request(route("PoliticaEnrutamiento"), "POST", { nombre: fields.get("nombre") + " / " + fields.get("estrategia"), descripcion: "Configurada desde la oficina", estrategia: fields.get("estrategia"), permitirFallback: fields.has("fallback"), intentosMaximos: Number(fields.get("intentos")) });
            const body = { oficinaId: state.office.id, politicaEnrutamientoId: newPolicy.id, usuarioId: agent?.usuarioId || null, nombre: fields.get("nombre"), descripcion: agent?.descripcion || null, tipo: agent?.tipo || "ASISTENTE", instrucciones: fields.get("instrucciones") };
            const saved = await request(route("Agente") + (agent ? "/" + agent.id : ""), agent ? "PUT" : "POST", body);
            state.selectedAgent = saved.id;
            for (const modelId of chosen) {
                const previous = assignments.find(item => item.modeloId === modelId);
                await request(route("AgenteModelo") + (previous ? `/${saved.id}/${modelId}` : ""), previous ? "PUT" : "POST", { agenteId: saved.id, modeloId: modelId, predeterminado: previous?.predeterminado || false, prioridad: Number(fields.get("prioridad-" + modelId) ?? previous?.prioridad ?? 1) });
            }
            await load();
            notice("Agente y modelos guardados. Ya puedes ejecutar una solicitud.");
        });
    };
}

function configureSupervision(host, agent, agents) {
    const officeId = state.office.id;
    const section = document.createElement("details");
    section.className = "agent-policy";
    section.innerHTML = '<summary>Supervisi?n</summary><label>Supervisor<select disabled><option value="">Sin supervisor</option></select></label><small>La supervisi?n no concede permisos. El supervisor puede revisar entregables cuando la pol?tica y sus permisos lo permiten.</small><button type="button" class="secondary" disabled>Guardar supervisi?n</button>';
    host.append(section);
    const select = section.querySelector("select");
    const save = section.querySelector("button");
    for (const available of agents.filter(item => item.id !== agent.id)) {
        const option = document.createElement("option");
        option.value = available.id;
        option.textContent = available.nombre;
        select.append(option);
    }
    let version;
    const endpoint = route("JerarquiaAgentes") + "/" + officeId;
    request(endpoint).then(relations => {
        if (!section.isConnected) return;
        const current = relations.find(item => item.agenteId === agent.id && item.vigenteHasta == null);
        select.value = current?.supervisorId || "";
        version = current?.version ?? 0;
        select.disabled = false;
        save.disabled = false;
    }).catch(error => notice(error.message, true));
    save.onclick = async () => {
        save.disabled = true;
        try {
            const relation = await request(endpoint + "/" + agent.id, "PUT", {
                supervisorId: select.value || null,
                version
            });
            version = relation.version;
            notice("Supervisi?n guardada.");
        } catch (error) {
            notice(error.message, true);
        } finally {
            save.disabled = false;
        }
    };
}

function runView() {
    intro("Chat", "Cada conversacion conserva su historial. El contexto incluye instrucciones del agente, tu memoria guardada, un resumen de mensajes antiguos y los mensajes recientes. El resumen puede perder detalles: puedes revisar el historial completo. Enviar y resumir consumen tokens. Las actividades de la oficina se controlan desde Personajes.");
    window.openAgentChat({host:content,officeId:state.office.id,agents:officeItems("Agente"),selectedAgent:state.selectedAgent,request,notice,onAgent:id=>state.selectedAgent=id,configure:()=>navigate("agents"),models:()=>navigate("models"),isCurrent:()=>state.page==="run"});
}

function resultHtml(result) {
    return `<p><span class="badge ${result.exito ? "" : "warn"}">${result.exito ? "Completada" : "No completada"}</span> ${result.intentos} intento(s)</p><pre class="response">${escapeHtml(result.texto || result.errorCodigo || "Sin respuesta de texto")}</pre><p class="help">Modelo: ${escapeHtml(list("Modelo").find(item => item.id === result.modeloId)?.nombre || result.modeloId)}<br>Llamada: ${escapeHtml(result.llamadaId)}</p>`;
}

function historyView() {
    const calls = officeItems("LlamadaModelo").slice().sort((a,b) => b.fechaHoraInicio.localeCompare(a.fechaHoraInicio));
    content.innerHTML = intro("Historial de solicitudes", "Consulta los modelos utilizados, el estado y el consumo informado por el proveedor. Desconocido significa que no hubo informacion suficiente para calcularlo.") +
        (calls.length ? `<div class="card table-wrap"><table><thead><tr><th>Fecha / modelo</th><th>Estado</th><th>Intento</th><th>Entrada</th><th>Salida</th><th>Costo</th></tr></thead><tbody>${calls.map(item => `<tr><td>${dateText(item.fechaHoraInicio)}<small>${escapeHtml(list("Modelo").find(model => model.id === item.modeloId)?.nombre || item.modeloId)}</small></td><td><span class="badge ${item.estado === "COMPLETADA" ? "" : "warn"}">${escapeHtml(item.estado)}</span><small>${escapeHtml(item.errorCodigo || "")}</small></td><td>${item.numeroIntento}</td><td>${item.tokensEntrada ?? "Desconocido"}</td><td>${item.tokensSalida ?? "Desconocido"}</td><td class="money">${escapeHtml(moneyText(item))}</td></tr>`).join("")}</tbody></table></div>` : '<div class="empty">Aun no hay intentos registrados en esta oficina.</div>');
}

function bindShell() {
    const help = document.querySelector("#page-help");
    document.addEventListener("pointerdown", event => { if (!help.contains(event.target)) help.open = false; });
    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && help.open) { help.open = false; help.querySelector("summary").focus(); }
    });
    document.querySelectorAll("nav button").forEach(button => button.onclick = () => navigate(button.dataset.page));
    document.querySelector("#new-office").onclick = () => document.querySelector("#office-dialog").showModal();
    document.querySelector("#close-office").onclick = () => document.querySelector("#office-dialog").close();
    document.querySelector("#refresh").onclick = () => action(async () => {
        state.config ??= await request("/api/oficina-ui/configuracion");
        await load();
    });
    officeSelect.onchange = () => {
        state.office = list("Oficinas").find(item => item.id === officeSelect.value) || null;
        localStorage.setItem("nagaira.office", state.office?.id || "");
        state.selectedAgent = "";
        state.selectedModel = "";
        state.result = null;
        notice("");
        render();
    };
    document.querySelector("#office-form").onsubmit = event => {
        event.preventDefault();
        const data = Object.fromEntries(new FormData(event.currentTarget));
        action(async () => {
            state.office = await request(route("Oficinas"), "POST", { nombre: data.nombre, descripcion: data.descripcion || null });
            document.querySelector("#office-dialog").close();
            document.querySelector("#office-form").reset();
            await load();
            notice("Oficina creada. Conecta tu primer proveedor.");
        });
    };
}

async function start() {
    const params = new URLSearchParams(location.search);
    
    if (params.get("page") === "orchestration") state.page = "orchestration";
    bindShell();
    try {
        state.config = await request("/api/oficina-ui/configuracion");
        await load();
    } catch (error) {
        content.innerHTML = '<div class="empty"><h2>No pudimos cargar tu oficina</h2><p>Comprueba la conexion de la API a nagaira_office y que V003 y V004 esten aplicadas. Despues presiona Actualizar.</p></div>';
        notice(error.message, true);
    }
}

start();

function behaviorView() { const officeId=state.office.id; intro('Comportamiento','En Actividades elige No hacer, Poco, Normal o Mucho. Son preferencias al elegir la siguiente actividad, no horarios. En Se aplica a puedes ver los personajes afectados. Para uno distinto, crea una copia y asígnala en Personajes. Opciones avanzadas permite elegir por orden; en ese modo Poco, Normal y Mucho no se usan.'); window.openBehavior({officeId,host:content,request,notice,isCurrent:()=>state.page==='behavior'&&state.office?.id===officeId}); }

function orchestrationView(){const officeId=state.office.id;intro('Orquestacion','Define el coordinador, presupuesto, limites y revision de resultados. Los permisos se configuran en Agentes. Las solicitudes se gestionan desde la oficina.');window.openOrchestration({host:content,officeId,request,notice,budgetUrl:route("Presupuestos")+"/"+officeId,isCurrent:()=>state.page==='orchestration'&&state.office?.id===officeId});}

function capabilitiesView() {
    const officeId = state.office.id;
    intro("Herramientas y accesos", "Administra conexiones, recursos, entornos, credenciales y permisos. Solo administradores.");
    window.openCapabilities({host:content, officeId, routes:state.config.rutas, request, notice,
        isCurrent:()=>state.page==="capabilities" && state.office?.id===officeId});
}
