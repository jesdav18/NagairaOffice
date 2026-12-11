"use strict";

window.generacionModelo = (() => {
    function campos(configuracion, escapar) {
        const habilitada = Boolean(configuracion);
        return `<fieldset><legend>Generaci\u00f3n adaptativa</legend>
            <label><input id="generation-enabled" name="generationEnabled" type="checkbox" ${habilitada ? 'checked' : ''}> Adaptar las respuestas incompletas</label>
            <fieldset id="generation-fields" ${habilitada ? '' : 'disabled'}>
                <div class="grid">
                    <label>Tokens de salida iniciales<input name="tokensSalidaIniciales" type="number" min="1" step="1" required value="${escapar(configuracion?.tokensSalidaIniciales ?? '')}"></label>
                    <label>Incremento por truncamiento<input name="incrementoTokensSalida" type="number" min="1" step="1" required value="${escapar(configuracion?.incrementoTokensSalida ?? '')}"></label>
                </div>
                <label><input name="regenerarRespuestaConcisa" type="checkbox" ${configuracion?.regenerarRespuestaConcisa ? 'checked' : ''}> Regenerar una respuesta m\u00e1s concisa al alcanzar el tope</label>
            </fieldset>
            <p class="help">La salida crece solo hasta el l\u00edmite autorizado de la solicitud, la capacidad del modelo y el espacio de contexto disponible. La regeneraci\u00f3n concisa intenta una nueva respuesta completa, sin ejecutar ni unir fragmentos parciales. Cada intento consume presupuesto y cuenta dentro de la pol\u00edtica del agente. El cambio de modelo requiere habilitar fallback en Agentes. Si no queda una alternativa segura, se conserva la causa del bloqueo.</p>
        </fieldset>`;
    }

    function conectar(host) {
        host.querySelector('#generation-enabled').onchange = event => {
            host.querySelector('#generation-fields').disabled = !event.target.checked;
        };
    }

    function leer(fields) {
        if (!fields.generationEnabled) return null;
        const tokensSalidaIniciales = Number(fields.tokensSalidaIniciales);
        const incrementoTokensSalida = Number(fields.incrementoTokensSalida);
        if (!Number.isSafeInteger(tokensSalidaIniciales) || tokensSalidaIniciales <= 0
            || !Number.isSafeInteger(incrementoTokensSalida) || incrementoTokensSalida <= 0) {
            throw new Error('Los tokens iniciales y el incremento deben ser enteros positivos.');
        }
        return {
            tokensSalidaIniciales,
            incrementoTokensSalida,
            regenerarRespuestaConcisa: Boolean(fields.regenerarRespuestaConcisa)
        };
    }

    function iguales(primero, segundo) {
        if (primero === segundo) return true;
        if (!primero || !segundo || typeof primero !== 'object' || typeof segundo !== 'object') return false;
        const claves = new Set([...Object.keys(primero), ...Object.keys(segundo)]);
        return [...claves].every(clave => iguales(primero[clave], segundo[clave]));
    }

    return { campos, conectar, leer, iguales };
})();
