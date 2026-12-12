(() => {
    "use strict";

    let montaje = 0;
    const escapar = value => String(value ?? "").replace(/[&<>"']/g, character => ({
        "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;"
    })[character]);
    const oficina = [
        { nombre: "Simulaci\u00f3n", campos: [
            ["intervaloPlanificadorMilisegundos", "Paso del planificador (ms)", "Cadencia del motor de dominio, independiente del sondeo HTTP."],
            ["intervaloEstadoAgentesMilisegundos", "Actualizar estado de agentes (ms)", "Lectura del trabajo real. No inicia ejecuciones de IA."]
        ] },
        { nombre: "Entrega de cuadros", campos: [
            ["intervaloPublicacionMilisegundos", "Publicar cuadros (ms)", "No puede ser menor que el intervalo del planificador."],
            ["intervaloSondeoMilisegundos", "Sondeo del navegador (ms)", "Debe renovar la observaci\u00f3n antes de la desconexi\u00f3n."],
            ["historialCuadrosMilisegundos", "Cobertura del historial (ms)", "Ventana temporal disponible para recuperar cuadros."],
            ["maxCuadrosRetenidos", "Capacidad de cuadros", "Debe cubrir el historial con la cadencia de publicaci\u00f3n configurada."]
        ] },
        { nombre: "Persistencia", campos: [
            ["intervaloCheckpointMilisegundos", "Guardar checkpoint (ms)", "Intervalo para conservar personajes y reservas de forma coherente."],
            ["maxAntiguedadCheckpointMilisegundos", "Antig\u00fcedad m\u00e1xima (ms)", "Debe ser menor que la vigencia de las reservas."],
            ["reintentoInicialMilisegundos", "Primer reintento (ms)", "Espera inicial tras un fallo transitorio de persistencia."],
            ["reintentoMaximoMilisegundos", "Espera m\u00e1xima (ms)", "Tope del retroceso progresivo; no puede ser menor que el inicial."],
            ["factorReintento", "Factor de reintento", "Multiplicador mayor que uno. No modifica los tiempos de espera de PostgreSQL.", "decimal"]
        ] },
        { nombre: "Capacidad y retenci\u00f3n", campos: [
            ["maxComandosPendientes", "Comandos pendientes", "Capacidad por oficina, dentro de la capacidad total del anfitri\u00f3n."],
            ["maxBytesCuadros", "Memoria de cuadros (bytes)", "Presupuesto del contenido serializado por oficina; no incluye otras estructuras del proceso."],
            ["retencionDetalleComandosSegundos", "Retener detalles (s)", "Se depuran detalles de comandos resueltos. Se conserva su identidad, estado, causa e historial."]
        ] }
    ];
    const anfitrion = [
        { nombre: "Capacidad", campos: [
            ["maxOficinasActivas", "Oficinas activas", "Capacidad del \u00fanico anfitri\u00f3n ambiental."],
            ["maxOficinasConcurrentes", "Oficinas simult\u00e1neas", "No puede superar la capacidad de oficinas activas."],
            ["maxComandosPendientesTotal", "Comandos pendientes totales", "Capacidad compartida por todas las oficinas."],
            ["maxBytesCuadrosTotal", "Memoria total de cuadros (bytes)", "Debe admitir cada configuraci\u00f3n de oficina."]
        ] },
        { nombre: "Mantenimiento", campos: [
            ["intervaloDepuracionMilisegundos", "Intervalo de depuraci\u00f3n (ms)", "Frecuencia para revisar detalles cuyo plazo haya vencido."],
            ["tamanoLoteDepuracion", "Comandos por lote", "Cantidad de detalles depurados por operaci\u00f3n. Los registros no se eliminan."],
            ["tiempoMaximoCierreMilisegundos", "Cierre del anfitri\u00f3n (ms)", "Plazo para completar checkpoints durante un cierre ordenado."]
        ] }
    ];

    window.openAmbientRuntime = async ({ officeId, host, request, notice, isCurrent }) => {
        const turno = ++montaje;
        const vigente = () => turno === montaje && host.isConnected && isCurrent();
        let estado;
        let global;
        let alcance = "oficina";
        let grupo = 0;
        let ocupado = false;
        const borradores = {};
        const grupos = () => alcance === "anfitrion" ? anfitrion : oficina;

        async function cargar() {
            host.textContent = "Cargando configuraci\u00f3n ambiental\u2026";
            try {
                const recibido = await request(`/api/comportamiento/${officeId}/runtime`);
                if (!vigente()) return;
                estado = recibido;
                if (!estado.esquemaDisponible) {
                    host.innerHTML = '<section class="ambient-runtime"><h3>Motor preparado, sin activar</h3><p>La administraci\u00f3n requiere aplicar V028 con autorizaci\u00f3n. El motor actual contin\u00faa operativo.</p></section>';
                    return;
                }
                if (estado.administrador) {
                    global = await request('/api/comportamiento/runtime/global');
                    if (!vigente()) return;
                }
                borradores.oficina = { ...estado.oficina.configuracion };
                borradores.plantilla = { ...global?.plantilla };
                borradores.anfitrion = { ...global?.anfitrion };
                pintar();
            } catch (error) {
                if (vigente()) host.textContent = error.message;
            }
        }

        function pintar() {
            if (!vigente()) return;
            const editable = alcance === "oficina" ? estado.puedeEditar : estado.administrador;
            const configurado = alcance === "oficina" ? estado.oficina.configuracion : global?.[alcance];
            const limites = alcance === "oficina" ? estado.oficina.ambiente : global?.ambiente;
            const alcances = [["oficina", "Esta oficina"]];
            if (estado.administrador) alcances.push(["plantilla", "Plantilla de oficinas"], ["anfitrion", "Anfitri\u00f3n"]);
            host.innerHTML = `
                <section class="ambient-runtime" aria-label="Configuraci\u00f3n del nuevo motor ambiental">
                    <header class="ambient-runtime-heading">
                        <div><h3>Nuevo motor ambiental</h3><p>${estado.motorHabilitado ? (estado.anfitrionPreparado ? "Anfitri\u00f3n preparado" : "Anfitri\u00f3n en recuperaci\u00f3n") : "Sin activar"} \u00b7 ${configurado ? "Configurado" : "Pendiente de configurar"}</p></div>
                        <div class="ambient-runtime-actions">
                            <button type="button" data-save ${!editable || ocupado ? "disabled" : ""}>Guardar</button>
                            <button type="button" data-cancel ${ocupado ? "disabled" : ""}>Cancelar</button>
                        </div>
                    </header>
                    <nav class="ambient-runtime-scopes" aria-label="Alcance">
                        ${alcances.map(([id, label]) => `<button type="button" data-scope="${id}" aria-pressed="${alcance === id}" ${ocupado ? "disabled" : ""}>${label}</button>`).join("")}
                    </nav>
                    <p class="ambient-runtime-note">${alcance === "plantilla"
                        ? "La plantilla se copiar\u00e1 a oficinas nuevas. No modifica las existentes."
                        : "Guardar estos par\u00e1metros no activa ni reemplaza el motor actual."}</p>
                    ${alcance !== "anfitrion" ? `<p>Reservas: ${escapar(limites.reservaSegundos)} s \u00b7 Desconexi\u00f3n: ${escapar(limites.desconexionSegundos)} s</p>` : ""}
                    ${alcance === "oficina" && estado.oficina.plantilla && editable ? '<button type="button" data-template>Copiar plantilla al formulario</button>' : ""}
                    <nav class="ambient-runtime-groups" aria-label="Responsabilidad">
                        ${grupos().map((item, index) => `<button type="button" data-group="${index}" aria-pressed="${grupo === index}" ${ocupado ? "disabled" : ""}>${item.nombre}</button>`).join("")}
                    </nav>
                    <form class="ambient-runtime-fields" novalidate>
                        ${grupos()[grupo].campos.map(([key, label, ayuda, tipo]) => `
                            <label for="ambient-${key}">${label}
                                <input id="ambient-${key}" name="${key}" type="number" step="${tipo === "decimal" ? "any" : "1"}" required
                                    value="${escapar(borradores[alcance][key])}" aria-describedby="help-${key}" ${!editable || ocupado ? "disabled" : ""}>
                                <small id="help-${key}">${ayuda}</small>
                            </label>`).join("")}
                    </form>
                    <p role="status" class="ambient-runtime-status" aria-live="polite"></p>
                </section>`;
            host.querySelectorAll('[data-scope]').forEach(button => {
                button.onclick = () => {
                    alcance = button.dataset.scope;
                    grupo = 0;
                    pintar();
                };
            });
            host.querySelectorAll('[data-group]').forEach(button => {
                button.onclick = () => {
                    grupo = Number(button.dataset.group);
                    pintar();
                };
            });
            host.querySelectorAll('input').forEach(input => {
                input.oninput = () => { borradores[alcance][input.name] = input.value; };
            });
            host.querySelector('form').onsubmit = event => {
                event.preventDefault();
                if (editable && !ocupado) void guardar();
            };
            host.querySelector('[data-save]').onclick = guardar;
            host.querySelector('[data-cancel]').onclick = cargar;
            const copiar = host.querySelector('[data-template]');
            if (copiar) {
                copiar.disabled = ocupado;
                copiar.onclick = () => {
                    borradores.oficina = { ...estado.oficina.plantilla };
                    pintar();
                };
            }
        }

        async function guardar() {
            if (ocupado) return;
            const valores = {};
            for (const [key, label, , tipo] of grupos().flatMap(item => item.campos)) {
                const entrada = borradores[alcance][key];
                const numero = Number(entrada);
                if (entrada === undefined || entrada === null || entrada === "" || !Number.isFinite(numero)
                    || (tipo !== "decimal" && !Number.isSafeInteger(numero))) {
                    grupo = grupos().findIndex(item => item.campos.some(campo => campo[0] === key));
                    pintar();
                    host.querySelector(`[name="${key}"]`).focus();
                    host.querySelector('[role="status"]').textContent = `Completa ${label} con un valor v\u00e1lido.`;
                    return;
                }
                valores[key] = numero;
            }
            ocupado = true;
            pintar();
            try {
                if (alcance === "oficina") {
                    await request(`/api/comportamiento/${officeId}/runtime`, "PUT", {
                        version: estado.oficina.version,
                        versionGlobal: estado.oficina.versionGlobal,
                        configuracion: valores
                    });
                } else {
                    await request('/api/comportamiento/runtime/global', "PUT", {
                        version: global.version,
                        plantilla: alcance === "plantilla" ? valores : global.plantilla,
                        anfitrion: alcance === "anfitrion" ? valores : global.anfitrion
                    });
                }
                if (!vigente()) return;
                ocupado = false;
                if (alcance === "oficina" && estado.motorHabilitado) {
                    window.parent.postMessage({ type: "nagaira-behavior-saved", officeId }, location.origin);
                }
                await cargar();
                if (vigente()) await notice(estado.motorHabilitado ? 'Configuraci\u00f3n guardada. El anfitri\u00f3n revisar\u00e1 las sesiones afectadas.' : 'Configuraci\u00f3n guardada. El nuevo motor permanece sin activar.');
            } catch (error) {
                if (!vigente()) return;
                ocupado = false;
                pintar();
                host.querySelector('[role="status"]').textContent = error.message;
            }
        }

        await cargar();
    };
})();
