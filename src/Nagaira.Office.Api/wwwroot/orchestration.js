"use strict";
(() => {
  let generation = 0;
  const esc = (x) => String(x ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
  const states = { ACTIVA: "En curso", EN_CURSO: "En curso", PENDIENTE: "Pendiente", PAUSADA: "Pausada", PAUSA_SOLICITADA: "Pausando", BLOQUEADA: "Bloqueada", INCIERTA: "Resultado sin confirmar", LISTA: "Autorizada, pendiente de ejecutar", DENEGADA: "Denegada", PENDIENTE_APROBACION: "Requiere aprobacion", ESPERANDO_APROBACION: "Esperando autorizacion", FALLIDA: "Fallida", COMPLETADA: "Ejecucion terminada", EN_REVISION: "En revision", ACEPTADA: "Aceptada", CANCELADA: "Cancelada", REQUIERE_CAMBIOS: "Requiere cambios" };
  window.closeOrchestration = () => generation++;
  window.openOrchestration = async ({ host, officeId, request, notice, isCurrent, mode = "settings" }) => {
    const version = ++generation, current = () => version === generation && isCurrent(), url = "/api/orquestacion/" + officeId;
    let selected = null, pending = null, lastDetail = "", refreshing = false;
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
        area.innerHTML = `<h3>${esc(s?.titulo ?? "Conversacion directa")}</h3><p><strong>${esc(states[s?.estado ?? c.estado] ?? c.estado)}</strong></p><div class="orchestration-actions">${!["ACEPTADA", "CANCELADA"].includes(c.estado) ? `${c.estado === "PAUSADA" ? '<button data-control="reanudar">Reanudar</button>' : c.estado === "ACTIVA" ? '<button data-control="pausar">Pausar</button>' : ""}<button data-control="cancelar">Cancelar</button>` : ""}${["ACEPTADA", "CANCELADA", "BLOQUEADA"].includes(c.estado) ? '<button type="button" class="danger" data-delete-request>Eliminar solicitud</button>' : ""}</div>${data.tareas.length ? `<h4>Tareas</h4><ul>${data.tareas.map((t) => `<li>${esc(t.nombre)}: ${esc(states[t.estado] ?? t.estado)}</li>`).join("")}</ul>` : ""}${data.aprobaciones.filter((a) => a.estado === "PENDIENTE").map((a) => `<section class="orchestration-approval"><strong>${esc(a.accion)}</strong><p>${esc(a.parametrosAccion)}</p>${!a.agenteAprobadorId && c.estado === "ACTIVA" ? `<label>Motivo de la decision<textarea data-reason="${a.id}" rows="2"></textarea></label><button data-approve="${a.id}" data-value="true">Aprobar</button><button data-approve="${a.id}" data-value="false">Rechazar</button>` : "<p>Pendiente de revision por el agente asignado.</p>"}</section>`).join("")}${(data.invocaciones ?? []).length ? `<h4>Herramientas</h4>${data.invocaciones.map((i) => `<details><summary>Operacion ${esc(i.secuencia)} &middot; ${esc(states[i.estado] ?? i.estado)}</summary><p>Ejecucion: ${esc(i.ejecucionId)}</p><p>Reserva: ${esc(i.costoReservado ?? 0)} ${esc(i.moneda ?? "")} &middot; Costo confirmado: ${esc(i.costoConfirmado ?? "Pendiente")}</p>${i.errorCodigo ? `<p>${esc(i.errorCodigo)}. No se repetira automaticamente.</p><button type="button" data-tool-retry="${i.id}">Solicitar reintento seguro</button>` : ""}${i.resultadoArtefactoId ? `<pre>${esc((data.artefactos ?? []).find((a) => a.id === i.resultadoArtefactoId)?.ubicacion ?? i.resultadoArtefactoId)}</pre>` : ""}</details>`).join("")}` : ""}<h4>Historial</h4>${data.mensajes.map((m) => `<details><summary>${esc(m.tipo ?? "Mensaje")} &middot; ${esc(new Date(m.fechaEnvio).toLocaleString())}</summary><pre>${esc(m.contenido)}</pre></details>`).join("")}<details><summary>Ejecuciones tecnicas</summary><ul>${data.ejecuciones.map((e) => `<li>${esc(e.tipo)}: ${esc(states[e.estado] ?? e.estado)}</li>`).join("")}</ul></details>`;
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
