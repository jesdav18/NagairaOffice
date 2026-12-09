import { build } from '../../src/Nagaira.Office.Web/node_modules/esbuild/lib/main.js';
import { spawn } from 'node:child_process';
import { mkdtemp, readFile, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';
import assert from 'node:assert/strict';

const origin = process.env.OFFICE_UI_URL;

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

await (async function verifyRealView() {
 const data=JSON.parse(await readFile(process.env.NAGAIRA_UI_DATA,"utf8"));
 const root="src/Nagaira.Office.Api/wwwroot/";
 const css=await Promise.all(["office.css","forms.css","settings.css"].map(p=>readFile(root+p,"utf8")));
 let html=await readFile(root+"requests.html","utf8");
 html=html.replace(/<script\b[^>]*>[\s\S]*?<\/script>/g,"").replace(/<link\b[^>]*>/g,"");
 html=html.replace("</head>","<style>"+css.join("\n")+"</style></head>");
 await send("Emulation.setDeviceMetricsOverride",{width:1440,height:1000,deviceScaleFactor:1,mobile:false});
 await send("Page.setDocumentContent",{frameId:(await send("Page.getFrameTree")).frameTree.frame.id,html});
 await evaluate(await readFile(root+"orchestration.js","utf8"));
 await evaluate("window.reviewData="+JSON.stringify(data));
 await evaluate(`window.viewErrors=[];document.querySelector('#work-office').add(new Option('Oficina de la solicitud',reviewData.office));window.openOrchestration({host:document.querySelector('#content'),officeId:reviewData.office,mode:'work',isCurrent:()=>true,notice:async(text,error)=>{if(error)viewErrors.push(text)},request:async(url,method='GET')=>{
   if(method!=='GET')throw new Error('La verificacion visual es de solo lectura');
   if(url.endsWith('/solicitudes'))return reviewData.listado;
   if(url.endsWith('/solicitudes/'+reviewData.id))return reviewData.detalle;
   return reviewData.configuracion;
 }})`);
 await until("document.querySelector('[data-job]')");
 await click("[data-job='"+data.id+"']");
 await until("document.querySelector('.work-delivery-text')");
 const observed=await evaluate(`({
   tools:document.querySelectorAll('.work-operation').length,
   metrics:[...document.querySelectorAll('.work-metrics dd')].map(x=>x.textContent),
   delivery:document.querySelector('.work-delivery-text').textContent,
   status:document.querySelector('.work-delivery-status').textContent,
   blocked:!!document.querySelector('.work-blockage'),
   errors:viewErrors
 })`);
 assert.equal(observed.tools,data.detalle.invocaciones.length);
 assert.equal(observed.metrics[1],String(data.detalle.llamadasModelo.length));
 assert.ok(data.detalle.llamadasModelo.every(c=>observed.metrics[0].includes(c.modelo)));
 const approved=data.detalle.aprobaciones.find(a=>a.estado==="APROBADA"&&a.artefactoId);
 const artifact=data.detalle.artefactos.find(a=>a.id===approved.artefactoId);
 const message=data.detalle.mensajes.find(m=>m.id===artifact.ubicacion.slice(8));
 const delivery=JSON.parse(message.contenido).texto;
 assert.ok(observed.delivery.includes(delivery.split("\n")[0]));
 assert.equal(observed.status.startsWith("Aceptado"),true);
 assert.equal(observed.blocked,data.detalle.conversacion.estado==="BLOQUEADA");
 assert.deepEqual(observed.errors,[]);
 assert.equal(await evaluate("document.documentElement.scrollWidth<=innerWidth"),true);
 await writeFile(".work/naga-acceptance/ui-desktop.png",Buffer.from((await send("Page.captureScreenshot",{format:"png"})).data,"base64"));
 await evaluate(`const op=document.querySelector('.work-operation');op.open=true;op.scrollIntoView({block:'center'})`);
 assert.ok(await evaluate(`document.querySelector('.work-operation').textContent.includes('Parámetros efectivos')`));
 await writeFile(".work/naga-acceptance/ui-tools.png",Buffer.from((await send("Page.captureScreenshot",{format:"png"})).data,"base64"));
 await send("Emulation.setDeviceMetricsOverride",{width:390,height:844,deviceScaleFactor:1,mobile:true});
 await evaluate("document.querySelector('#orchestration-detail').scrollTop=0");
 assert.equal(await evaluate("document.documentElement.scrollWidth<=innerWidth"),true);
 await writeFile(".work/naga-acceptance/ui-mobile.png",Buffer.from((await send("Page.captureScreenshot",{format:"png"})).data,"base64"));
 // External text stays inert, and unknown costs never appear as zero.
 await evaluate(`reviewData.detalle.artefactos=[];reviewData.detalle.invocaciones=[];reviewData.detalle.mensajes=[{tipo:'BLOQUEO',contenido:'<img src=x onerror=window.injected=true>',fechaEnvio:new Date().toISOString()}];reviewData.detalle.llamadasModelo=[{modelo:'sin tarifa',tokensEntrada:null,tokensSalida:null,costoTotal:null,estadoReserva:'INCIERTA'}];window.openOrchestration({host:document.querySelector('#content'),officeId:reviewData.office,mode:'work',isCurrent:()=>true,notice:async()=>{},request:async url=>url.endsWith('/solicitudes')?reviewData.listado:url.includes('/solicitudes/')?reviewData.detalle:reviewData.configuracion});`);
 await until("document.querySelector('[data-job]')");
 await click("[data-job='"+data.id+"']");
 await until("document.querySelector('.work-consumption')");
 assert.equal(await evaluate("!!window.injected || !!document.querySelector('#orchestration-detail img')"),false);
 assert.ok(await evaluate("document.querySelector('.work-consumption').textContent.includes('Sin liquidar')"));
 assert.ok(await evaluate("document.querySelector('.work-consumption').textContent.includes('desconocidos')"));
 assert.deepEqual(browserErrors,[]);
 console.log("PASS vista con registros reales: entregable aceptado, consumo, herramientas, causa de bloqueo, móvil; texto externo inerte y costos desconocidos.");
})();
} finally {socket?.close();edge.kill();}
