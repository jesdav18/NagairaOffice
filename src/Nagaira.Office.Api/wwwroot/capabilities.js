"use strict";
(() => {
  let generation = 0;
  const escape = (value) => String(value ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
  const field = (name, label, type = "text", source = null, optional = false) => ({ name, label, type, source, optional });
  const common = [field("codigo", "Codigo"), field("nombre", "Nombre")];
  const schemas = {
    conexiones: { title: "Conexiones", key: "ConexionHerramienta", fields: [...common, field("descripcion", "Descripcion", "text", null, true), field("tipoAdaptador", "Adaptador", "choice", ["NATIVO_ARTEFACTOS", "REST", "MCP_HTTP", "DOCKER"]), field("credencialId", "Credencial", "select", "credenciales", true), field("configuracion", "Transporte y configuracion", "json")] },
    herramientas: { title: "Herramientas", fields: [...common, field("descripcion", "Descripcion", "text", null, true), field("tipo", "Tipo de integracion"), field("conexionId", "Conexion", "select", "conexiones", true), field("configuracion", "Configuracion", "json")] },
    acciones: { title: "Acciones", key: "AccionHerramienta", fields: [field("herramientaId", "Herramienta", "select", "herramientas"), ...common, field("version", "Version del contrato", "number"), field("descripcion", "Descripcion"), field("permisoRequeridoId", "Capacidad requerida", "select", "permisos"), field("claseEfecto", "Efecto", "choice", ["LECTURA", "ESCRITURA", "EJECUCION", "PUBLICACION"]), field("modoIdempotencia", "Garantia de repeticion", "choice", ["SIN_GARANTIA", "CLAVE_EXTERNA", "CONSULTA_EXTERNA", "CONTROL_LOCAL"]), field("timeoutSegundos", "Tiempo maximo (segundos)", "number"), field("maxResultadoBytes", "Resultado maximo (bytes)", "number"), field("requiereRecurso", "Requiere recursos", "checkbox"), field("requiereEntorno", "Requiere entorno", "checkbox"), field("rolesRecursos", "Roles de recursos y modos de acceso", "json"), field("esquemaEntrada", "Esquema de entrada", "json"), field("esquemaSalida", "Esquema de salida", "json"), field("configuracionOperacion", "Operacion del adaptador", "json")] },
    recursos: { title: "Recursos", key: "RecursoTrabajo", fields: [...common, field("descripcion", "Descripcion", "text", null, true), field("tipo", "Tipo de recurso"), field("localizador", "Identidad o ubicacion"), field("credencialId", "Credencial", "select", "credenciales", true), field("entornoEjecucionId", "Entorno", "select", "entornos", true), field("modoComparticion", "Espacio de trabajo", "choice", ["INDIVIDUAL", "COMPARTIDO"], true), field("agentePropietarioId", "Propietario del espacio individual", "select", "agentes", true), field("configuracion", "Configuracion del recurso", "json")] },
    entornos: { title: "Entornos", key: "EntornoEjecucion", fields: [...common, field("tipoAdaptador", "Adaptador de entorno"), field("credencialId", "Credencial del gestor", "select", "credenciales", true), field("limiteCpuMillicores", "CPU (millicores)", "number"), field("limiteMemoriaBytes", "Memoria (bytes)", "number"), field("limiteDiscoBytes", "Disco (bytes)", "number"), field("limiteProcesos", "Procesos simultaneos", "number"), field("tiempoMaximoSegundos", "Tiempo maximo (segundos)", "number"), field("modoPersistencia", "Persistencia", "choice", ["EFIMERO", "REANUDABLE"]), field("retencionSegundos", "Retencion (segundos)", "number"), field("configuracion", "Worker e imagen", "json"), field("politicaRed", "Acceso a red", "json"), field("politicaArchivos", "Archivos y montajes", "json"), field("politicaOperaciones", "Operaciones del entorno", "json"), field("variablesEntorno", "Variables sin secretos", "json")] },
    credenciales: { title: "Credenciales", fields: [field("nombre", "Nombre"), field("tipoCredencial", "Tipo de autenticacion"), field("proveedorId", "Proveedor IA (opcional)", "select", "proveedores", true), field("secreto", "Secreto nuevo (no se muestra al guardar)", "password", null, true), field("referenciaEntorno", "O referencia env:ALIAS", "text", null, true), field("fechaExpiracion", "Vencimiento", "datetime-local", null, true), field("destinoAutorizado", "Destinos autorizados", "json")] },
    reglas: { title: "Permisos", fields: [field("agenteId", "Agente", "select", "agentes"), field("permisoId", "Capacidad", "select", "permisos"), field("nivelAutorizacion", "Autorizacion", "choice", ["PROHIBIDO", "REQUIERE_APROBACION", "PERMITIDO"]), field("herramientaId", "Herramienta", "select", "herramientas", true), field("accionHerramientaId", "Accion exacta", "select", "acciones", true), field("recursoId", "Recurso", "select", "recursos", true), field("entornoId", "Entorno", "select", "entornos", true), field("vigenteDesde", "Desde", "datetime-local", null, true), field("vigenteHasta", "Hasta", "datetime-local", null, true), field("restricciones", "Restricciones declarativas", "json")] },
    asignaciones: { title: "Asignaciones", fields: [field("agenteId", "Agente", "select", "agentes"), field("herramientaId", "Herramienta", "select", "herramientas")] },
    permisos: { title: "Catalogo de capacidades", fields: [...common, field("descripcion", "Descripcion", "text", null, true)] }
  };
  window.closeCapabilities = () => {
    generation++;
  };
  window.openCapabilities = async ({ host, officeId, routes, request, notice, isCurrent }) => {
    const mine = ++generation;
    let data = {}, current = "herramientas", selected = null, administration = false, homeTab = "recursos";
    const route = (key) => "/" + routes[key].replace(/^\//, "");
    const base = route("CapacidadesConfiguracion") + "/" + officeId;
    const alive = () => generation === mine && isCurrent();
    async function load() {
      const result = await request(base);
      const names = Object.keys(schemas).filter((k) => schemas[k].key);
      const lists = await Promise.all(names.map((k) => request(route(schemas[k].key) + "/" + officeId)));
      if (!alive()) return;
      data = result;
      names.forEach((k, i) => {
        data[k] = lists[i];
      });
      render();
    }
    function labelOf(kind, id) {
      return (data[kind] || []).find((x) => x.id === id)?.nombre || id || "Sin configurar";
    }
    function recordName(item) {
      if (current === "reglas") return labelOf("agentes", item.agenteId) + " / " + labelOf("permisos", item.permisoId) + " / " + item.nivelAutorizacion;
      if (current === "asignaciones") return labelOf("agentes", item.agenteId) + " / " + labelOf("herramientas", item.herramientaId);
      return item.nombre || item.codigo || "Sin nombre";
    }
    const help = {
      herramientas: "Registra una capacidad y su conexión. Después define sus acciones y asígnala a los agentes.",
      conexiones: "Conecta servicios REST, MCP o Docker. Descubrir operaciones no concede permisos ni las ejecuta.",
      acciones: "Define qué puede hacer una herramienta, sus entradas, recursos y límites. Los contratos publicados conservan su versión.",
      recursos: "Define sobre qué puede trabajar cada agente. Un espacio compartido sigue requiriendo permisos individuales.",
      entornos: "Configura aislamiento, persistencia y límites. La imagen Docker debe estar autorizada en el servidor.",
      credenciales: "Guarda secretos mediante el gestor seguro o una referencia de entorno. Nunca se muestran al volver a editar.",
      reglas: "Autoriza por agente, acción, recurso y entorno. Un alcance vacío es general dentro de la oficina; sin permiso se deniega.",
      asignaciones: "Asocia herramientas a los agentes. La asignación no sustituye los permisos sobre acciones y recursos.",
      permisos: "Define las capacidades utilizadas por las reglas de autorización."
    };
    function render() {
      if (!administration) { renderHome(); return; }
      host.innerHTML = `<div class="capabilities"><button type="button" class="secondary" data-home>Volver a recursos y accesos</button><div class="capability-heading"><nav class="capability-tabs" aria-label="Configuración de capacidades">${Object.entries(schemas).map(([k, s]) => `<button type="button" data-tab="${k}" aria-pressed="${k === current}" class="secondary ${k === current ? "selected" : ""}">${s.title}</button>`).join("")}</nav><details class="inline-help"><summary aria-label="Ayuda de ${schemas[current].title}" title="Ayuda">i</summary><p>${help[current]}</p></details></div><div class="capability-toolbar"><input type="search" data-search aria-label="Buscar ${schemas[current].title.toLowerCase()}" placeholder="Buscar…"><select data-status aria-label="Filtrar por estado"><option value="">Todos</option><option value="active">Habilitados</option><option value="inactive">Deshabilitados</option></select><button type="button" class="secondary" data-connect>Conectar un recurso</button><button type="button" data-new>Agregar</button></div><div class="capability-workspace"><div class="capability-list" aria-label="${schemas[current].title}"></div><section class="capability-editor" hidden aria-label="Editor de configuración"></section></div><small data-count role="status"></small></div>`;
      host.querySelector("[data-home]").onclick = () => { administration = false; render(); };
      host.querySelectorAll("[data-tab]").forEach((b) => b.onclick = () => {
        current = b.dataset.tab;
        selected = null;
        render();
      });
      host.querySelector("[data-new]").onclick = () => edit(null);
      host.querySelector("[data-connect]").onclick = connectResource;
      host.querySelector("[data-search]").oninput = renderList;
      host.querySelector("[data-status]").onchange = renderList;
      renderList();
    }
    function openAdministration(tab, item) {
      administration = true;
      current = tab;
      render();
      if (item !== undefined) edit(item);
    }
    function renderHome() {
      host.innerHTML = `<div class="capabilities capability-simple">
        <div class="capability-heading"><nav class="capability-tabs" aria-label="Recursos y accesos">${[["recursos","Recursos"],["entornos","Espacios de trabajo"],["accesos","Accesos de agentes"]].map(([key,label]) => `<button type="button" class="secondary ${homeTab === key ? "selected" : ""}" data-home-tab="${key}" aria-pressed="${homeTab === key}">${label}</button>`).join("")}</nav><button type="button" class="secondary" data-administration>Administración avanzada</button></div>
        <div class="capability-workspace"><div class="capability-list capability-cards"></div><section class="capability-editor" hidden></section></div></div>`;
      host.querySelector("[data-administration]").onclick = () => openAdministration(homeTab === "accesos" ? "reglas" : homeTab);
      host.querySelectorAll("[data-home-tab]").forEach(button => button.onclick = () => { homeTab = button.dataset.homeTab; renderHome(); });
      const list = host.querySelector(".capability-list");
      if (homeTab === "entornos") {
        list.innerHTML = (data.perfilesEntorno || []).map((profile, index) => `<article class="capability-card"><strong>${escape(profile.nombre)}</strong><p>Un espacio aislado para trabajar con archivos y ejecutar las herramientas autorizadas.</p><button type="button" data-create-space="${index}">Crear espacio</button></article>`).join("")
          + (data.entornos || []).map((item,index) => `<article class="capability-card"><strong>${escape(item.nombre)}</strong><p>${item.modoPersistencia === "REANUDABLE" ? "Conserva archivos entre ejecuciones" : "Archivos separados por ejecución"} · ${item.activo ? "Habilitado" : "Deshabilitado"}</p><button type="button" class="secondary" data-space="${index}">Editar espacio</button></article>`).join("");
        if (!list.children.length) list.innerHTML = '<p class="empty">No hay entornos disponibles. El administrador puede configurarlos en Administración avanzada.</p>';
        list.querySelectorAll("[data-create-space]").forEach(button => button.onclick = () => spaceEditor(null, data.perfilesEntorno[Number(button.dataset.createSpace)]));
        list.querySelectorAll("[data-space]").forEach(button => button.onclick = () => spaceEditor(data.entornos[Number(button.dataset.space)]));
      } else if (homeTab === "recursos") {
        list.innerHTML = '<article class="capability-card"><strong>Conectá un recurso</strong><p>Agregá el repositorio o servicio sobre el que trabajarán tus agentes.</p><button type="button" data-connect>Conectar un recurso</button></article>'
          + (data.recursos || []).map((item,index) => `<article class="capability-card"><strong>${escape(item.nombre)}</strong><p>${item.activo ? "Habilitado" : "Deshabilitado"}</p><button type="button" class="secondary" data-resource-access="${index}">Dar acceso a un agente</button><button type="button" class="secondary" data-resource-settings="${index}">Administrar recurso</button></article>`).join("");
        list.querySelector("[data-connect]").onclick = connectResource;
        list.querySelectorAll("[data-resource-access]").forEach(button => button.onclick = () => accessEditor(data.recursos[Number(button.dataset.resourceAccess)]));
        list.querySelectorAll("[data-resource-settings]").forEach(button => button.onclick = () => openAdministration("recursos", data.recursos[Number(button.dataset.resourceSettings)]));
      } else {
        list.innerHTML = '<article class="capability-card"><strong>Accesos por agente</strong><p>Elegí un recurso, un agente y la acción que podrá realizar.</p><button type="button" data-access>Dar acceso</button></article>'
          + (data.reglas || []).filter(rule => rule.recursoId).map(rule => `<article class="capability-card"><strong>${escape(labelOf("agentes",rule.agenteId))}</strong><p>${escape(labelOf("recursos",rule.recursoId))} · ${escape(labelOf("acciones",rule.accionHerramientaId))}</p><p>${escape(({PERMITIDO:"Permitido",REQUIERE_APROBACION:"Requiere aprobación",PROHIBIDO:"Prohibido"})[rule.nivelAutorizacion])}${rule.activo === false ? " (deshabilitado)" : ""}</p></article>`).join("");
        list.querySelector("[data-access]").onclick = () => accessEditor();
      }
    }
    function simpleEditor(title, body) {
      const editor = host.querySelector(".capability-editor");
      host.querySelector(".capability-workspace").classList.add("editing");
      editor.hidden = false;
      editor.innerHTML = `<form><div class="capability-toolbar"><strong>${title}</strong><button type="button" class="secondary" data-close>Volver</button></div>${body}<p class="capability-error" role="alert" hidden></p><div class="actions"><button type="submit">Guardar</button><button type="button" class="secondary" data-close>Cancelar</button></div></form>`;
      editor.querySelectorAll("[data-close]").forEach(button => button.onclick = renderHome);
      return editor.querySelector("form");
    }
    function spaceEditor(item, profile) {
      const original = item || profile.datos;
      const id = item?.id || crypto.randomUUID();
      const form = simpleEditor(item ? "Editar espacio" : "Crear espacio", `<p class="help">${escape(profile?.nombre || item.nombre)}</p><label>Nombre<input name="spaceName" required value="${escape(item?.nombre || "")}" placeholder="Mi espacio de trabajo"></label><div class="capability-fields"><label class="environment-persistence"><input type="checkbox" name="spaceKeep" role="switch" ${original.modoPersistencia === "REANUDABLE" ? "checked" : ""}>Conservar archivos entre ejecuciones</label></div>`);
      form.onsubmit = async event => {
        event.preventDefault();
        await saveSimple(form, async () => {
          const values = Object.fromEntries(schemas.entornos.fields.map(field => [field.name, original[field.name]]));
          values.nombre = form.elements.spaceName.value.trim();
          values.codigo = item?.codigo || "espacio-" + id;
          values.modoPersistencia = form.elements.spaceKeep.checked ? "REANUDABLE" : "EFIMERO";
          await request(route("EntornoEjecucion") + "/" + officeId + "/" + id, "PUT", {revision:item?.revision || 0, activo:item?.activo ?? true, datos:values});
        });
      };
      form.elements.spaceName.focus();
    }
    async function saveSimple(form, work) {
      const controls = [...form.querySelectorAll("input,select,textarea,button")].map(input => ({input, disabled:input.disabled}));
      controls.forEach(({input}) => input.disabled = true);
      try {
        await work();
        if (alive()) { await load(); notice("Configuración guardada."); }
      } catch (error) {
        const box = form.querySelector('[role="alert"]');
        box.textContent = error.message;
        box.hidden = false;
      } finally { controls.forEach(({input,disabled}) => input.disabled = disabled); }
    }
    function accessEditor(resource) {
      const options = kind => (data[kind] || []).filter(item => item.activo !== false).map(item => `<option value="${escape(item.id)}">${escape(item.nombre)}</option>`).join("");
      const form = simpleEditor("Dar acceso a un agente", `<div class="capability-fields">
        <label>Recurso<select name="accessResource" required><option value="">Seleccionar</option>${options("recursos")}</select></label>
        <label>Agente<select name="accessAgent" required><option value="">Seleccionar</option>${options("agentes")}</select></label>
        <label>Qué puede hacer<select name="accessAction" required><option value="">Seleccionar</option>${(data.acciones || []).filter(action => action.activo !== false && (data.herramientas || []).some(tool => tool.id === action.herramientaId && tool.activo !== false)).map(action => `<option value="${escape(action.id)}">${escape(labelOf("herramientas",action.herramientaId))} / ${escape(action.nombre)} v${escape(action.version)}</option>`).join("")}</select></label>
        <label>Autorización<select name="accessLevel"><option value="REQUIERE_APROBACION">Pedir aprobación</option><option value="PERMITIDO">Permitir</option><option value="PROHIBIDO">Prohibir</option></select></label>
        <label>Espacio de trabajo<select name="accessEnvironment"><option value="">Sin espacio asociado</option>${options("entornos")}</select></label></div><p class="help">Este acceso se limita al recurso seleccionado. Si una acción usa varios recursos, cada uno necesita su propio permiso.</p>${data.acciones?.length ? "" : '<p class="help">Todavía no hay acciones disponibles. El administrador debe registrar las herramientas antes de dar acceso.</p>'}`);
      form.elements.accessResource.value = resource?.id || "";
      form.elements.accessEnvironment.value = resource?.entornoEjecucionId || "";
      const id = crypto.randomUUID();
      form.onsubmit = async event => {
        event.preventDefault();
        await saveSimple(form, async () => {
          const action = data.acciones.find(item => item.id === form.elements.accessAction.value);
          const agent = form.elements.accessAgent.value;
          const target = form.elements.accessResource.value;
          const environment = form.elements.accessEnvironment.value || null;
          if (action.requiereEntorno && !environment) throw new Error("Seleccioná un espacio de trabajo para esta acción.");
          const existing = (data.reglas || []).find(rule => rule.agenteId === agent && rule.accionHerramientaId === action.id && rule.recursoId === target && (rule.entornoId || null) === environment);
          if (form.elements.accessLevel.value !== "PROHIBIDO") await request(base + "/asignaciones", "PUT", {agenteId:agent,herramientaId:action.herramientaId,activo:true});
          await request(base + "/permisos/" + (existing?.id || id), "PUT", {version:existing?.version || 0,activo:true,agenteId:agent,permisoId:action.permisoRequeridoId,herramientaId:action.herramientaId,accionHerramientaId:action.id,recursoId:target,entornoId:environment,nivelAutorizacion:form.elements.accessLevel.value,restricciones:existing?.restricciones || "{}",vigenteDesde:existing?.vigenteDesde || null,vigenteHasta:existing?.vigenteHasta || null});
          homeTab = "accesos";
        });
      };
    }
    function renderList() {
      const query = host.querySelector("[data-search]").value.trim().toLocaleLowerCase();
      const status = host.querySelector("[data-status]").value;
      const rows = (data[current] || []).map((item, index) => ({ item, index })).filter(({ item }) =>
        recordName(item).toLocaleLowerCase().includes(query) && (!status || (item.activo !== false) === (status === "active")));
      host.querySelector(".capability-list").innerHTML = rows.map(({ item, index }) => `<button type="button" class="secondary capability-row" data-edit="${index}"><span>${escape(recordName(item))}</span><small class="capability-badge ${item.activo === false ? "inactive" : ""}">${item.activo === false ? "Deshabilitado" : "Habilitado"}</small></button>`).join("") || '<p class="empty">No hay registros que coincidan.</p>';
      host.querySelector("[data-count]").textContent = rows.length + " registros";
      host.querySelectorAll("[data-edit]").forEach((b) => b.onclick = () => edit(data[current][Number(b.dataset.edit)]));
    }
    function control(f, item) {
      let value = item?.[f.name] ?? (f.type === "json" ? "{}" : "");
      let html;
      if (f.type === "select" || f.type === "choice") {
        const values = f.type === "select" ? (data[f.source] || []).filter((x) => x.activo !== false || x.id === value).map((x) => [x.id, x.nombre + (f.source === "acciones" ? " v" + x.version : "")]) : f.source.map((x) => [x, x]);
        html = `<select name="${f.name}" ${f.optional ? "" : "required"}><option value="">${f.optional ? "Sin alcance especifico" : "Selecciona"}</option>${values.map(([id, name]) => `<option value="${escape(id)}" ${id === value ? "selected" : ""}>${escape(name)}</option>`).join("")}</select>`;
      } else if (f.type === "json") {
        try {
          value = JSON.stringify(JSON.parse(value), null, 2);
        } catch {
        }
        html = `<textarea name="${f.name}" rows="4" required spellcheck="false">${escape(value)}</textarea>`;
      } else if (f.type === "checkbox") {
        html = `<input name="${f.name}" type="checkbox" ${value ? "checked" : ""}>`;
      } else {
        if (f.type === "datetime-local" && value) {
          const local = new Date(value);
          value = new Date(local.getTime() - local.getTimezoneOffset() * 6e4).toISOString().slice(0, 16);
        }
        html = `<input name="${f.name}" type="${f.type}" value="${f.type === "password" ? "" : escape(value)}" ${f.optional ? "" : "required"} ${f.type === "number" ? 'min="0" step="1"' : ""} autocomplete="off">`;
      }
      return `<label>${escape(f.label)}${html}</label>`;
    }
    function edit(item) {
      selected = item;
      const saveId = item?.id || crypto.randomUUID();
      const editor = host.querySelector(".capability-editor");
      const secondary = new Set(["version", "timeoutSegundos", "maxResultadoBytes", "modoIdempotencia", "limiteCpuMillicores", "limiteMemoriaBytes", "limiteDiscoBytes", "limiteProcesos", "tiempoMaximoSegundos", "retencionSegundos", "vigenteDesde", "vigenteHasta", "proveedorId"]);
      const basic = schemas[current].fields.filter((f) => f.type !== "json" && !secondary.has(f.name));
      const limits = schemas[current].fields.filter((f) => secondary.has(f.name));
      const advanced = schemas[current].fields.filter((f) => f.type === "json");
      editor.hidden = false;
      host.querySelector(".capability-workspace").classList.add("editing");
      editor.innerHTML = `<form><div class="capability-toolbar"><strong>${item ? "Editar" : "Agregar"} ${schemas[current].title.toLowerCase()}</strong><button type="button" class="secondary" data-close>Cerrar</button></div>${current === "reglas" ? '<p class="help">Un alcance vacio aplica a todos los destinos compatibles de esta oficina. Sin permiso se deniega el acceso.</p>' : ""}${current === "acciones" && item ? '<p class="help">El contrato es inmutable. Puedes desactivarlo o crear otra version.</p><button type="button" class="secondary" data-version>Nueva version</button>' : ""}<div class="capability-fields">${basic.map((f) => control(f, item)).join("")}</div>${limits.length ? `<details class="capability-advanced"><summary>Límites y opciones</summary><div class="capability-fields">${limits.map((f) => control(f, item)).join("")}</div></details>` : ""}${advanced.length ? `<details class="capability-advanced"><summary>Configuracion avanzada</summary><div class="capability-fields">${advanced.map((f) => control(f, item)).join("")}</div></details>` : ""}<label class="capability-active"><input name="activo" type="checkbox" ${item?.activo === false ? "" : "checked"}> Habilitado en el catalogo</label><p class="capability-error" role="alert" hidden></p><div class="actions"><button type="submit">Guardar</button><button type="button" class="secondary" data-close>Cancelar</button></div></form>`;
      editor.querySelectorAll("[data-close]").forEach((b) => b.onclick = () => {
        editor.hidden = true;
        editor.replaceChildren();
        host.querySelector(".capability-workspace").classList.remove("editing");
        host.querySelector("[data-new]").focus();
      });
      editor.querySelector("[data-version]")?.addEventListener("click", () => {
        const copy = { ...item, id: null, revision: 0, version: item.version + 1 };
        edit(copy);
      });
      const form = editor.querySelector("form");
      if (current === "credenciales") {
        credentialDestinations(form);
        credentialService(form, item);
      }
      if (current === "recursos") resourceConnection(form);
      if (current === "conexiones") externalConnection(form, item);
      if (current === "acciones") externalOperation(form, item);
      if (current === "entornos") {
        dockerEnvironment(form, item);
        environmentAssistant(form, item, saveId);
      }
      if (current === "acciones") dockerAction(form, item);
      if (current === "acciones" && item?.id) {
        form.querySelectorAll("input,select,textarea").forEach(input => {
          if (input.name !== "activo") input.disabled = true;
        });
      }
      simplifyForm(form, item, saveId);
      form.addEventListener("invalid", (e) => {
        let parent = e.target.parentElement;
        while (parent && parent !== form) {
          if (parent.tagName === "DETAILS") parent.open = true;
          parent = parent.parentElement;
        }
      }, true);
      form.onsubmit = async (e) => {
        e.preventDefault();
        const button = form.querySelector('[type="submit"]');
        button.disabled = true;
        try {
          const values = {};
          for (const f of schemas[current].fields) {
            const input = form.elements.namedItem(f.name);
            let value = f.type === "checkbox" ? input.checked : input.value;
            if (f.type === "json") value = JSON.stringify(JSON.parse(value));
            else if (f.type === "number") value = Number(value);
            else if (f.type === "datetime-local" && value) value = new Date(value).toISOString();
            else if (value === "" && f.optional) value = null;
            values[f.name] = value;
          }
          if (current === "credenciales") {
            const origins = form.elements.allowedOrigins.value.split("\n").map(x => x.trim()).filter(Boolean);
            values.destinoAutorizado = JSON.stringify({ ...JSON.parse(values.destinoAutorizado), origenes: origins });
          }
          if (current === "recursos" && form.elements.resourceProtocol.value === "GIT_HTTPS") {
            values.configuracion = JSON.stringify({ ...JSON.parse(values.configuracion), protocolo: "GIT_HTTPS", usuarioToken: form.elements.gitUser.value || null });
          }
          if (current === "conexiones" && ["REST", "MCP_HTTP"].includes(values.tipoAdaptador)) {
            values.configuracion = JSON.stringify({
              urlBase: form.elements.externalUrl.value,
              autenticacion: form.elements.externalAuth.value,
              cabeceraCredencial: form.elements.externalHeader.value || null,
              timeoutSegundos: Number(form.elements.externalTimeout.value),
              maxRespuestaBytes: Number(form.elements.externalBytes.value),
              maxPaginas: Number(form.elements.externalPages.value)
            });
          }
          if (current === "entornos" && values.tipoAdaptador === "DOCKER") {
            values.configuracion = JSON.stringify({ imagen: form.elements.dockerImage.value,
              maxSolicitudesGit: Number(form.elements.dockerGitRequests.value || 0),
              maxBytesGit: Number(form.elements.dockerGitBytes.value || 0) });
            values.politicaRed = JSON.stringify({ modo: "SIN_RED" });
            values.politicaArchivos = JSON.stringify({ raiz: "/workspace" });
            values.politicaOperaciones = JSON.stringify({
              acciones: [...form.querySelectorAll("[data-docker-action]:checked")].map(x => x.value),
              comandos: form.elements.dockerCommands.value.split("\n").map(x => x.trim()).filter(Boolean)
            });
          }
          const active = form.elements.activo.checked;
          if (current === "recursos" && active && values.tipo === "REPOSITORIO"
              && form.elements.resourceProtocol.value === "GIT_HTTPS"
              && new URL(values.localizador).hostname === "github.com") {
            button.textContent = "Verificando acceso...";
            await verifyRepository(values.localizador, values.credencialId, form.elements.gitUser.value || null);
          }
          const id = saveId;
          if (schemas[current].key) {
            await request(route(schemas[current].key) + "/" + officeId + "/" + id, "PUT", { revision: selected?.revision || 0, activo: active, datos: values });
          } else if (current === "asignaciones") {
            await request(base + "/asignaciones", "PUT", { ...values, activo: active });
          } else if (current === "permisos") {
            await request(route("Permiso") + (selected?.id ? "/" + selected.id : ""), selected?.id ? "PUT" : "POST", values);
          } else {
            await request(base + "/" + (current === "reglas" ? "permisos" : current) + "/" + id, "PUT", { ...values, version: selected?.version || 0, activo: active });
          }
          if (alive()) {
            await load();
            notice("Configuracion guardada.");
          }
        } catch (error) {
          if (alive()) {
            const errorBox = form.querySelector(".capability-error");
            errorBox.textContent = error.message;
            errorBox.hidden = false;
          }
        } finally {
          button.disabled = false;
          button.textContent = "Guardar";
        }
      };
      editor.querySelector("input, select, textarea")?.focus();
    }
    function simplifyForm(form, item, saveId) {
      const titles = {conexiones:"conexión",herramientas:"herramienta",acciones:"acción",recursos:"recurso",entornos:"entorno",credenciales:"credencial",reglas:"permiso",asignaciones:"asignación",permisos:"capacidad"};
      form.querySelector("strong").textContent = (item?.id ? "Editar " : "Crear ") + titles[current];
      const descriptions = {
        conexiones:"Elegí cómo se conecta el servicio. Docker local no necesita una credencial del gestor.",
        herramientas:"Poné un nombre y elegí la conexión que usará esta herramienta.",
        acciones:"Elegí la herramienta y definí qué puede hacer. Para Docker podés generar el contrato desde una operación.",
        recursos:"Indicá qué recurso van a usar los agentes y dónde se encuentra.",
        credenciales:"Guardá la clave del servicio. Al editar, dejá el secreto vacío para conservar el actual.",
        reglas:"Elegí el agente, la acción y el recurso. Un permiso sin recurso tiene alcance general en la oficina.",
        asignaciones:"Elegí el agente y su herramienta. Los permisos sobre acciones y recursos se configuran por separado.",
        permisos:"Nombrá una capacidad que puedas reconocer al configurar permisos, por ejemplo: Consultar documentos."
      };
      if (descriptions[current]) {
        const help = document.createElement("p");
        help.className = "help";
        help.textContent = descriptions[current];
        form.firstElementChild.after(help);
      }
      if (current === "entornos") return;
      const extras = document.createElement("details");
      extras.className = "capability-advanced";
      extras.dataset.formAdvanced = "";
      extras.innerHTML = '<summary>Opciones avanzadas</summary><div class="capability-fields" data-extra-fields></div>';
      form.querySelector(".actions").before(extras);
      const fields = extras.firstElementChild.nextElementSibling;
      const availability = form.elements.activo?.closest("label");
      if (availability) fields.append(availability);
      const move = name => {
        const input = form.elements[name];
        if (input) fields.append(input.closest("label"));
      };
      if (form.elements.codigo) {
        if (!item?.codigo) form.elements.codigo.value = current + "-" + saveId;
        move("codigo");
      }
      for (const name of ["descripcion","tipoCredencial","referenciaEntorno","fechaExpiracion","proveedorId","vigenteDesde","vigenteHasta"]) move(name);
      const labels = {
        tipoAdaptador:"Cómo se conecta",conexionId:"Conexión del servicio",credencialId:"Credencial del servicio (opcional)",
        localizador:"Dirección o ubicación",tipo:"Tipo de recurso",entornoEjecucionId:"Espacio de trabajo (opcional)",
        modoComparticion:"Quién usa el espacio",agentePropietarioId:"Agente propietario",permisoRequeridoId:"Capacidad que necesita",
        nivelAutorizacion:"Qué autorizás",accionHerramientaId:"Acción",permisoId:"Capacidad",herramientaId:"Herramienta",entornoId:"Espacio de trabajo",
        claseEfecto:"Qué cambia esta acción",modoIdempotencia:"Protección frente a repeticiones",timeoutSegundos:"Tiempo máximo (segundos)",
        maxResultadoBytes:"Tamaño máximo del resultado (bytes)"
      };
      Object.entries(labels).forEach(([name,label]) => {
        const input = form.elements[name];
        const node = input?.closest("label")?.firstChild;
        if (node?.nodeType === Node.TEXT_NODE) node.textContent = label;
      });
      const values = {DOCKER:"Docker local",REST:"API por HTTP",MCP_HTTP:"Servidor MCP",NATIVO_ARTEFACTOS:"Archivos y resultados internos",
        PROHIBIDO:"Prohibir",REQUIERE_APROBACION:"Pedir aprobación",PERMITIDO:"Permitir",INDIVIDUAL:"Un solo agente",COMPARTIDO:"Varios agentes",
        LECTURA:"Consultar",ESCRITURA:"Modificar",EJECUCION:"Ejecutar",PUBLICACION:"Publicar",SIN_GARANTIA:"Sin garantía de repetición",
        CLAVE_EXTERNA:"Clave de operación en el servicio",CONSULTA_EXTERNA:"Consultar el resultado en el servicio",CONTROL_LOCAL:"Control de ejecución local"};
      form.querySelectorAll("select option").forEach(option => {
        if (values[option.value]) option.textContent = values[option.value];
        if (!option.value && option.textContent === "Sin alcance especifico") option.textContent = "Sin seleccionar (opcional)";
      });
      if (current === "conexiones") {
        const update = () => {
          form.elements.credencialId.closest("label").hidden = form.elements.tipoAdaptador.value === "DOCKER";
        };
        form.elements.tipoAdaptador.addEventListener("change", update);
        update();
      }
      if (current === "herramientas") {
        move("tipo");
        const update = () => {
          const connection = (data.conexiones || []).find(x => x.id === form.elements.conexionId.value);
          if (connection) form.elements.tipo.value = connection.tipoAdaptador;
        };
        form.elements.conexionId.addEventListener("change", update);
        if (!item) update();
        addEmptyHelp(form, "conexionId", "Primero creá una conexión desde la sección Conexiones.");
      }
      if (current === "acciones") {
        if (!item && !form.elements.version.value) form.elements.version.value = "1";
        move("version");
        for (const name of ["requiereRecurso","requiereEntorno","claseEfecto","modoIdempotencia"]) move(name);
        addEmptyHelp(form,"herramientaId","Primero registrá una herramienta y su conexión.");
        addEmptyHelp(form,"permisoRequeridoId","Creá la capacidad necesaria en Catálogo de capacidades.");
      }
      if (current === "reglas") permissionSelectors(form);
      if (current === "recursos") {
        const input = form.elements.tipo;
        const list = document.createElement("datalist");
        list.id = "resource-types-" + saveId;
        list.innerHTML = [...new Set((data.recursos || []).map(x => x.tipo))].map(type => `<option value="${escape(type)}"></option>`).join("");
        input.setAttribute("list",list.id);
        input.placeholder = "Ej.: documentos, repositorio, espacio";
        input.after(list);
        const ownership = () => {
          form.elements.agentePropietarioId.closest("label").hidden = form.elements.modoComparticion.value !== "INDIVIDUAL";
          form.elements.agentePropietarioId.required = form.elements.modoComparticion.value === "INDIVIDUAL";
          if (form.elements.modoComparticion.value !== "INDIVIDUAL") form.elements.agentePropietarioId.value = "";
        };
        form.elements.modoComparticion.addEventListener("change",ownership);
        ownership();
      }
      if (current === "asignaciones") {
        addEmptyHelp(form,"agenteId","Primero creá un agente desde Agentes.");
        addEmptyHelp(form,"herramientaId","Primero registrá una herramienta.");
      }
      [...form.querySelectorAll(":scope > details")].filter(detail => detail !== extras).forEach(detail => extras.append(detail));
      if (!fields.children.length && extras.children.length === 2) extras.remove();
    }
    function addEmptyHelp(form, name, message) {
      const select = form.elements[name];
      if (!select || select.options.length > 1) return;
      const help = document.createElement("small");
      help.className = "help";
      help.textContent = message;
      select.after(help);
    }
    function permissionSelectors(form) {
      const action = form.elements.accionHerramientaId;
      const allOptions = [...action.options].map(option => ({value:option.value,label:option.textContent}));
      const filter = () => {
        const tool = form.elements.herramientaId.value;
        const previous = action.value;
        action.replaceChildren(...allOptions.filter(option => !option.value || !tool || (data.acciones || []).some(item => item.id === option.value && item.herramientaId === tool)).map(option => new Option(option.label,option.value)));
        action.value = previous;
      };
      const update = () => {
        const selectedAction = (data.acciones || []).find(item => item.id === action.value);
        if (selectedAction) {
          form.elements.herramientaId.value = selectedAction.herramientaId;
          form.elements.permisoId.value = selectedAction.permisoRequeridoId;
        }
        form.elements.permisoId.closest("label").hidden = Boolean(selectedAction);
      };
      form.elements.herramientaId.addEventListener("change", () => { filter(); update(); });
      action.addEventListener("change",update);
      if (!selected) form.elements.nivelAutorizacion.value = "REQUIERE_APROBACION";
      filter();
      update();
    }
    function credentialDestinations(form) {
      let config = {};
      try { config = JSON.parse(form.elements.destinoAutorizado.value); } catch {}
      const label = document.createElement("label");
      label.innerHTML = `Destinos autorizados (una URL HTTPS por línea)<textarea name="allowedOrigins" rows="2" placeholder="https://api.ejemplo.com">${escape((config.origenes || []).join("\n"))}</textarea>`;
      form.querySelector(".capability-fields").append(label);
      form.elements.destinoAutorizado.closest("label").hidden = true;
    }
    function credentialService(form, item) {
      const panel = document.createElement("label");
      panel.innerHTML = 'Servicio<select name="credentialService"><option value="">Otro servicio / configuraci?n manual</option><option value="github">GitHub</option></select>';
      const fields = form.querySelector(".capability-fields");
      fields.before(panel);
      const details = document.createElement("details");
      details.className = "capability-advanced";
      details.innerHTML = '<summary>Opciones de la credencial</summary><div class="capability-fields"></div>';
      fields.after(details);
      for (const name of ["nombre", "tipoCredencial", "referenciaEntorno", "fechaExpiracion", "allowedOrigins"]) {
        details.lastElementChild.append(form.elements[name].closest("label"));
      }
      const help = document.createElement("p");
      help.className = "help";
      help.innerHTML = 'Peg? tu token de GitHub. <a href="https://github.com/settings/personal-access-tokens/new" target="_blank" rel="noopener noreferrer">Crear un token</a>. Seleccion? ?nicamente los repositorios que quer?s autorizar.';
      fields.after(help);
      const origins = JSON.parse(form.elements.destinoAutorizado.value).origenes || [];
      panel.querySelector("select").value = origins.includes("https://github.com") && !item?.proveedorId ? "github" : "";
      const update = (apply) => {
        const github = panel.querySelector("select").value === "github";
        details.open = !github;
        help.hidden = !github;
        if (github && apply) {
          form.elements.nombre.value ||= "GitHub";
          form.elements.tipoCredencial.value = "TOKEN";
          form.elements.allowedOrigins.value = "https://github.com\nhttps://api.github.com";
          form.elements.proveedorId.value = "";
        }
      };
      panel.querySelector("select").onchange = () => update(true);
      update(false);
    }
    async function verifyRepository(url, credentialId, user) {
      const result = await request(base + "/repositorios/probar", "POST", { url, credencialId: credentialId || null, usuarioToken: user });
      if (!result?.exito) throw new Error(result?.mensaje || "No se pudo verificar el acceso al repositorio.");
      return result;
    }
    function connectResource() {
      const editor = host.querySelector(".capability-editor");
      editor.hidden = false;
      host.querySelector(".capability-workspace").classList.add("editing");
      const options = (kind) => (data[kind] || []).filter(x => x.activo !== false)
        .map(x => `<option value="${escape(x.id)}">${escape(x.nombre)}</option>`).join("");
      editor.innerHTML = `<form data-connect-form>
        <div class="capability-toolbar"><strong>Conectar un recurso</strong><button type="button" class="secondary" data-close>Cerrar</button></div>
        <label>Servicio<select name="service"><option value="github">GitHub</option><option value="manual">Otro servicio</option></select></label>
        <div data-github-fields>
          <label>Enlace del repositorio<input name="repository" type="url" required placeholder="https://github.com/organizacion/repositorio" autocomplete="off"></label>
          <label>Acceso<select name="credential"><option value="">Usar un token nuevo</option>${options("credenciales")}</select></label>
          <label data-token>Token de GitHub<input name="token" type="password" required autocomplete="new-password"></label>
          <p class="help" data-token-help><a href="https://github.com/settings/personal-access-tokens/new" target="_blank" rel="noopener noreferrer">Crear un token en GitHub</a>. Eleg? el repositorio y los accesos que necesit?s. El token se guarda mediante el gestor seguro.</p>
          <details class="capability-advanced"><summary>Opciones avanzadas</summary><div class="capability-fields">
            <label>Nombre visible<input name="displayName" placeholder="Se toma del repositorio"></label>
            <label>Entorno de trabajo<select name="environment"><option value="">Configurar despu?s</option>${options("entornos")}</select></label>
          </div></details>
          <p class="help">Registrar el repositorio no concede acceso a los agentes. Despu?s podr?s asignar sus permisos.</p>
        </div>
        <p data-manual hidden>Us? la configuraci?n manual para conectar otros servicios, APIs o servidores MCP.</p>
        <p class="capability-error" role="alert" hidden></p>
        <div class="actions"><button type="submit">Verificar y guardar recurso</button><button type="button" class="secondary" data-close>Cancelar</button></div>
      </form>`;
      const form = editor.querySelector("form");
      const access = document.createElement("details");
      access.className = "capability-advanced";
      access.innerHTML = `<summary>Dar acceso a un agente (opcional)</summary>
        <p class="help">Elegí una acción ya configurada. El permiso se limita a este repositorio. Las demás acciones conservan sus permisos actuales.</p>
        <div class="capability-fields">
          <label>Agente<select name="accessAgent"><option value="">Configurar después</option>${options("agentes")}</select></label>
          <label>Acción<select name="accessAction"><option value="">Seleccionar</option>${(data.acciones || []).filter(x => x.activo !== false && (data.herramientas || []).some(t => t.id === x.herramientaId && t.activo !== false)).map(x => `<option value="${escape(x.id)}">${escape(labelOf("herramientas", x.herramientaId))} / ${escape(x.nombre)} v${escape(x.version)}</option>`).join("")}</select></label>
          <label>Autorización<select name="accessLevel"><option value="REQUIERE_APROBACION">Pedir aprobación antes de ejecutar</option><option value="PERMITIDO">Permitir</option><option value="PROHIBIDO">Prohibir</option></select></label>
        </div>${data.acciones?.length ? "" : '<p class="help">Todavía no hay acciones. Podés registrar el repositorio ahora y configurar sus herramientas después.</p>'}`;
      form.querySelector("[data-github-fields]").append(access);
      let credentialId = crypto.randomUUID();
      const resourceId = crypto.randomUUID();
      let storedCredential = null;
      let storedRepository = null;
      let storedResource = false;
      let assigned = false;
      const permissionId = crypto.randomUUID();
      const close = () => {
        editor.replaceChildren();
        editor.hidden = true;
        host.querySelector(".capability-workspace").classList.remove("editing");
      };
      form.querySelectorAll("[data-close]").forEach(button => button.onclick = close);
      const update = () => {
        const manual = form.elements.service.value === "manual";
        const tokenNeeded = !manual && !form.elements.credential.value && !storedCredential;
        form.querySelector("[data-github-fields]").hidden = manual;
        form.querySelector("[data-manual]").hidden = !manual;
        form.elements.repository.required = !manual;
        form.elements.token.required = tokenNeeded;
        form.querySelector("[data-token]").hidden = !tokenNeeded;
        form.querySelector("[data-token-help]").hidden = !tokenNeeded;
        form.querySelector('[type="submit"]').textContent = manual ? "Abrir configuraci?n manual" : "Verificar y guardar recurso";
        if (!tokenNeeded) form.elements.token.value = "";
      };
      form.elements.service.onchange = update;
      form.elements.credential.onchange = () => {
        storedCredential = null;
        storedRepository = null;
        if (!form.elements.credential.value) credentialId = crypto.randomUUID();
        update();
      };
      form.onsubmit = async event => {
        event.preventDefault();
        if (form.elements.service.value === "manual") {
          administration = true;
          current = "conexiones";
          render();
          edit(null);
          return;
        }
        const button = form.querySelector('[type="submit"]');
        const errorBox = form.querySelector('[role="alert"]');
        button.disabled = true;
        errorBox.hidden = true;
        try {
          const url = new URL(form.elements.repository.value.trim());
          if (url.origin !== "https://github.com" || url.username || url.password || url.search || url.hash
              || !/^\/[A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+\/?$/.test(url.pathname)) {
            throw new Error("Ingres? el enlace del repositorio: https://github.com/organizacion/repositorio");
          }
          const path = url.pathname.replace(/\/$/, "").replace(/\.git$/, "");
          const location = "https://github.com" + path + ".git";
          const name = form.elements.displayName.value.trim() || path.slice(1);
          if ((data.recursos || []).some(x => x.localizador?.replace(/\.git$/, "").replace(/\/$/, "").toLowerCase() === location.replace(/\.git$/, "").toLowerCase())) {
            throw new Error("Este repositorio ya est? registrado. Pod?s editarlo desde Recursos.");
          }
          const agent = form.elements.accessAgent.value;
          const action = (data.acciones || []).find(x => x.id === form.elements.accessAction.value);
          if (Boolean(agent) !== Boolean(action)) throw new Error("Seleccioná agente y acción juntos, o dejá ambos vacíos para configurar el acceso después.");
          if (action?.requiereEntorno && !form.elements.environment.value) throw new Error("La acción elegida necesita un entorno. Seleccionalo en Opciones avanzadas.");
          const level = form.elements.accessLevel.value;
          form.querySelectorAll("input,select,button[data-close]").forEach(input => input.disabled = true);
          let credential = storedCredential || form.elements.credential.value;
          if (!credential) {
            await request(base + "/credenciales/" + credentialId, "PUT", {
              version: 0, activo: true, nombre: "GitHub ? " + name, tipoCredencial: "TOKEN",
              proveedorId: null, secreto: form.elements.token.value, referenciaEntorno: null,
              fechaExpiracion: null, destinoAutorizado: JSON.stringify({ origenes: ["https://github.com", "https://api.github.com"] })
            });
            storedCredential = credentialId;
            storedRepository = location;
            credential = credentialId;
            form.elements.token.value = "";
            form.elements.credential.add(new Option("Credencial guardada: " + name, credentialId));
            form.elements.credential.value = credentialId;
            update();
          }
          if (storedRepository && storedRepository !== location) throw new Error("La credencial ya se guard? para el repositorio anterior. Volv? a ese enlace o cerr? el asistente para reutilizarla desde Credenciales.");
          button.textContent = "Verificando acceso...";
          await verifyRepository(location, credential, "x-access-token");
          const environment = form.elements.environment.value || null;
          if (!storedResource) await request(route("RecursoTrabajo") + "/" + officeId + "/" + resourceId, "PUT", {
            revision: 0, activo: true, datos: {
              codigo: "github-" + resourceId, nombre: name, descripcion: null, tipo: "REPOSITORIO",
              localizador: location, credencialId: credential, entornoEjecucionId: environment,
              modoComparticion: environment ? "COMPARTIDO" : null, agentePropietarioId: null,
              configuracion: JSON.stringify({ protocolo: "GIT_HTTPS", usuarioToken: "x-access-token" })
            }
          });
          if (!alive()) return;
          storedResource = true;
          if (action) {
            if (!assigned) {
              await request(base + "/asignaciones", "PUT", { agenteId: agent, herramientaId: action.herramientaId, activo: true });
              assigned = true;
            }
            await request(base + "/permisos/" + permissionId, "PUT", {
              version: 0, activo: true, agenteId: agent, permisoId: action.permisoRequeridoId,
              herramientaId: action.herramientaId, accionHerramientaId: action.id, recursoId: resourceId,
              entornoId: environment, nivelAutorizacion: level, restricciones: "{}", vigenteDesde: null, vigenteHasta: null
            });
          }
          current = "recursos";
          await load();
          notice(action ? "Lectura verificada. Repositorio y permiso del agente guardados." : "Repositorio guardado con acceso de lectura verificado. Configura los permisos de los agentes para utilizarlo.");
        } catch (error) {
          errorBox.textContent = (storedResource ? "El repositorio ya se guard?. Reintent? para completar el acceso del agente. " : storedCredential ? "La credencial quedo guardada. Podes seleccionar otra o ingresar un token nuevo. " : "") + error.message;
          errorBox.hidden = false;
        } finally {
          button.disabled = false;
          form.querySelectorAll("input,select,button[data-close]").forEach(input => input.disabled = false);
          if (storedResource) form.querySelectorAll("input,select").forEach(input => input.disabled = true);
          button.textContent = "Verificar y guardar recurso";
        }
      };
      form.elements.repository.focus();
    }
    function resourceConnection(form) {
      let config = {};
      try { config = JSON.parse(form.elements.configuracion.value); } catch {}
      const panel = document.createElement("div");
      panel.className = "capability-fields";
      panel.innerHTML = `<label>Protocolo del recurso<select name="resourceProtocol"><option value="">Configuración del recurso</option><option value="GIT_HTTPS" ${config.protocolo === "GIT_HTTPS" ? "selected" : ""}>Git por HTTPS</option></select></label><label data-git-user>Usuario para autenticar el token<input name="gitUser" value="${escape(config.usuarioToken || "")}" placeholder="Usuario indicado por el proveedor"></label>`;
      form.querySelector(".capability-fields").after(panel);
      const update = () => panel.querySelector("[data-git-user]").hidden = form.elements.resourceProtocol.value !== "GIT_HTTPS";
      form.elements.resourceProtocol.onchange = update;
      update();
    }
    function dockerAction(form, item) {
      if (item?.id) return;
      const panel = document.createElement("section");
      form.querySelector(".capability-fields").after(panel);
      const update = () => {
        const tool = (data.herramientas || []).find(x => x.id === form.elements.herramientaId.value);
        const connection = (data.conexiones || []).find(x => x.id === tool?.conexionId);
        panel.replaceChildren();
        if (connection?.tipoAdaptador !== "DOCKER") return;
        panel.innerHTML = `<label>Qué hará la acción<select data-worker-op>${Object.entries({leer:"Leer un archivo",listar:"Listar archivos",escribir:"Escribir un archivo",ejecutar:"Ejecutar un comando",git_clonar:"Clonar un repositorio",git_actualizar:"Obtener cambios del repositorio",git_publicar:"Publicar una rama"}).map(([value,label]) => `<option value="${value}">${label}</option>`).join("")}</select></label>
          <div class="capability-fields"><label>Espacio de trabajo de referencia<select data-workspace-type><option value="">Seleccionar espacio</option>${(data.recursos || []).filter(resource => resource.activo !== false && resource.modoComparticion).map(resource => `<option value="${escape(resource.tipo)}">${escape(resource.nombre)}</option>`).join("")}</select></label><label>Repositorio de referencia (para Git)<select data-repo-type><option value="">Seleccionar repositorio</option>${(data.recursos || []).filter(resource => { try { return resource.activo !== false && JSON.parse(resource.configuracion).protocolo === "GIT_HTTPS"; } catch { return false; } }).map(resource => `<option value="${escape(resource.tipo)}">${escape(resource.nombre)}</option>`).join("")}</select></label><label>Moneda<input data-worker-currency placeholder="USD"></label><label>Costo maximo de la accion<input data-worker-cost type="number" min="0" step="0.000001" value="0"></label></div>
          <button type="button" class="secondary" data-worker-contract>Completar datos de la acción</button><p class="help">Los recursos de referencia definen los tipos compatibles; no conceden acceso. Si no aparecen opciones, registrá primero los recursos. Revisá la capacidad y los límites antes de guardar.</p>`;
        panel.querySelector("[data-worker-contract]").onclick = () => {
          const operation = panel.querySelector("[data-worker-op]").value;
          const type = panel.querySelector("[data-workspace-type]").value.trim();
          const remoteType = panel.querySelector("[data-repo-type]").value.trim();
          const currency = panel.querySelector("[data-worker-currency]").value.trim();
          const remote = operation.startsWith("git_");
          if (!type || !currency || (remote && !remoteType)) { notice("Seleccioná los recursos de referencia y completá la moneda.", true); return; }
          const write = !["leer", "listar"].includes(operation);
          const properties = { recursoId: { type: "string" } };
          const required = ["recursoId"];
          if (["leer", "listar", "escribir"].includes(operation)) properties.ruta = { type: "string" };
          if (["leer", "escribir"].includes(operation)) required.push("ruta");
          if (operation === "escribir") { properties.contenido = { type: "string" }; required.push("contenido"); }
          if (operation === "ejecutar") { properties.argumentos = { type: "array", items: { type: "string" } }; required.push("argumentos"); }
          if (operation === "ejecutar" || remote) properties.directorio = { type: "string" };
          if (remote) { properties.repositorioId = { type: "string" }; required.push("repositorioId"); }
          if (["git_actualizar", "git_publicar"].includes(operation)) { properties.rama = { type: "string" }; required.push("rama"); }
          const roles = { espacio: { tipos: [type], modoAcceso: write ? "LECTURA_ESCRITURA" : "LECTURA" } };
          if (remote) roles.repositorio = { tipos: [remoteType], modoAcceso: operation === "git_publicar" ? "LECTURA_ESCRITURA" : "LECTURA" };
          form.elements.configuracionOperacion.value = JSON.stringify({ operacion: operation, costoMaximo: Number(panel.querySelector("[data-worker-cost]").value), moneda: currency });
          form.elements.esquemaEntrada.value = JSON.stringify({ type: "object", properties, required, additionalProperties: false });
          form.elements.esquemaSalida.value = JSON.stringify({ type: "object" });
          form.elements.rolesRecursos.value = JSON.stringify(roles);
          form.elements.requiereEntorno.checked = true;
          form.elements.requiereRecurso.checked = true;
          form.elements.claseEfecto.value = operation === "git_publicar" ? "PUBLICACION" : operation === "ejecutar" ? "EJECUCION" : write ? "ESCRITURA" : "LECTURA";
          form.elements.modoIdempotencia.value = "CONTROL_LOCAL";
          form.elements.nombre.value ||= panel.querySelector("[data-worker-op]").selectedOptions[0].textContent;
          form.elements.descripcion.value ||= form.elements.nombre.value;
          notice("Contrato preparado. Revisa los limites y guarda la accion.");
        };
      };
      form.elements.herramientaId.addEventListener("change", update);
      update();
    }
    function environmentAssistant(form, item, saveId) {
      const fields = form.querySelector(".capability-fields");
      const advanced = document.createElement("details");
      advanced.className = "capability-advanced";
      advanced.innerHTML = '<summary>Opciones avanzadas</summary><div data-environment-options></div>';
      const container = advanced.lastElementChild;
      const existing = [...form.children].filter(node => node !== form.firstElementChild && !node.matches(".actions,.capability-error"));
      fields.before(advanced);
      existing.forEach(node => container.append(node));
      const panel = document.createElement("div");
      panel.className = "capability-fields";
      const profiles = data.perfilesEntorno || [];
      panel.innerHTML = `<label>Entorno disponible<select name="environmentProfile"><option value="">${item ? "Configuración guardada" : "Seleccioná un entorno"}</option>${profiles.map(profile => `<option value="${escape(profile.id)}">${escape(profile.nombre)}</option>`).join("")}<option value="manual">Configuración manual</option></select></label>
        <label class="environment-persistence"><input name="keepFiles" type="checkbox" role="switch"> Conservar archivos entre ejecuciones</label>`;
      advanced.before(panel);
      panel.prepend(form.elements.nombre.closest("label"));
      const hint = document.createElement("p");
      hint.className = "help";
      hint.textContent = profiles.length ? "Los límites se completan desde el perfil del servidor. Los permisos de cada agente se configuran por separado." : "No hay perfiles publicados por el servidor. Podés usar la configuración manual.";
      advanced.before(hint);
      form.elements.nombre.placeholder = "Mi espacio de trabajo";
      const sync = () => form.elements.keepFiles.checked = form.elements.modoPersistencia.value === "REANUDABLE";
      form.elements.keepFiles.onchange = () => {
        form.elements.modoPersistencia.value = form.elements.keepFiles.checked ? "REANUDABLE" : "EFIMERO";
      };
      form.elements.modoPersistencia.addEventListener("change", sync);
      form.elements.environmentProfile.onchange = () => {
        const selectedProfile = profiles.find(profile => profile.id === form.elements.environmentProfile.value);
        advanced.open = form.elements.environmentProfile.value === "manual";
        if (!selectedProfile) return;
        const name = form.elements.nombre.value;
        const code = form.elements.codigo.value;
        for (const field of schemas.entornos.fields) {
          const value = selectedProfile.datos[field.name];
          if (value !== undefined) form.elements[field.name].value = value ?? "";
        }
        form.elements.nombre.value = name || selectedProfile.nombre;
        form.elements.codigo.value = code || "espacio-" + saveId;
        form.elements.tipoAdaptador.dispatchEvent(new Event("change"));
        sync();
      };
      if (!item) {
        form.elements.codigo.value = "espacio-" + saveId;
        form.elements.environmentProfile.required = true;
        if (profiles.length === 1) {
          form.elements.environmentProfile.value = profiles[0].id;
          form.elements.environmentProfile.dispatchEvent(new Event("change"));
          form.elements.nombre.value = "";
        }
      }
      sync();
    }
    function dockerEnvironment(form, item) {
      const panel = document.createElement("section");
      form.querySelector(".capability-fields").after(panel);
      const update = () => {
        panel.replaceChildren();
        if (form.elements.tipoAdaptador.value !== "DOCKER") return;
        let config = {}, policy = {};
        try { config = JSON.parse(form.elements.configuracion.value); } catch {}
        try { policy = JSON.parse(form.elements.politicaOperaciones.value); } catch {}
        panel.innerHTML = `<p class="help">Contenedores sin red ni carpetas del servidor. Cada recurso necesita su propio permiso. La imagen debe estar autorizada por el administrador del servidor.</p>
          <label>Imagen autorizada (sha256)<input name="dockerImage" required value="${escape(config.imagen || "")}" placeholder="sha256:..."></label>
          <fieldset><legend>Acciones disponibles en este entorno</legend>${[["leer", "Leer archivos"], ["listar", "Listar archivos"], ["escribir", "Escribir archivos"], ["ejecutar", "Ejecutar comandos"], ["git_clonar", "Clonar repositorio"], ["git_actualizar", "Obtener cambios Git"], ["git_publicar", "Publicar rama Git"]].map(([v, label]) => `<label><input type="checkbox" data-docker-action value="${v}" ${(policy.acciones || []).includes(v) ? "checked" : ""}>${label}</label>`).join("")}</fieldset>
          <div class="capability-fields"><label>Peticiones maximas por operacion Git<input name="dockerGitRequests" type="number" min="0" value="${escape(config.maxSolicitudesGit || 0)}"></label><label>Bytes maximos por peticion Git<input name="dockerGitBytes" type="number" min="0" value="${escape(config.maxBytesGit || 0)}"></label></div>
          <label>Comandos autorizados (uno por linea)<textarea name="dockerCommands" rows="3" placeholder="/bin/sh\ngit\ndotnet">${escape((policy.comandos || []).join("\n"))}</textarea></label>
          <p class="help">Autorizar un interprete como /bin/sh permite comandos arbitrarios dentro del contenedor. Los limites de CPU, memoria, procesos y permisos de recursos siguen aplicandose.</p>`;
      };
      form.elements.tipoAdaptador.addEventListener("change", update);
      update();
    }
    function externalConnection(form, item) {
      const panel = document.createElement("section");
      panel.className = "capability-external";
      form.querySelector(".capability-fields").after(panel);
      const update = () => {
        const external = ["REST", "MCP_HTTP"].includes(form.elements.tipoAdaptador.value);
        panel.hidden = !external;
        if (!external) { panel.replaceChildren(); return; }
        let config = {};
        try { config = JSON.parse(item?.configuracion || "{}"); } catch {}
        panel.innerHTML = `<p class="help">Solo HTTPS publico. No se siguen redirecciones ni se accede a la red local. Guarda la conexion antes de descubrir operaciones.</p><div class="capability-fields">
          <label>URL base o endpoint MCP<input type="url" name="externalUrl" required value="${escape(config.urlBase || "")}" placeholder="https://servicio.example/api"></label>
          <label>Autenticacion<select name="externalAuth"><option value="NINGUNA">Sin autenticacion</option><option value="BEARER">Token Bearer</option><option value="CABECERA">Cabecera de API</option></select></label>
          <label>Nombre de cabecera (solo API)<input name="externalHeader" value="${escape(config.cabeceraCredencial || "")}" placeholder="X-Api-Key"></label>
          <label>Tiempo maximo (segundos)<input name="externalTimeout" type="number" min="1" required value="${escape(config.timeoutSegundos || "")}"></label>
          <label>Respuesta o catalogo maximo (bytes)<input name="externalBytes" type="number" min="1" required value="${escape(config.maxRespuestaBytes || "")}"></label>
          <label>Paginas maximas de descubrimiento<input name="externalPages" type="number" min="1" required value="${escape(config.maxPaginas || "")}"></label>
          </div><p class="help">La credencial se elige arriba. En sus destinos autorizados usa {"origenes":["https://servicio.example"]}. Los secretos nunca van en la URL.</p>`;
        form.elements.externalAuth.value = config.autenticacion || "NINGUNA";
      };
      form.elements.tipoAdaptador.addEventListener("change", update);
      update();
      if (!item?.id || !["REST", "MCP_HTTP"].includes(item.tipoAdaptador)) return;
      const discover = document.createElement("section");
      discover.className = "capability-discovery";
      form.after(discover);
      discover.innerHTML = `<p class="help">Descubrimiento sobre la conexion guardada. Revisa cada contrato, vincula todos sus destinos a recursos y define costo, limites y permisos. No se crean ni asignan acciones automaticamente.</p>
        <label>Herramienta de destino<select data-target><option value="">Selecciona</option>${(data.herramientas || []).filter(h => h.conexionId === item.id && h.activo).map(h => `<option value="${escape(h.id)}">${escape(h.nombre)}</option>`).join("")}</select></label>
        ${item.tipoAdaptador === "REST" ? '<label>Especificacion OpenAPI 3.0 / 3.1 (JSON)<textarea data-openapi rows="5" spellcheck="false"></textarea></label><input data-file type="file" accept=".json,application/json">' : ""}
        <button type="button" class="secondary" data-discover>${item.tipoAdaptador === "REST" ? "Revisar OpenAPI" : "Descubrir herramientas MCP"}</button><div data-discovered></div>`;
      discover.querySelector("[data-file]")?.addEventListener("change", async e => {
        const file = e.target.files[0];
        if (!file) return;
        const limit = JSON.parse(item.configuracion).maxRespuestaBytes;
        if (file.size > limit) { notice("El archivo supera el limite de la conexion.", true); return; }
        discover.querySelector("[data-openapi]").value = await file.text();
      });
      discover.querySelector("[data-discover]").onclick = async e => {
        e.target.disabled = true;
        try {
          const target = discover.querySelector("[data-target]").value;
          if (!target) throw new Error("Crea y selecciona una herramienta vinculada a esta conexion.");
          const path = route("IntegracionesHerramientas") + "/" + officeId + "/" + item.id;
          const operations = await request(path + (item.tipoAdaptador === "REST" ? "/openapi" : "/descubrir"), "POST",
            item.tipoAdaptador === "REST" ? { documento: discover.querySelector("[data-openapi]").value } : {});
          if (!alive()) return;
          const list = discover.querySelector("[data-discovered]");
          list.innerHTML = operations.map((op, i) => `<button type="button" class="secondary capability-row" data-import="${i}" ${op.incompatibilidad ? "disabled" : ""}><span>${escape(op.nombre)}</span><small>${escape(op.incompatibilidad || "Revisar contrato")}</small></button>`).join("") || '<p>No hay operaciones.</p>';
          list.querySelectorAll("[data-import]").forEach(button => button.onclick = () => {
            const op = operations[Number(button.dataset.import)];
            const config = JSON.parse(op.configuracionOperacion);
            const roles = {};
            for (const binding of Object.values(config.argumentos)) {
              if (binding.origen === "RECURSO") roles[binding.nombre] = { tipos: ["recurso"], modoAcceso: "LECTURA_ESCRITURA" };
            }
            const version = Math.max(0, ...(data.acciones || []).filter(a => a.herramientaId === target && a.codigo === op.codigo).map(a => a.version)) + 1;
            current = "acciones";
            render();
            edit({ ...op, herramientaId: target, version, revision: 0, modoIdempotencia: "SIN_GARANTIA",
              requiereRecurso: Object.keys(roles).length > 0, rolesRecursos: JSON.stringify(roles) });
          });
        } catch (error) { notice(error.message, true); }
        finally { e.target.disabled = false; }
      };
    }
    function externalOperation(form, item) {
      const help = document.createElement("p");
      help.className = "help";
      help.textContent = "REST / MCP: revisa Operacion del adaptador. Cada argumento usa PARAMETRO (dato del modelo), RECURSO (rol autorizado, campo JSON Pointer opcional) o CONSTANTE. Los identificadores de cuentas, repositorios y destinos deben venir de RECURSO. Configura costoMaximo y moneda; se reserva y contabiliza ese importe conservador. Crear una version no reemplaza las asignaciones ni los permisos de la anterior.";
      const guide = document.createElement("details");
      guide.className = "capability-advanced";
      guide.innerHTML = "<summary>Ayuda del contrato REST / MCP</summary>";
      guide.append(help);
      form.querySelector(".capability-advanced")?.append(guide);
    }
    host.innerHTML = '<p class="empty">Cargando capacidades...</p>';
    try {
      await load();
    } catch (error) {
      if (alive()) host.innerHTML = `<p class="empty">${escape(error.message)}</p>`;
    }
  };
})();
