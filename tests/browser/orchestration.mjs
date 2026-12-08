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
    const root='src/Nagaira.Office.Api/wwwroot/';
    const css=await Promise.all(['office.css','forms.css','settings.css'].map(p=>readFile(root+p,'utf8')));
    await send('Emulation.setDeviceMetricsOverride',{width:1200,height:760,deviceScaleFactor:1,mobile:false});
    await send('Page.setDocumentContent',{frameId:(await send('Page.getFrameTree')).frameTree.frame.id,html:'<html><head><style>'+css.join('\n')+'</style></head><body class="settings-page"><aside>Configuracion</aside><main><header class="settings-tools">Orquestacion</header><section id="content"></section></main></body></html>'});
    await evaluate(await readFile(root+'orchestration.js','utf8'));
    await evaluate(`window.errors=[];window.saved=null;window.job=null;window.openOrchestration(window.testOptions={host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,notice:async(t,e)=>{if(e)window.errors.push(t);},request:async(url,method='GET',body)=>{
     if(method==='PUT'){window.saved=body;return null;}
     if(url.endsWith('/cancelar')){window.job.estado='CANCELADA';return null;}
     if(method==='POST'){window.job={id:body.id,objetivo:body.objetivo,estado:'ACTIVA',fechaCreacion:new Date().toISOString()};return window.job;}
     if(url.endsWith('/solicitudes'))return window.job?[window.job]:[];
     if(url.includes('/solicitudes/'))return {conversacion:window.job,solicitud:{titulo:window.job.objetivo,estado:window.job.estado},tareas:[],aprobaciones:[],mensajes:[],ejecuciones:[]};
     return {politica:window.saved?{...window.saved.politica,activo:true}:null,coordinadorId:null,permisos:[],agentes:[{id:'a',nombre:'Coordinador'},{id:'b',nombre:'Especialista'}]};
    }})`);
    await until("!!document.querySelector('#orchestration-config')");
    assert.equal(await evaluate("document.querySelector('#orchestration-start')===null"),true);
    assert.equal(await evaluate("document.querySelector('#orchestration-direct')===null"),true);
    assert.equal(await evaluate("document.querySelector('#orchestration-permissions')===null"),true);
    assert.equal(await evaluate("document.querySelector('.orchestration-advanced').open"),false);
    assert.equal(await evaluate("[...document.querySelectorAll('#orchestration-config input,#orchestration-config select')].filter(x=>x.checkVisibility()).length"),4);
    assert.equal(await evaluate("document.querySelector('[name=maxTokensTotalesPorSolicitud]').value"),'1000000');
    const before = await send('Page.captureScreenshot',{format:'png'});
    await writeFile('.work/orchestration-compact-desktop.png',Buffer.from(before.data,'base64'));
    await fill('[name=coordinadorId]','a');await fill('[name=presupuestoMaximoPorSolicitud]','10');
    await submit('#orchestration-config');await until('window.saved!==null');
    assert.equal(await evaluate('window.saved.politica.presupuestoMaximoPorSolicitud'),10);
    assert.equal(await evaluate('window.saved.miembros'),undefined);
    await evaluate("window.openOrchestration({...window.testOptions,mode:'work'})");
    assert.equal(await evaluate("document.querySelector('#orchestration-config')===null"),true);
    assert.equal(await evaluate("document.querySelector('#orchestration-start button').disabled"),false);
    await evaluate("Object.defineProperty(crypto,'randomUUID',{value:()=> '00000000-0000-4000-8000-000000000001'})");
    assert.equal(await evaluate('document.querySelector("[data-work-panel=new]").hidden'),true);
    await click('[data-work-tab=new]');
    assert.equal(await evaluate('document.querySelector("[data-work-panel=new]").hidden'),false);
    await fill('[name=objetivo]','Revisar requisitos');await submit('#orchestration-start');await until("!!document.querySelector('[data-control=cancelar]')");
    assert.equal(await evaluate('document.querySelector("[data-work-panel=list]").hidden'),false);
    await fill('[data-work-search]','inexistente');
    await evaluate('document.querySelector("[data-work-search]").dispatchEvent(new Event("input"))');
    assert.equal(await evaluate('document.querySelector("[data-job]").hidden'),true);
    assert.equal(await evaluate('document.querySelector("#orchestration-detail").hidden'),false);
    await fill('[data-work-search]','');
    await evaluate('document.querySelector("[data-work-search]").dispatchEvent(new Event("input"))');
    await click('[data-control=cancelar]');await until("document.querySelector('#orchestration-detail').textContent.includes('Cancelada')");
    assert.deepEqual(await evaluate('window.errors'),[]);
    assert.equal(await evaluate("document.documentElement.scrollWidth<=innerWidth"),true);
    await evaluate(`window.toolDecision=null;window.toolRetry=null;window.openOrchestration({host:document.querySelector('#content'),officeId:'office',mode:'work',isCurrent:()=>true,notice:async(t,e)=>{if(e)window.errors.push(t)},request:async(url,method='GET',body)=>{
      if(url.endsWith('/decision')){window.toolDecision={url,body};return null;}
      if(url.endsWith('/reintentar')){window.toolRetry=url;return null;}
      if(url.endsWith('/solicitudes'))return [{id:'tool-job',objetivo:'Lectura real',estado:'ACTIVA'}];
      if(url.includes('/solicitudes/'))return {conversacion:{id:'tool-job',estado:'ACTIVA'},solicitud:{titulo:window.updatedTitle || 'Lectura real',estado:'EN_CURSO'},tareas:[],mensajes:[],ejecuciones:[],artefactos:[],aprobaciones:[{id:'approval',accion:'Leer documento',estado:'PENDIENTE',invocacionHerramientaId:'invocation',parametrosAccion:'{}'}],invocaciones:[{id:'uncertain',secuencia:1,estado:'INCIERTA',errorCodigo:'ARRENDAMIENTO_VENCIDO'}]};
      return {politica:{activo:true},agentes:[],permisos:[]};
    }})`);
    await until("!!document.querySelector('[data-job=tool-job]')");
    await click('[data-job=tool-job]');
    await until("!!document.querySelector('[data-approve=approval]')");
    await fill('[data-reason=approval]','Lectura autorizada');
    await evaluate("window.updatedTitle='Lectura actualizada'");
    await until("document.querySelector('#orchestration-detail h3').textContent==='Lectura actualizada'");
    assert.equal(await evaluate("document.querySelector('[data-reason=approval]').value"),'Lectura autorizada');
    await click('[data-approve=approval][data-value=true]');
    await until('window.toolDecision!==null');
    assert.equal(await evaluate('window.toolDecision.url'),'/api/herramientas/invocaciones/office/invocation/decision');
    assert.equal(await evaluate('window.toolDecision.body.motivo'),'Lectura autorizada');
    await evaluate("document.querySelector('[data-tool-retry]').closest('details').open=true");
    await click('[data-tool-retry]');
    await until('window.toolRetry!==null');
    assert.equal(await evaluate('window.toolRetry'),'/api/herramientas/invocaciones/office/uncertain/reintentar');
    assert.deepEqual(await evaluate('window.errors'),[]);
    await evaluate(`window.deleted=false;window.confirmDelete=false;window.Swal={fire:async()=>({isConfirmed:window.confirmDelete})};window.openOrchestration({host:document.querySelector('#content'),officeId:'office',mode:'work',isCurrent:()=>true,notice:async(t,e)=>{if(e)window.errors.push(t)},request:async(url,method='GET')=>{
      if(method==='DELETE'){window.deleted=true;return null;}
      if(url.endsWith('/solicitudes'))return window.deleted?[]:[{id:'delete-job',objetivo:'Eliminar prueba',estado:'CANCELADA'}];
      if(url.includes('/solicitudes/'))return {conversacion:{id:'delete-job',estado:'CANCELADA'},solicitud:{titulo:'Eliminar prueba',estado:'CANCELADA'},tareas:[],mensajes:[],ejecuciones:[],aprobaciones:[]};
      return {politica:{activo:true},agentes:[],permisos:[]};
    }})`);
    await until("!!document.querySelector('[data-job=delete-job]')");
    await click('[data-job=delete-job]');
    await until("!!document.querySelector('[data-delete-request]')");
    await click('[data-delete-request]');
    assert.equal(await evaluate('window.deleted'),false);
    await evaluate('window.confirmDelete=true');
    await click('[data-delete-request]');
    await until("window.deleted && !document.querySelector('[data-job=delete-job]')");
    assert.equal(await evaluate("document.querySelector('#orchestration-detail').textContent.includes('Solicitud eliminada')"),true);
    assert.deepEqual(await evaluate('window.errors'),[]);
    // Existing active limits must survive the compact form unchanged.
    await evaluate(`window.openOrchestration({host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,notice:async()=>{},request:async(url,method='GET',body)=>{
     if(method==='PUT'){window.resaved=body;return null;}
     if(url.endsWith('/solicitudes'))return [];
     return {politica:{...window.saved.politica,activo:true,maxLlamadasPorSolicitud:17},coordinadorId:'a',permisos:[],agentes:[{id:'a',nombre:'Coordinador'}]};
    }})`);
    await evaluate("document.querySelector('.orchestration-setup').open=true");
    await submit('#orchestration-config');await until('!!window.resaved');
    assert.equal(await evaluate('window.resaved.politica.maxLlamadasPorSolicitud'),17);
    await evaluate("document.querySelector('.orchestration-setup').open=true;document.querySelector('.orchestration-advanced').open=true");
    const advanced = await send('Page.captureScreenshot',{format:'png'});
    await writeFile('.work/orchestration-compact-advanced.png',Buffer.from(advanced.data,'base64'));
    await send('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:true});
    assert.equal(await evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
    await evaluate(`(async()=>{const permissions=document.createElement('details');document.querySelector('#content').append(permissions);window.permissionBody=null;await window.openAgentPermissions({host:permissions,officeId:'office',agentId:'a',notice:async()=>{},request:async(url,method,body)=>{if(method==='PUT'){window.permissionBody=body;return;}return {permisos:[{agenteId:'a',codigo:'COMUNICAR'}]};}});permissions.open=true;permissions.querySelector('button').click();})()`);
    await until('!!window.permissionBody');assert.deepEqual(await evaluate('window.permissionBody'),['COMUNICAR']);
    await evaluate('window.closeOrchestration()');
    const workHtml=(await readFile(root+'requests.html','utf8')).replace(/<script[\s\S]*?<\/script>/g,'').replace(/<link[^>]*>/g,'').replace('</head>','<style>'+css.join('\n')+'</style></head>');
    await send('Page.setDocumentContent',{frameId:(await send('Page.getFrameTree')).frameTree.frame.id,html:workHtml});
    await evaluate(`Object.defineProperty(window,'localStorage',{configurable:true,value:{getItem:()=> 'office'}});window.fetch=async url=>({ok:true,status:200,json:async()=>url==='/api/oficina-ui/configuracion'?{oficinas:'api/oficinas'}:url==='/api/oficinas'?[{id:'office',nombre:'Mi oficina'}]:url.endsWith('/solicitudes')?[]:{politica:{activo:true},agentes:[],permisos:[]}});`);
    await evaluate(await readFile(root+'requests.js','utf8'));
    await until("!!document.querySelector('#orchestration-start')");
    assert.equal(await evaluate("document.querySelector('#orchestration-config')===null"),true);
    assert.equal(await evaluate("document.querySelector('#work-office').value"),'office');
    assert.equal(await evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
    console.log('Orchestration UI: dedicated requests page, settings/work separation, agent permissions, preserved limits, mobile, submission and cancellation OK');

} finally { socket?.close(); edge.kill(); }
