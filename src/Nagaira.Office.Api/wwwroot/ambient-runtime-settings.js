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
    oficina.push(
        { nombre: "Reproducción", bloque: "reproduccion", campos: [
            ["ventanaEstimacionMilisegundos", "Ventana de estimación (ms)", "Ventana para estimar la cadencia y suavizar la velocidad. No puede superar el historial."],
            ["toleranciaJitter", "Margen de irregularidad", "Multiplicador no negativo de la desviaci\u00f3n de los intervalos de recepción.", "decimal"],
            ["correccionMaximaVelocidad", "Corrección máxima de velocidad", "Fracción desde cero hasta menos de uno. Cero mantiene velocidad normal sin corrección.", "decimal"],
            ["umbralCorreccionMilisegundos", "Umbral de corrección (ms)", "Desviación tolerada del búfer antes de corregir. Debe ser positivo y no superar el historial."]
        ] },
        { nombre: "Recursos gráficos", bloque: "recursosGraficos", campos: [
            ["maxBytesCache", "Caché decodificada inactiva (bytes)", "Presupuesto estimado compartido por modelos y entornos reutilizables. Los recursos de la escena en uso se liberan al dejar de necesitarlos y no están sujetos a expulsión."],
            ["maxDescargasConcurrentes", "Descargas simultáneas", "Cantidad máxima de descargas al abrir una oficina."],
            ["maxDecodificacionesConcurrentes", "Decodificaciones simultáneas", "Cantidad máxima de trabajos de decodificación gráfica al preparar la escena."]
        ] }
    );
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

        async function cargar(verificacion) {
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
                if (verificacion) {
                    const guardado = verificacion.alcance === "oficina" ? estado.oficina.configuracion : global?.[verificacion.alcance];
                    if (!coincide(verificacion.valores, guardado)) {
                        throw new Error("La lectura posterior no coincide con los par\u00e1metros enviados. Revisa la configuraci\u00f3n guardada antes de continuar.");
                    }
                }
                borradores.oficina = structuredClone(estado.oficina.configuracion ?? {});
                borradores.plantilla = structuredClone(global?.plantilla ?? {});
                borradores.anfitrion = structuredClone(global?.anfitrion ?? {});
                pintar();
            } catch (error) {
                if (verificacion) throw error;
                if (vigente()) host.textContent = error.message;
            }
        }

        function coincide(esperado, guardado) {
            if (esperado === null || esperado === undefined) return guardado === null || guardado === undefined;
            if (typeof esperado !== "object") return esperado === guardado;
            return guardado !== null && typeof guardado === "object"
                && Object.entries(esperado).every(([campo, valor]) => coincide(valor, guardado[campo]));
        }

        function pintar() {
            if (!vigente()) return;
            const editable = alcance === "oficina" ? estado.puedeEditar : estado.administrador;
            const configurado = alcance === "oficina" ? estado.oficina.configuracion : global?.[alcance];
            const limites = alcance === "oficina" ? estado.oficina.ambiente : global?.ambiente;
            const alcances = [["oficina", "Esta oficina"]];
            if (estado.administrador) alcances.push(["plantilla", "Plantilla de oficinas"], ["anfitrion", "Anfitri\u00f3n"]);
            const seleccionado = grupos()[grupo];
            const bloque = seleccionado.bloque;
            const habilitado = !bloque || Boolean(borradores[alcance][bloque]);
            const campos = bloque ? borradores[alcance][bloque] ?? {} : borradores[alcance];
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
                        ${bloque ? `<label><input type="checkbox" data-enabled ${habilitado ? "checked" : ""} ${!editable || ocupado ? "disabled" : ""}>Usar configuración de ${seleccionado.nombre.toLowerCase()}</label><p>${habilitado ? "Completa todos los parámetros del bloque." : "Modo compatible: velocidad normal y sin retención de recursos decodificados entre escenas."}</p>` : ""}
                        ${seleccionado.campos.map(([key, label, ayuda, tipo]) => `
                            <label for="ambient-${key}">${label}
                                <input id="ambient-${key}" name="${key}" type="number" step="${tipo === "decimal" ? "any" : "1"}" required
                                    value="${escapar(campos[key])}" aria-describedby="help-${key}" ${!editable || ocupado || !habilitado ? "disabled" : ""}>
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
            host.querySelectorAll('input[type="number"]').forEach(input => {
                input.oninput = () => { campos[input.name] = input.value; };
            });
            const activar = host.querySelector('[data-enabled]');
            if (activar) activar.onchange = () => {
                borradores[alcance][bloque] = activar.checked ? {} : null;
                pintar();
            };
            host.querySelector('form').onsubmit = event => {
                event.preventDefault();
                if (editable && !ocupado) void guardar();
            };
            host.querySelector('[data-save]').onclick = guardar;
            host.querySelector('[data-cancel]').onclick = () => cargar();
            const copiar = host.querySelector('[data-template]');
            if (copiar) {
                copiar.disabled = ocupado;
                copiar.onclick = () => {
                    borradores.oficina = structuredClone(estado.oficina.plantilla);
                    pintar();
                };
            }
        }

        async function guardar() {
            if (ocupado) return;
            const valores = {};
            for (const [indice, seccion] of grupos().entries()) {
                const origen = seccion.bloque ? borradores[alcance][seccion.bloque] : borradores[alcance];
                if (seccion.bloque && !origen) {
                    valores[seccion.bloque] = null;
                    continue;
                }
                const destino = seccion.bloque ? valores[seccion.bloque] = {} : valores;
                for (const [key, label, , tipo] of seccion.campos) {
                    const entrada = origen[key];
                    const numero = Number(entrada);
                    if (entrada === undefined || entrada === null || entrada === "" || !Number.isFinite(numero)
                        || (tipo !== "decimal" && !Number.isSafeInteger(numero))) {
                        grupo = indice;
                        pintar();
                        host.querySelector(`[name="${key}"]`).focus();
                        host.querySelector('[role="status"]').textContent = `Completa ${label} con un valor válido.`;
                        return;
                    }
                    destino[key] = numero;
                }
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
                await cargar({ alcance, valores });
                if (vigente()) await notice(estado.motorHabilitado ? 'Configuraci\u00f3n guardada y verificada. El anfitri\u00f3n revisar\u00e1 las sesiones afectadas.' : 'Configuraci\u00f3n guardada. El nuevo motor permanece sin activar.');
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
