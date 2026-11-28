import { spawn } from 'node:child_process';
import { mkdtemp, readFile, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';
import assert from 'node:assert/strict';

const origin = process.env.OFFICE_UI_URL;
if (!origin) throw new Error('Configure OFFICE_UI_URL con la API local en ejecucion.');
const profile = await mkdtemp(join(tmpdir(), 'nagaira-browser-'));
const executable = process.env.EDGE_EXECUTABLE || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const edge = spawn(executable, ['--headless=new', '--disable-gpu', '--no-first-run', '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'], { windowsHide: true, stdio: 'ignore' });
let socket;
try {
    let port;
    for (let attempt = 0; attempt < 100 && !port; attempt++) {
        try { port = (await readFile(join(profile, 'DevToolsActivePort'), 'utf8')).split('\n')[0]; } catch { await delay(100); }
    }
    assert.ok(port, 'Edge no inicio DevTools.');
    const tab = await (await fetch(`http://127.0.0.1:${port}/json/new?about:blank`, { method: 'PUT' })).json();
    socket = new WebSocket(tab.webSocketDebuggerUrl);
    await new Promise((done, fail) => { socket.onopen = done; socket.onerror = fail; });
    let sequence = 0;
    const pending = new Map();
    const browserErrors = [];
    function send(method, params = {}) {
        const id = ++sequence;
        return new Promise((done, fail) => { pending.set(id, { done, fail }); socket.send(JSON.stringify({ id, method, params })); });
    }
    let intercept;
    socket.onmessage = async event => {
        const message = JSON.parse(event.data);
        if (message.id) {
            const promise = pending.get(message.id);
            pending.delete(message.id);
            if (message.error) promise.fail(new Error(JSON.stringify(message.error)));
            else promise.done(message.result);
        } else if (message.method === 'Fetch.requestPaused') {
            try { await intercept(message.params); } catch (error) { browserErrors.push(error.message); }
        } else if (message.method === 'Runtime.exceptionThrown') {
            browserErrors.push(message.params.exceptionDetails.exception?.description || message.params.exceptionDetails.text);
        }
    };
    async function evaluate(expression) {
        const result = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
        if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
        return result.result.value;
    }
    async function until(expression) {
        for (let attempt = 0; attempt < 150; attempt++) {
            if (await evaluate(expression)) return;
            await delay(100);
        }
        throw new Error('No se cumplio: ' + expression + '\n' + await evaluate('document.body.innerText'));
    }
    async function click(selector) { await evaluate(`document.querySelector(${JSON.stringify(selector)}).click()`); }
    async function fill(selector, value) { await evaluate(`document.querySelector(${JSON.stringify(selector)}).value=${JSON.stringify(value)}`); }
    async function submit(selector) { await evaluate(`document.querySelector(${JSON.stringify(selector)}).requestSubmit()`); }
    await send('Runtime.enable');
    await send('Page.enable');
    await send('Emulation.setDeviceMetricsOverride', { width: 1440, height: 1000, deviceScaleFactor: 1, mobile: false });
    await send('Page.navigate', { url: new URL('/settings.html', origin).href });
    await until('document.querySelector("#content h1") !== null || !document.querySelector("#notice").hidden');
    assert.equal(await evaluate('document.querySelector("#notice").classList.contains("error")'), false, 'La pantalla real no carga desde el backend.');
    console.log('Pantalla real y consultas de lectura: OK.');

    const configuration = JSON.parse(await readFile(resolve('src/Nagaira.Office.Api/appsettings.json'), 'utf8'));
    const endpoints = { Oficinas: configuration.Endpoints.Oficinas, ...configuration.Endpoints.Features };
    const store = Object.fromEntries(Object.keys(endpoints).map(key => [key, []]));
    const officeId = '11111111-1111-4111-8111-111111111111';
    const providerId = '22222222-2222-4222-8222-222222222222';
    const modelId = '33333333-3333-4333-8333-333333333333';
    let counter = 10;
    const id = () => `44444444-4444-4444-8444-${String(counter++).padStart(12, '0')}`;
    const stamp = () => new Date().toISOString();
    intercept = async ({ requestId, request }) => {
        const path = new URL(request.url).pathname.replace(/^\//, '');
        const body = request.postData ? JSON.parse(request.postData) : null;
        let result;
        if (path === endpoints.OficinaUi + '/configuracion') {
            result = { oficinas: endpoints.Oficinas, rutas: configuration.Endpoints.Features, proveedores: ['OPENAI'] };
        } else if (path === endpoints.OficinaUi + '/proveedores') {
            assert.equal(body.oficinaId, officeId);
            assert.equal(body.apiKey, 'clave-simulada-browser');
            store.Proveedor.push({ id: providerId, nombre: 'OpenAI', codigo: 'OPENAI', urlBase: 'https://api.openai.com/', activo: true });
            result = { id: id(), proveedorId: providerId, oficinaId: officeId, nombre: body.nombre, secretoReferencia: 'local:referencia-simulada', activo: true };
            store.ProveedorCredencial.push(result);
        } else if (path === endpoints.Router + '/sincronizar') {
            store.Modelo.push({ id: modelId, proveedorId: providerId, nombre: 'Modelo de prueba', identificador: 'modelo-simulado', descripcion: null, activo: true, costoEntrada: null, costoSalida: null, ventanaContexto: null, maxTokensSalida: null, calidadEstimada: null, fechaUltimaSincronizacion: stamp(), origenDatos: 'OPENAI', moneda: null, unidadPrecioTokens: null });
            result = 1;
        } else if (path === endpoints.Router + '/ejecutar') {
            assert.equal(body.oficinaId, officeId);
            assert.ok(store.AgenteModelo.length);
            assert.ok(store.ModeloCapacidad.length);
            assert.ok(body.credenciales.length);
            const call = { id: id(), oficinaId: officeId, ejecucionId: body.ejecucionId, modeloId: modelId, estado: 'COMPLETADA', numeroIntento: 1, tokensEntrada: 5, tokensSalida: 8, costoTotal: null, fechaHoraInicio: stamp() };
            store.LlamadaModelo.push(call);
            result = { exito: true, llamadaId: call.id, modeloId: modelId, texto: 'Respuesta simulada para verificar el flujo de pantalla.', errorCodigo: null, intentos: 1 };
        } else {
            const key = Object.keys(endpoints).find(key => path === endpoints[key] || path.startsWith(endpoints[key] + '/'));
            assert.ok(key, 'Endpoint no previsto: ' + path);
            if (request.method === 'GET') result = store[key];
            else if (request.method === 'POST') {
                result = { ...body, id: key === 'Oficinas' ? officeId : id(), activo: true, fechaCreacion: stamp() };
                store[key].push(result);
            } else if (request.method === 'PUT') {
                const target = store[key].find(item => path.endsWith('/' + item.id));
                assert.ok(target, 'Registro a actualizar inexistente');
                Object.assign(target, body);
                result = target;
            } else throw new Error('Metodo inesperado: ' + request.method);
        }
        await send('Fetch.fulfillRequest', { requestId, responseCode: 200, responseHeaders: [{ name: 'Content-Type', value: 'application/json' }], body: Buffer.from(JSON.stringify(result)).toString('base64') });
    };
    await send('Fetch.enable', { patterns: [{ urlPattern: origin + '/api/*', requestStage: 'Request' }] });
    await send('Page.navigate', { url: new URL('/settings.html', origin).href });
    await until('document.querySelector("[data-new-office]") !== null');
    await click('[data-new-office]');
    await fill('#office-form [name=nombre]', 'Oficina de prueba');
    await submit('#office-form');
    await until('document.querySelector("#notice").textContent.includes("Oficina creada")');
    await click('[data-page=providers]');
    await fill('#provider-form [name=nombre]', 'Credencial de prueba');
    await fill('#provider-form [name=apiKey]', 'clave-simulada-browser');
    await submit('#provider-form');
    await until('document.querySelector("[data-sync]") !== null');
    assert.equal(await evaluate('document.body.innerText.includes("clave-simulada-browser")'), false);
    await click('[data-sync]');
    await until('document.querySelector("#notice").textContent.includes("Sincronizacion completa")');
    await click('[data-page=models]');
    await click('#model-form [name=texto]');
    await submit('#model-form');
    await until('document.querySelector("#notice").textContent.includes("Modelo actualizado")');
    await click('[data-page=agents]');
    await fill('#agent-form [name=nombre]', 'Asistente de prueba');
    await click('#agent-form [name=modelos]');
    await submit('#agent-form');
    await until('document.querySelector("#notice").textContent.includes("Agente y modelos guardados")');
    await click('[data-page=run]');
    await fill('#run-form [name=agente]', store.Agente[0].id);
    await fill('#run-form [name=texto]', 'Solicitud simulada');
    await fill('#run-form [name=maxTokens]', '200');
    await click('#run-form [name=credenciales]');
    await submit('#run-form');
    await until('document.querySelector("#run-result").textContent.includes("Respuesta simulada")');
    await until('!document.querySelector("[data-page=history]").disabled');
    await click('[data-page=history]');
    await until('document.querySelector("tbody") !== null');
    assert.equal(await evaluate('document.querySelector("tbody").textContent.includes("COMPLETADA")'), true);
    assert.equal(store.Ejecucion[0].estado, 'COMPLETADA');
    await click('[data-page=overview]');
    const screenshot = await send('Page.captureScreenshot', { format: 'png' });
    await writeFile(resolve('.work/office-ui-desktop.png'), Buffer.from(screenshot.data, 'base64'));
    await send('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 1, mobile: true });
    assert.equal(await evaluate('document.documentElement.scrollWidth <= window.innerWidth'), true, 'Desborde horizontal en movil');
    await click('[data-page=providers]');
    const mobile = await send('Page.captureScreenshot', { format: 'png' });
    await writeFile(resolve('.work/office-ui-mobile.png'), Buffer.from(mobile.data, 'base64'));
    assert.deepEqual(browserErrors, []);
    console.log('Flujo UI aislado: crear oficina, registrar credencial, sincronizar, configurar modelo/agente, ejecutar e historial: OK.');
    console.log('Vista movil y consola sin errores: OK. No se escribieron datos en la base real.');
    await send('Browser.close');
} finally {
    socket?.close();
    edge.kill();
}
