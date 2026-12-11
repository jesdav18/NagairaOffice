"use strict";
(() => {
  let generation = 0;
  const esc = (x) => String(x ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
  function number(value) {
    return value == null ? "Desconocido" : Number(value).toLocaleString("es-ES", { maximumFractionDigits: 9 });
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
  window.openOrchestration = async ({ host, officeId, request, notice, isCurrent, budgetUrl }) => {
    const version = ++generation, current = () => version === generation && isCurrent(), url = "/api/orquestacion/" + officeId;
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
      host.innerHTML = `<div class="orchestration">${setupMarkup}</div>`;
      {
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
