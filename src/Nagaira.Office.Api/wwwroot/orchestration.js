"use strict";
(() => {
  let generation = 0;
  const esc = (x) => String(x ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
  const states = { ACTIVA: "En curso", EN_CURSO: "En curso", PENDIENTE: "Pendiente", PAUSADA: "Pausada", PAUSA_SOLICITADA: "Pausando", BLOQUEADA: "Bloqueada", INCIERTA: "Resultado sin confirmar", LISTA: "Autorizada, pendiente de ejecutar", DENEGADA: "Denegada", PENDIENTE_APROBACION: "Requiere aprobacion", ESPERANDO_APROBACION: "Esperando autorizacion", FALLIDA: "Fallida", COMPLETADA: "Ejecucion terminada", EN_REVISION: "En revision", ACEPTADA: "Aceptada", CANCELADA: "Cancelada", REQUIERE_CAMBIOS: "Requiere cambios" };
function readJson(value) { try { return typeof value === "string" ? JSON.parse(value) : value; } catch { return null; } }
function number(value) {return value == null ? "Desconocido" : Number(value).toLocaleString("es-ES", { maximumFractionDigits: 9 });}
function prose(value) {return esc(value).split(/\n\s*\n/).map(p => "<p>" + p.replace(/\*\*([^*]+)\*\*/g, "<strong>$1</strong>").replace(/`([^`]+)`/g, "<code>$1</code>").replace(/\n/g, "<br>") + "</p>").join("");}
function resultsMarkup(data) {
 const messages=new Map((data.mensajes||[]).map(m=>[m.id,m]));
 const deliveries=(data.artefactos||[]).filter(a=>a.ubicacion?.startsWith("mensaje:")).map(a=>{
  const m=messages.get(a.ubicacion.slice(8)), decision=readJson(m?.contenido);
  if(decision?.accion!=="entregar" || typeof decision.texto!=="string")return null;
  const approval=(data.aprobaciones||[]).find(p=>p.artefactoId===a.id);
  const contract = (data.contratosFinalizacion || []).find(item => item.id === a.contratoFinalizacionId);
  return {a,m,contract,text:decision.texto,state:approval?.estado==="APROBADA"?"Aceptado":approval?.estado==="RECHAZADA"?"Requiere cambios":"Pendiente de aceptación"};
 }).filter(Boolean).sort((a,b)=>Number(!!a.a.tareaId)-Number(!!b.a.tareaId)||new Date(b.m.fechaEnvio)-new Date(a.m.fechaEnvio));
 if(!deliveries.length)return "";
 const card=d=>`<article class="work-delivery"><p class="work-delivery-status">${esc(d.state)} · ${esc(d.a.tareaId?"Entregable de tarea":"Resultado final")}</p><div class="work-delivery-text">${prose(d.text)}</div>${d.contract ? `<details><summary>Criterios de esta entrega ? revisi?n ${esc(d.a.revisionEntregable)}</summary>${prose(d.contract.criterios)}<p>Evidencias registradas: ${esc((readJson(d.a.evidencias) || []).length)}</p></details>` : ""}</article>`;
 return `<section aria-label="Resultado de la solicitud"><h4>Resultado</h4>${card(deliveries[0])}${deliveries.length>1?`<details><summary>Otros entregables (${deliveries.length-1})</summary>${deliveries.slice(1).map(card).join("")}</details>`:""}</section>`;
}
function progressMarkup(data) {
  const waits = data.esperas || [];
  const tasks = new Map((data.tareas || []).map(item => [item.id, item]));
  const sessions = data.sesiones || [];
  const activations = data.activaciones || [];
  const decisions = data.decisiones || [];
  const hierarchy = (data.tareas || []).filter(item => item.tareaPadreId);
  if (!waits.length && !sessions.length && !activations.length && !decisions.length && !hierarchy.length) return "";
  const pendingDecisions = decisions.filter(item => item.estado === "PENDIENTE");
  return `<section aria-label="Coordinaci?n del trabajo">
    ${waits.length ? `<p>${[...new Set(waits.map(item => item.motivo))].map(esc).join("<br>")}</p>` : ""}
    ${pendingDecisions.length ? `<p>Decisiones guardadas pendientes de confirmar: ${pendingDecisions.length}</p>` : ""}
    <details><summary>Coordinaci?n y continuidad</summary>
      ${hierarchy.length ? `<ul>${hierarchy.map(item => `<li>${esc(tasks.get(item.tareaPadreId)?.nombre)} ? ${esc(item.nombre)}</li>`).join("")}</ul>` : ""}
      <p>Activaciones registradas: ${activations.length}. Decisiones confirmadas: ${decisions.filter(item => item.estado === "CONFIRMADA").length}.</p>
      <ul>${sessions.map(item => `<li>Sesi?n ${esc(item.id)} ? ${esc(item.estado === "ACTIVA" ? "Activa" : "Cerrada")} ? ${item.secuenciaCheckpoint ? "Progreso guardado" : "Sin checkpoint confirmado"}${item.motivoCierre ? " ? " + esc(item.motivoCierre) : ""}</li>`).join("")}</ul>
    </details>
  </section>`;
}
function traceMarkup(data) {
  const inputs = data.entradas || [];
  const modelInputs = (data.artefactos || []).filter(item => item.nombre?.startsWith("entrada-modelo:"));
  const events = data.eventos || [];
  const tasks = new Map((data.tareas || []).map(task => [task.id, task]));
  const dependencies = data.dependencias || [];
  return `<details><summary>Contexto y trazabilidad</summary>
    ${inputs.map(input => `<details><summary>${esc(input.claveOperacion)}</summary>
      <p>Ejecucion: ${esc(input.ejecucionId)}</p>
      <pre>${esc(JSON.stringify(readJson(input.contenido) || input.contenido, null, 2))}</pre>
    </details>`).join("")}
    ${modelInputs.map(item => `<details><summary>Peticion ${esc(item.nombre)}</summary>
      <pre>${esc(JSON.stringify(readJson(item.ubicacion?.slice(5)), null, 2))}</pre>
    </details>`).join("")}
    ${dependencies.length ? `<h5>Dependencias del plan</h5><ul>${dependencies.map(item =>
      `<li>${esc(tasks.get(item.tareaId)?.nombre || item.tareaId)} espera a
        ${esc(tasks.get(item.tareaPredecesoraId)?.nombre || item.tareaPredecesoraId)}</li>`).join("")}</ul>` : ""}
    ${events.map(event => `<details><summary>${esc(event.tipo)} ? ${esc(new Date(event.fechaEvento).toLocaleString())}</summary>
      <p>Ejecucion: ${esc(event.ejecucionId)}</p><pre>${esc(event.detalle)}</pre>
    </details>`).join("")}
  </details>`;
}
function tariffHistoryMarkup(data) {
  const calls = data.llamadasModelo || [];
  const inputs = new Map((data.artefactos || [])
    .filter(item => item.nombre?.startsWith("entrada-modelo:"))
    .map(item => [item.nombre.slice("entrada-modelo:".length), readJson(item.ubicacion?.slice(5))]));
  const receipts = new Map((data.eventos || [])
    .filter(item => item.tipo === "CONSUMO_MODELO")
    .map(item => readJson(item.detalle))
    .filter(Boolean)
    .map(item => [item.llamadaId, item.detalle]));
  return `<details><summary>Tarifas y consumo historico por intento</summary>
    <p>Estos valores corresponden al momento de cada llamada. Editar el modelo no modifica las liquidaciones anteriores.</p>
    ${calls.map(call => {
      const input = inputs.get(call.id);
      const receipt = receipts.get(call.id);
      const tariff = input?.tarifa || receipt;
      const runtime = input?.configuracionRuntime || receipt?.configuracionRuntime;
      return `<details><summary>${esc(call.modelo)} - intento ${esc(call.numeroIntento)} - ${esc(call.id)}</summary>
        ${tariff ? `<dl>
          <dt>Precio base de entrada</dt><dd>${number(tariff.PrecioEntrada)}</dd>
          <dt>Precio de salida</dt><dd>${number(tariff.PrecioSalida)}</dd>
          <dt>Unidad de precio</dt><dd>${number(tariff.UnidadPrecioTokens)} tokens / ${esc(tariff.Moneda)}</dd>
          <dt>Multiplicador de lectura de cache</dt><dd>${number(tariff.MultiplicadorCacheLectura)}</dd>
          <dt>Multiplicador de escritura de cache</dt><dd>${number(tariff.MultiplicadorCacheEscritura)}</dd>
          <dt>Tokens leidos de cache</dt><dd>${number(receipt?.TokensCacheLectura)}</dd>
          <dt>Tokens escritos en cache</dt><dd>${number(receipt?.TokensCacheEscritura)}</dd>
          <dt>Maximo de entrada cubierto por la tarifa</dt><dd>${number(tariff.MaxEntradaTarifa)}</dd>
          <dt>Factor de estimacion</dt><dd>${number(runtime?.FactorEstimacionEntrada)}</dd>
          <dt>Margen de entrada</dt><dd>${number(runtime?.TokensAdicionalesEntrada)} tokens</dd>
          <dt>Referencia tarifaria</dt><dd>${esc(runtime?.ReferenciaTarifa || "Sin referencia registrada")}</dd>
          <dt>Origen de configuracion</dt><dd>${esc(input?.origenConfiguracion || receipt?.origenConfiguracion || "Registro historico")}</dd>
          <dt>Codificacion estimada</dt><dd>${esc(input?.medicion?.Codificacion || "No registrada")}</dd>
        </dl>` : "<p>Esta llamada historica no tiene una instantanea tarifaria disponible.</p>"}
        ${receipt?.motivoCostoDesconocido ? `<p>${esc(receipt.motivoCostoDesconocido)}</p>` : ""}
        ${receipt?.huellaTarifa ? `<p>Huella de tarifa: <code>${esc(receipt.huellaTarifa)}</code></p>` : ""}
      </details>`;
    }).join("")}
  </details>`;
}
function consumptionMarkup(data) {
 const calls=data.llamadasModelo||[];
 if(!calls.length)return "";
 const knownTokens=calls.reduce((n,c)=>n+(c.tokensEntrada??0)+(c.tokensSalida??0),0);
 const unknownTokens=calls.some(c=>c.tokensEntrada==null||c.tokensSalida==null);
 const open=calls.filter(c=>c.estadoReserva!=="LIQUIDADA"||c.costoTotal==null);
 const currencies=[...new Set(calls.filter(c=>c.costoTotal!=null&&c.estadoReserva==="LIQUIDADA").map(c=>c.moneda||"Moneda no informada"))];
 const costs=currencies.map(currency=>number(calls.filter(c=>(c.moneda||"Moneda no informada")===currency&&c.estadoReserva==="LIQUIDADA").reduce((n,c)=>n+(c.costoTotal??0),0))+" "+currency);
 return `<section class="work-consumption" aria-label="Consumo de modelos"><h4>Consumo de modelos</h4><dl class="work-metrics"><div><dt>Modelo</dt><dd>${esc([...new Set(calls.map(c=>c.modelo))].join(", "))}</dd></div><div><dt>Llamadas</dt><dd>${calls.length}</dd></div><div><dt>Tokens${unknownTokens?" conocidos":" totales"}</dt><dd>${number(knownTokens)}</dd></div><div><dt>Costo liquidado</dt><dd>${esc(costs.join(" + ")||"Sin liquidar")}</dd></div></dl><p>${open.length?`${open.length} llamada(s) con costo pendiente o sin confirmar. El costo liquidado es parcial.`:"Todas las llamadas están liquidadas."}${unknownTokens?" Hay consumos de tokens desconocidos.":""}</p><details><summary>Detalle de las llamadas</summary><div class="work-table"><table><thead><tr><th>Modelo / intento</th><th>Entrada</th><th>Salida</th><th>Costo</th><th>Reserva</th></tr></thead><tbody>${calls.map(c=>`<tr><td>${esc(c.modelo)}<br>Intento ${esc(c.numeroIntento)}${c.errorCodigo?`<br>${esc(c.errorCodigo)}`:""}</td><td>${number(c.tokensEntrada)}</td><td>${number(c.tokensSalida)}</td><td>${number(c.costoTotal)} ${esc(c.moneda||"")}</td><td>${esc(c.estadoReserva||"Sin informar")}</td></tr>`).join("")}</tbody></table></div></details>${tariffHistoryMarkup(data)}</section>`;
}
function toolsMarkup(data) {
 const operations=data.invocaciones||[], artifacts=new Map((data.artefactos||[]).map(a=>[a.id,a])), names=new Map((data.accionesHerramientas||[]).map(a=>[a.id,a.nombre]));
 if(!operations.length)return "";
 const outcomes={Exito:"Éxito funcional",FalloRecuperable:"Fallo recuperable",FalloDefinitivo:"Fallo definitivo",Incierto:"Resultado incierto"};
 return `<section aria-label="Herramientas utilizadas"><h4>Herramientas (${operations.length})</h4>${operations.map(i=>{
  const outcome=readJson(i.efectosExternos), stored=artifacts.get(i.parametrosArtefactoId)?.ubicacion;
  const input=stored?.startsWith("json:")?readJson(stored.slice(5)):null;
  const parameters=readJson(input?.Parametros??input?.parametros);
  const result=artifacts.get(i.resultadoArtefactoId)?.ubicacion;
  const output=result?.startsWith("json:")?readJson(result.slice(5)):result;
  return `<details class="work-operation"><summary>${esc(names.get(i.accionHerramientaId)||"Operación")} · ${esc(outcomes[outcome?.resultado]||states[i.estado]||i.estado)}</summary><p>Estado técnico: ${esc(states[i.estado]||i.estado)} · Costo confirmado: ${number(i.costoConfirmado)} ${esc(i.moneda||"")}</p>${parameters?`<h5>Parámetros efectivos</h5><pre>${esc(JSON.stringify(parameters,null,2))}</pre>`:""}${outcome?.motivo||i.errorCodigo?`<p class="work-operation-error">${esc(outcome?.motivo||i.errorCodigo)}</p>`:""}${i.estado === "INCIERTA" && i.costoReservado === 0?`<button type="button" data-tool-retry="${i.id}">Solicitar reintento seguro</button>`:""}${output!=null?`<h5>Resultado recibido</h5><pre>${esc(typeof output==="string"?output:JSON.stringify(output,null,2))}</pre>`:""}</details>`;
 }).join("")}</section>`;
}
  async function showSharedBudgets(host, endpoint, workEndpoint, agents, request, notice, current) {
    const section = document.createElement("details");
    section.className = "card orchestration-setup";
    section.innerHTML = '<summary>Presupuestos compartidos</summary><p>Los l?mites se aplican conjuntamente antes de cada operaci?n. Las reservas sin liquidar conservan su exposici?n al cambiar de periodo.</p><div data-budget-list></div><form data-budget-form><label>Pol?tica<select name="politica"><option value="">Nueva pol?tica</option></select></label><label>Nombre<input name="nombre" required></label><label>Alcance<select name="alcance"><option value="OFICINA">Toda la oficina</option><option value="AGENTE">Un agente</option><option value="SOLICITUD">Una solicitud</option></select></label><label data-budget-agent hidden>Agente<select name="agenteId"><option value="">Seleccionar</option></select></label><label data-budget-request hidden>Solicitud<select name="solicitudId"><option value="">Seleccionar</option></select></label><label>L?mite<input name="limite" type="number" min="0" step="any" required></label><label>Moneda<input name="moneda" required></label><label>Desde<input name="desde" type="datetime-local" required></label><label>Hasta<input name="hasta" type="datetime-local" required></label><label><input name="activo" type="checkbox" checked> Activa</label><button type="submit" disabled>Guardar presupuesto</button></form>';
    host.querySelector(".orchestration").append(section);
    const form = section.querySelector("form");
    const button = form.querySelector("button");
    let policies = [];
    let key = crypto.randomUUID();
    let revision = 0;
    const addOption = (select, value, label) => {
      const option = document.createElement("option");
      option.value = value;
      option.textContent = label;
      select.append(option);
    };
    const localDate = value => {
      const date = new Date(value);
      return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
    };
    const scopeChanged = () => {
      const scope = form.elements.alcance.value;
      section.querySelector("[data-budget-agent]").hidden = scope !== "AGENTE";
      section.querySelector("[data-budget-request]").hidden = scope !== "SOLICITUD";
      form.elements.agenteId.required = scope === "AGENTE";
      form.elements.solicitudId.required = scope === "SOLICITUD";
    };
    form.elements.alcance.onchange = scopeChanged;
    const refresh = async () => {
      const values = await request(endpoint);
      if (!current() || !section.isConnected) return;
      policies = values.filter(item => item.vigente);
      form.elements.politica.innerHTML = '<option value="">Nueva pol?tica</option>';
      for (const policy of policies) {
        addOption(form.elements.politica, policy.clavePolitica, policy.nombre);
      }
      section.querySelector("[data-budget-list]").innerHTML = policies.map(policy =>
        `<p><strong>${esc(policy.nombre)}</strong>: ${number(policy.limite)} ${esc(policy.moneda)} ? ${policy.activo ? "Activa" : "Inactiva"} ? ${esc(new Date(policy.desde).toLocaleString())} ? ${esc(new Date(policy.hasta).toLocaleString())}</p>`
      ).join("");
    };
    form.elements.politica.onchange = () => {
      const policy = policies.find(item => item.clavePolitica === form.elements.politica.value);
      if (!policy) {
        form.reset();
        key = crypto.randomUUID();
        revision = 0;
      } else {
        key = policy.clavePolitica;
        revision = policy.revision;
        for (const field of ["nombre", "moneda", "limite"]) {
          form.elements[field].value = policy[field];
        }
        form.elements.alcance.value = policy.agenteId ? "AGENTE" : policy.solicitudId ? "SOLICITUD" : "OFICINA";
        form.elements.agenteId.value = policy.agenteId || "";
        form.elements.solicitudId.value = policy.solicitudId || "";
        form.elements.desde.value = localDate(policy.desde);
        form.elements.hasta.value = localDate(policy.hasta);
        form.elements.activo.checked = policy.activo;
      }
      scopeChanged();
    };
    form.onsubmit = async event => {
      event.preventDefault();
      button.disabled = true;
      try {
        const fields = form.elements;
        const saved = await request(endpoint + "/" + key, "PUT", {
          revision,
          datos: {
            nombre: fields.nombre.value,
            agenteId: fields.alcance.value === "AGENTE" ? fields.agenteId.value : null,
            solicitudId: fields.alcance.value === "SOLICITUD" ? fields.solicitudId.value : null,
            limite: Number(fields.limite.value),
            moneda: fields.moneda.value,
            desde: new Date(fields.desde.value).toISOString(),
            hasta: new Date(fields.hasta.value).toISOString(),
            activo: fields.activo.checked
          }
        });
        revision = saved.revision;
        await refresh();
        form.elements.politica.value = key;
        notice("Presupuesto guardado. Se aplica a las nuevas reservas de su periodo.");
      } catch (error) {
        notice(error.message, true);
      } finally {
        button.disabled = false;
      }
    };
    try {
      for (const agent of agents) {
        addOption(form.elements.agenteId, agent.id, agent.nombre);
      }
      const requests = await request(workEndpoint + "/solicitudes");
      if (!current() || !section.isConnected) return;
      for (const item of requests.filter(item => item.solicitudId)) {
        addOption(form.elements.solicitudId, item.solicitudId, item.objetivo);
      }
      await refresh();
      button.disabled = false;
    } catch (error) {
      notice(error.message, true);
    }
  }
  window.closeOrchestration = () => generation++;
  window.openOrchestration = async ({ host, officeId, request, notice, isCurrent, budgetUrl, mode = "settings" }) => {
    const version = ++generation, current = () => version === generation && isCurrent(), url = "/api/orquestacion/" + officeId;
    let selected = mode === "work" ? new URLSearchParams(location.search).get("solicitud") : null, pending = null, lastDetail = "", refreshing = false;
    host.innerHTML = '<p role="status">Cargando configuracion...</p>';
    try {
      const config = await request(url);
      if (!current()) return;
      const p = config.politica, options = config.agentes.map((a) => `<option value="${a.id}">${esc(a.nombre)}</option>`).join("");
      const numbers = [
        ["maxDelegaciones", "Tareas por solicitud", 10, "Cuántos encargos puede crear el coordinador."],
        ["maxLlamadasPorSolicitud", "Consultas a la IA", 30, "Total de llamadas entre todos los agentes por solicitud."],
        ["maxTokensSalidaPorLlamada", "Tamaño de cada respuesta", 2048, "Máximo de tokens que puede escribir la IA en una respuesta."],
        ["maxTokensTotalesPorSolicitud", "Tokens para todo el trabajo", 1e6, "Incluye lo que los agentes leen y escriben."],
        ["presupuestoMaximoPorSolicitud", "Gasto máximo por solicitud", "", "Es un tope, no un cobro fijo."],
        ["tiempoMaximoProcesamientoSegundos", "Tiempo de procesamiento", 1800, "Segundos acumulados de ejecución; las pausas no cuentan."],
        ["maxEjecucionesConcurrentesPorSolicitud", "En paralelo por solicitud", 2, "Cuántas intervenciones pueden ejecutarse a la vez."],
        ["maxEjecucionesConcurrentesPorOficina", "En paralelo en la oficina", 4, "Tope compartido por todas las solicitudes."],
        ["maxCorreccionesPorTarea", "Intentos de correccion", 2, "Limita las correcciones de respuestas invalidas y de tareas rechazadas."]
      ];
      const runtimeLimits = [
        ["maxCiclosPorEjecucion", "Ciclos por ejecucion"],
        ["maxInvocacionesPorSolicitud", "Operaciones de herramientas por solicitud"],
        ["maxReintentosSeguros", "Reintentos seguros"],
        ["maxHerramientasConcurrentes", "Herramientas en paralelo"],
        ["maxTokensContexto", "Tokens de contexto"]
      ];
      const runtimeFields = runtimeLimits.map(([name, label]) => `<label>${label}<input type="number" name="${name}" min="${name === "maxReintentosSeguros" ? 0 : 1}" step="1" value="${esc(p?.[name] ?? "")}" placeholder="Sin configurar"></label>`).join("");
      const value = (name, fallback) => p?.activo ? p[name] ?? fallback : fallback;
      const numberField = (name) => {
        const [n, label, def, help] = numbers.find((x) => x[0] === name);
        return `<label>${label}<input type="number" name="${n}" aria-describedby="help-${n}" min="${n === "maxCorreccionesPorTarea" ? 0 : n === "presupuestoMaximoPorSolicitud" ? 0.01 : 1}" step="${n === "presupuestoMaximoPorSolicitud" ? "0.01" : "1"}" required value="${esc(value(n, def))}" ${n === "presupuestoMaximoPorSolicitud" ? 'placeholder="Ingresá un límite"' : ""}><small id="help-${n}">${help}</small></label>`;
      };
      const setupMarkup = `<details class="card orchestration-setup" ${p?.activo ? "" : "open"}><summary>Coordinador y presupuesto</summary><form id="orchestration-config">
    <div class="orchestration-basics">
     <label>¿Quién coordina?<select name="coordinadorId" required><option value="">Seleccioná un agente</option>${options}</select><small>Elige a los demás agentes según el trabajo y sus permisos.</small></label>
     <label>¿Quién acepta el resultado final?<select name="modoAceptacionSolicitud"><option value="USUARIO">Yo reviso y acepto</option><option value="AGENTE">Un agente revisor autorizado</option></select><small>Terminar una tarea no significa que ya esté aceptada.</small></label>
     ${numberField("presupuestoMaximoPorSolicitud")}
     <label>Moneda<input name="monedaPresupuesto" minlength="3" maxlength="3" pattern="[A-Z]{3}" required value="${esc(p?.activo ? p.monedaPresupuesto : "USD")}" aria-describedby="orchestration-currency-help"><small id="orchestration-currency-help">Debe coincidir con la moneda de los precios de tus modelos.</small></label>
    </div>
    ${p && !p.activo ? '<p class="orchestration-setup-note">Completá el presupuesto para activar la configuración migrada. Los límites técnicos tienen valores iniciales que podés revisar abajo.</p>' : ""}
    <details class="orchestration-advanced"><summary>Opciones avanzadas <span>Tareas, consumo y revisión</span></summary>
     <p>Estos límites controlan las herramientas y el consumo de las solicitudes nuevas.</p><div class="orchestration-limits">${runtimeFields}${numbers.filter((x) => x[0] !== "presupuestoMaximoPorSolicitud").map((x) => numberField(x[0])).join("")}
      <label>¿Quién revisa cada tarea?<select name="modoAceptacionTareas"><option value="USUARIO">Yo reviso cada entrega</option><option value="AGENTE">Un agente revisor autorizado</option></select><small>Se aplica a las entregas parciales del equipo.</small></label>
     </div>
     <label class="orchestration-check"><input type="checkbox" name="exigirRevisorDistinto" ${p?.exigirRevisorDistinto === false ? "" : "checked"}> El autor no puede aceptar su propio trabajo</label>
     <p>El consumo incluye las consultas del coordinador y los agentes. Se reserva presupuesto antes de cada llamada según el modelo.</p>
    </details>
    <div class="orchestration-save"><button type="submit">Guardar configuración</button><small>Se aplica a las solicitudes nuevas.</small></div>
   </form></details>`;
      const workMarkup = `<div class="work-toolbar"><div class="work-tabs" aria-label="Trabajo"><button type="button" class="secondary selected" data-work-tab="list" aria-pressed="true">Solicitudes y conversaciones</button><button type="button" class="secondary" data-work-tab="new" aria-pressed="false">Nueva solicitud</button><button type="button" class="secondary" data-work-tab="direct" aria-pressed="false">Mensaje a un agente</button></div><details class="inline-help"><summary aria-label="Ayuda de solicitudes" title="Ayuda">i</summary><p>Define el resultado que necesitas. El coordinador selecciona participantes y utiliza las herramientas autorizadas. Aquí puedes supervisar, pausar, cancelar, autorizar acciones y aceptar entregas. Una ejecución terminada no equivale a un trabajo aceptado.</p></details></div><section class="card work-compose" data-work-panel="new" hidden><form id="orchestration-start"><label>¿Qué necesitas resolver?<textarea name="objetivo" required maxlength="12000" rows="5" placeholder="Describe el resultado esperado y cómo comprobarlo."></textarea></label><button type="submit" ${p?.activo ? "" : "disabled"}>Enviar al coordinador</button></form></section><section class="card work-compose" data-work-panel="direct" hidden><form id="orchestration-direct"><label>Agente<select name="agenteId" required>${options}</select></label><label>Mensaje<textarea name="texto" required maxlength="12000" rows="4"></textarea></label><button type="submit" ${p?.activo ? "" : "disabled"}>Enviar mensaje</button></form></section><section class="work-board" data-work-panel="list"><div class="work-list"><input type="search" data-work-search aria-label="Buscar solicitudes" placeholder="Buscar solicitud…"><select data-work-status aria-label="Estado de solicitudes"><option value="">Todos los estados</option>${Object.entries(states).map(([key,label]) => `<option value="${key}">${label}</option>`).join("")}</select><p id="orchestration-error" role="status"></p><div id="orchestration-jobs"></div></div><div id="orchestration-detail"><p class="empty">Selecciona una solicitud para ver sus avances y acciones pendientes.</p></div></section>`;
      host.innerHTML = `<div class="orchestration ${mode === "work" ? "work-console" : ""}">${mode === "work" ? workMarkup : setupMarkup}</div>`;
      if (mode === "work" && !p?.activo) host.querySelector(".orchestration").insertAdjacentHTML("afterbegin", '<p role="status">Falta configurar el coordinador y el presupuesto en Configuraci&oacute;n &rarr; Orquestaci&oacute;n.</p>');
      if (mode !== "work") {
        if (budgetUrl) {
          await showSharedBudgets(host, budgetUrl, url, config.agentes, request, notice, current);
        }
        const form = host.querySelector("#orchestration-config");
        form.elements.coordinadorId.value = config.coordinadorId ?? "";
        form.elements.modoAceptacionTareas.value = p?.modoAceptacionTareas ?? "USUARIO";
        form.elements.modoAceptacionSolicitud.value = p?.modoAceptacionSolicitud ?? "USUARIO";
        form.addEventListener("invalid", (event) => {
          const advanced = event.target.closest(".orchestration-advanced");
          if (advanced) advanced.open = true;
        }, true);
        form.onsubmit = async (event) => {
          event.preventDefault();
          const b = form.querySelector("button");
          b.disabled = true;
          try {
            const politica = { codigo: "OFICINA-" + officeId, nombre: "Politica de la oficina", monedaPresupuesto: form.elements.monedaPresupuesto.value, modoAceptacionTareas: form.elements.modoAceptacionTareas.value, modoAceptacionSolicitud: form.elements.modoAceptacionSolicitud.value, exigirRevisorDistinto: form.elements.exigirRevisorDistinto.checked };
            runtimeLimits.forEach(([name]) => {
              const input = form.elements[name].value;
              politica[name] = input === "" ? null : Number(input);
            });
            numbers.forEach(([n]) => politica[n] = Number(form.elements[n].value));
            await request(url, "PUT", { coordinadorId: form.elements.coordinadorId.value, politica });
            if (!current()) return;
            form.closest("details").open = false;
            await notice("Configuracion guardada para solicitudes nuevas.");
          } catch (error) {
            if (current()) await notice(error.message, true);
          } finally {
            b.disabled = false;
          }
        };
        return;
      }
      function showPanel(panel) {
        host.querySelectorAll("[data-work-panel]").forEach(x => x.hidden = x.dataset.workPanel !== panel);
        host.querySelectorAll("[data-work-tab]").forEach(x => {
          x.classList.toggle("selected", x.dataset.workTab === panel);
          x.setAttribute("aria-pressed", String(x.dataset.workTab === panel));
        });
      }
      host.querySelectorAll("[data-work-tab]").forEach(x => x.onclick = () => showPanel(x.dataset.workTab));
      function filterJobs() {
        const query = host.querySelector("[data-work-search]").value.toLocaleLowerCase();
        const status = host.querySelector("[data-work-status]").value;
        host.querySelectorAll("[data-job]").forEach(x => x.hidden = !x.textContent.toLocaleLowerCase().includes(query) || !!status && x.dataset.state !== status);
      }
      host.querySelector("[data-work-search]").oninput = filterJobs;
      host.querySelector("[data-work-status]").onchange = filterJobs;
      for (const [selector, path] of [["#orchestration-start", "solicitudes"], ["#orchestration-direct", "conversaciones"]]) {
        const f = host.querySelector(selector);
        f.onsubmit = async (event) => {
          event.preventDefault();
          const b = f.querySelector("button");
          b.disabled = true;
          const body = Object.fromEntries(new FormData(f)), key = JSON.stringify({ path, body });
          if (!pending || pending.key !== key) pending = { key, body: { id: crypto.randomUUID(), ...body } };
          try {
            const result = await request(url + "/" + path, "POST", pending.body);
            if (!current()) return;
            selected = result.id;
            pending = null;
            f.reset();
            showPanel("list");
            lastDetail = "";
            await refresh();
          } catch (error) {
            if (current()) await notice(error.message, true);
          } finally {
            b.disabled = false;
          }
        };
      }
      async function detail() {
        if (!selected) return;
        const id = selected, data = await request(url + "/solicitudes/" + id);
        if (!current() || selected !== id) return;
        const signature = JSON.stringify(data);
        if (signature === lastDetail) return;
        lastDetail = signature;
        const area = host.querySelector("#orchestration-detail"), c = data.conversacion, s = data.solicitud;
        const drafts = area.dataset.detailId === id ? new Map([...area.querySelectorAll("[data-reason]")].map(x => [x.dataset.reason, x.value])) : new Map();
        const expanded = area.dataset.detailId === id ? new Set([...area.querySelectorAll("details[open]>summary")].map(x => x.textContent)) : new Set();
        const scroll = area.dataset.detailId === id ? area.scrollTop : 0;
        area.dataset.detailId = id;
        area.innerHTML = `<h3>${esc(s?.titulo ?? "Conversacion directa")}</h3><p><strong>${esc(states[s?.estado ?? c.estado] ?? c.estado)}</strong></p>${progressMarkup(data)}${consumptionMarkup(data)}${resultsMarkup(data)}${c.estado === "BLOQUEADA" ? `<section class="work-blockage" role="alert"><h4>Motivo del bloqueo</h4>${prose([...data.mensajes].reverse().find(m=>m.tipo==="BLOQUEO")?.contenido || "Revisa el historial de la solicitud.")}</section>` : ""}<div class="orchestration-actions">${!["ACEPTADA", "CANCELADA"].includes(c.estado) ? `${c.estado === "PAUSADA" ? '<button data-control="reanudar">Reanudar</button>' : c.estado === "ACTIVA" ? '<button data-control="pausar">Pausar</button>' : c.estado === "BLOQUEADA" ? '<button data-control="reactivar">Continuar tras resolver bloqueo</button>' : ""}<button data-control="cancelar">Cancelar</button>` : ""}${["ACEPTADA", "CANCELADA", "BLOQUEADA"].includes(c.estado) ? '<button type="button" class="danger" data-delete-request>Eliminar solicitud</button>' : ""}</div>${data.tareas.length ? `<h4>Tareas</h4><ul>${data.tareas.map((t) => `<li>${esc(t.nombre)}: ${esc(states[t.estado] ?? t.estado)}</li>`).join("")}</ul>` : ""}${data.aprobaciones.filter((a) => a.estado === "PENDIENTE").map((a) => `<section class="orchestration-approval"><strong>${esc(a.accion)}</strong>${["ACEPTAR_TAREA","ACEPTAR_SOLICITUD"].includes(a.accion) ? "<p>Revisa el entregable mostrado arriba para registrar tu decision.</p>" : prose(a.parametrosAccion)}${!a.agenteAprobadorId && c.estado === "ACTIVA" ? `<label>Motivo de la decision<textarea data-reason="${a.id}" rows="2"></textarea></label><button data-approve="${a.id}" data-value="true">Aprobar</button><button data-approve="${a.id}" data-value="false">Rechazar</button>` : "<p>Pendiente de revision por el agente asignado.</p>"}</section>`).join("")}${toolsMarkup(data)}${traceMarkup(data)}<h4>Historial</h4>${data.mensajes.map((m) => `<details><summary>${esc(m.tipo ?? "Mensaje")} &middot; ${esc(new Date(m.fechaEnvio).toLocaleString())}</summary><pre>${esc(m.contenido)}</pre></details>`).join("")}<details><summary>Ejecuciones tecnicas</summary><ul>${data.ejecuciones.map((e) => `<li>${esc(e.tipo)}: ${esc(states[e.estado] ?? e.estado)}</li>`).join("")}</ul></details>`;
        area.querySelectorAll("[data-reason]").forEach(x => { x.value = drafts.get(x.dataset.reason) || ""; });
        area.querySelectorAll("details").forEach(x => { x.open = expanded.has(x.querySelector("summary")?.textContent); });
        area.scrollTop = scroll;
        area.querySelectorAll("[data-tool-retry]").forEach((b) => b.onclick = async () => {
          b.disabled = true;
          try {
            await request("/api/herramientas/invocaciones/" + officeId + "/" + b.dataset.toolRetry + "/reintentar", "POST", {});
            lastDetail = "";
            await refresh();
          } catch (error) {
            await notice(error.message, true);
          } finally {
            b.disabled = false;
          }
        });
        const deleteButton = area.querySelector("[data-delete-request]");
        if (deleteButton) deleteButton.onclick = async () => {
          const confirmation = await Swal.fire({ title: "\u00bfEliminar solicitud?", text: "Se quitar\u00e1 de tu lista. El historial t\u00e9cnico y los consumos se conservar\u00e1n.", icon: "warning", showCancelButton: true, confirmButtonText: "Eliminar", cancelButtonText: "Volver", heightAuto: false });
          if (!confirmation.isConfirmed || !current() || selected !== id) return;
          deleteButton.disabled = true;
          try {
            await request(url + "/solicitudes/" + id, "DELETE", {});
            if (!current() || selected !== id) return;
            selected = null;
            lastDetail = "";
            area.innerHTML = '<p class="empty">Solicitud eliminada. Selecciona otra solicitud para ver sus avances.</p>';
            await refresh();
          } catch (error) {
            await notice(error.message, true);
          } finally {
            deleteButton.disabled = false;
          }
        };
        area.querySelectorAll("[data-control]").forEach((b) => b.onclick = async () => {
          b.disabled = true;
          try {
            await request(url + "/solicitudes/" + id + "/" + b.dataset.control, "POST", {});
            lastDetail = "";
            await refresh();
          } catch (error) {
            await notice(error.message, true);
          } finally {
            b.disabled = false;
          }
        });
        area.querySelectorAll("[data-approve]").forEach((b) => b.onclick = async () => {
          const reason = area.querySelector(`[data-reason="${b.dataset.approve}"]`).value.trim();
          if (!reason) {
            await notice("Explica el motivo de la decision.", true);
            return;
          }
          b.disabled = true;
          try {
            const approval = data.aprobaciones.find((a) => a.id === b.dataset.approve);
            const endpoint = approval.invocacionHerramientaId ? "/api/herramientas/invocaciones/" + officeId + "/" + approval.invocacionHerramientaId + "/decision" : url + "/aprobaciones/" + b.dataset.approve;
            await request(endpoint, "POST", { aprobar: b.dataset.value === "true", motivo: reason });
            lastDetail = "";
            await refresh();
          } catch (error) {
            await notice(error.message, true);
          } finally {
            b.disabled = false;
          }
        });
      }
      async function refresh() {
        if (refreshing) return;
        refreshing = true;
        try {
          const rows = await request(url + "/solicitudes");
          if (!current()) return;
          const target = host.querySelector("#orchestration-jobs"), signature = JSON.stringify(rows);
          if (target.dataset.signature !== signature) {
            target.dataset.signature = signature;
            target.innerHTML = rows.length ? rows.map((r) => `<button type="button" data-job="${r.id}" data-state="${esc(r.estado)}"><span>${esc(r.objetivo ?? r.id)}</span><small>${esc(states[r.estado] ?? r.estado)}</small></button>`).join("") : "<p>No hay solicitudes todavia.</p>";
            target.querySelectorAll("[data-job]").forEach((b) => b.onclick = async () => {
              selected = b.dataset.job;
              if (mode === "work" && location.protocol.startsWith("http")) { const link = new URL(location.href); link.searchParams.set("office", officeId); link.searchParams.set("solicitud", selected); history.replaceState(null, "", link); }
              lastDetail = "";
              try {
                await detail();
              } catch (error) {
                if (current()) await notice(error.message, true);
              }
            });
          }
          filterJobs();
          await detail();
        } finally {
          refreshing = false;
        }
      }
      async function poll() {
        if (!current()) return;
        try {
          await refresh();
          if (current()) host.querySelector("#orchestration-error").textContent = "";
        } catch (error) {
          if (current()) host.querySelector("#orchestration-error").textContent = error.message;
        } finally {
          if (current()) setTimeout(poll, 2500);
        }
      }
      await poll();
    } catch (error) {
      if (current()) {
        host.innerHTML = '<p role="alert"></p>';
        host.firstChild.textContent = error.message;
      }
    }
  };
  window.openAgentPermissions = async ({ host, officeId, agentId, request, notice }) => {
    host.innerHTML = "<summary>Permisos del agente</summary><p>Cargando permisos...</p>";
    try {
      const config = await request("/api/orquestacion/" + officeId);
      if (!host.isConnected) return;
      const capabilities = [["ORQUESTAR", "Coordinar trabajos"], ["EJECUTAR_TAREA", "Realizar tareas"], ["COMUNICAR", "Comunicarse con agentes"], ["REVISAR", "Revisar entregas"], ["ACEPTAR", "Aceptar resultados"], ["SOLICITAR_APROBACION", "Solicitar autorizaciones"]];
      host.innerHTML = '<summary>Permisos del agente</summary><p>Un administrador define qué puede hacer este agente.</p><div class="agent-permission-options">' + capabilities.map(([code, label]) => `<label class="agent-check"><input type="checkbox" value="${code}" ${(config.permisos ?? []).some((p) => p.agenteId === agentId && p.codigo === code) ? "checked" : ""}> ${label}</label>`).join("") + '</div><button type="button" class="secondary">Guardar permisos</button>';
      host.querySelector("button").onclick = async () => {
        const b = host.querySelector("button");
        b.disabled = true;
        try {
          await request("/api/orquestacion/" + officeId + "/permisos/" + agentId, "PUT", [...host.querySelectorAll("input:checked")].map((x) => x.value));
          await notice("Permisos actualizados.");
        } catch (error) {
          await notice(error.message, true);
        } finally {
          b.disabled = false;
        }
      };
    } catch (error) {
      if (host.isConnected) {
        host.querySelector("p").textContent = error.message;
      }
    }
  };
})();
