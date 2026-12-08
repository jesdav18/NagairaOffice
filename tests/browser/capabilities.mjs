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
    async function enterAdministration() {
        for (let attempt = 0; attempt < 150; attempt++) {
            if (await evaluate('!!document.querySelector("[data-administration]")')) {
                await evaluate('document.querySelector("[data-administration]").click();document.querySelector("[data-tab=herramientas]").click()');
                return;
            }
            if (await evaluate('!!document.querySelector("[data-tab=herramientas]")')) return;
            await delay(100);
        }
        throw new Error('No se abrio administracion');
    }
    async function until(expression) {
        if (expression.includes("[data-tab=") || expression.includes('length===80')) await enterAdministration();
        for (let attempt = 0; attempt < 150; attempt++) {
            if (await evaluate(expression)) return;
            await delay(100);
        }
        throw new Error('No se cumplio: ' + expression + '\n' + await evaluate('document.body.innerText'));
    }
    async function click(selector) { if (selector.startsWith("[data-tab=")) await enterAdministration(); await evaluate(`document.querySelector(${JSON.stringify(selector)}).click()`); }
    async function fill(selector, value) { await evaluate(`document.querySelector(${JSON.stringify(selector)}).value=${JSON.stringify(value)}`); }
    async function submit(selector) { await evaluate(`document.querySelector(${JSON.stringify(selector)}).requestSubmit()`); }
    await send('Runtime.enable');
    await send('Page.enable');
    const root='src/Nagaira.Office.Api/wwwroot/';
    const css=await Promise.all(['office.css','forms.css','settings.css'].map(p=>readFile(root+p,'utf8')));
    await send('Emulation.setDeviceMetricsOverride',{width:1200,height:760,deviceScaleFactor:1,mobile:false});
    await send('Page.setDocumentContent',{frameId:(await send('Page.getFrameTree')).frameTree.frame.id,html:'<html><head><style>'+css.join('\n')+'</style></head><body class="settings-page"><aside>Configuracion</aside><main><header class="settings-tools">Orquestacion</header><section id="content"></section></main></body></html>'});
    await evaluate(await readFile(root+'capabilities.js','utf8'));
    await evaluate(`Object.defineProperty(crypto,'randomUUID',{value:()=> '00000000-0000-4000-8000-000000000001'});
        window.saved=[];window.errors=[];
        window.openCapabilities({host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,
        routes:{CapacidadesConfiguracion:'config',ConexionHerramienta:'conexiones',AccionHerramienta:'acciones',RecursoTrabajo:'recursos',EntornoEjecucion:'entornos',Permiso:'permisos'},
        notice:(text,error)=>{if(error)window.errors.push(text);},request:async(url,method='GET',body)=>{
            if(method==='PUT'){window.saved.push({url,body});return body;}
            if(url==='/config/office')return {herramientas:[],credenciales:[],reglas:[],asignaciones:[],permisos:[],proveedores:[],agentes:[{id:'agent',nombre:'Agente'}]};
            if(url==='/entornos/office')return [{id:'env',nombre:'Entorno generico',activo:true}];
            return [];
        }});`);
    await until("!!document.querySelector('[data-tab=recursos]')");
    await click('[data-tab=recursos]');
    await click('[data-new]');
    await fill('[name=codigo]','documentos');
    await fill('[name=nombre]','Documentos compartidos');
    await fill('[name=tipo]','documentos');
    await fill('[name=localizador]','workspace:documentos');
    await fill('[name=entornoEjecucionId]','env');
    await fill('[name=modoComparticion]','COMPARTIDO');
    await submit('.capability-editor form');
    await until('window.saved.length===1');
    assert.equal(await evaluate('window.saved[0].body.datos.modoComparticion'),'COMPARTIDO');
    assert.equal(await evaluate('window.saved[0].body.datos.agentePropietarioId'),null);
    assert.equal(await evaluate('window.saved[0].body.datos.tipo'),'documentos');
    await click('[data-tab=entornos]');
    await click('[data-new]');
    await fill('[name=environmentProfile]','manual');
    await evaluate('document.querySelector("[name=environmentProfile]").dispatchEvent(new Event("change"))');
    await fill('[name=tipoAdaptador]','DOCKER');
    await evaluate("document.querySelector('[name=tipoAdaptador]').dispatchEvent(new Event('change'))");
    assert.ok(await evaluate("!!document.querySelector('[name=dockerImage]')"));
    assert.equal(await evaluate("document.querySelectorAll('[data-docker-action]').length"),7);
    await fill('[name=codigo]','docker');
    await fill('[name=nombre]','Espacio aislado');
    await fill('[name=dockerImage]','sha256:test');
    await fill('[name=dockerCommands]','git\ndotnet');
    await click('[data-docker-action][value=leer]');
    for (const name of ['limiteCpuMillicores','limiteMemoriaBytes','limiteDiscoBytes','limiteProcesos','tiempoMaximoSegundos','retencionSegundos']) await fill('[name='+name+']','100');
    await fill('[name=modoPersistencia]','REANUDABLE');
    await submit('.capability-editor form');
    await until('window.saved.length===2');
    assert.equal(await evaluate('JSON.parse(window.saved[1].body.datos.politicaRed).modo'),'SIN_RED');
    assert.deepEqual(await evaluate('JSON.parse(window.saved[1].body.datos.politicaOperaciones).comandos'),['git','dotnet']);
    await evaluate('window.saved.pop()');
    await click('[data-tab=credenciales]');
    await click('[data-new]');
    await fill('[name=nombre]','Cuenta marketing');
    await fill('[name=tipoCredencial]','TOKEN');
    await fill('[name=secreto]','test-only-not-real');
    await submit('.capability-editor form');
    await until('window.saved.length===2');
    assert.equal(await evaluate("document.querySelector('[name=secreto]')===null"),true);
    await click('[data-tab=reglas]');
    await click('[data-new]');
    assert.deepEqual(await evaluate("[...document.querySelector('[name=nivelAutorizacion]').options].map(x=>x.value).filter(Boolean)"),['PROHIBIDO','REQUIERE_APROBACION','PERMITIDO']);
    assert.equal(await evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
    const desktop=await send('Page.captureScreenshot',{format:'png'});
    await writeFile('.work/capabilities-desktop.png',Buffer.from(desktop.data,'base64'));
    await send('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:false});
    assert.equal(await evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
    const mobile=await send('Page.captureScreenshot',{format:'png'});
    await writeFile('.work/capabilities-mobile.png',Buffer.from(mobile.data,'base64'));
    await send('Emulation.setDeviceMetricsOverride',{width:1200,height:760,deviceScaleFactor:1,mobile:false});
    await evaluate(`window.discoveredSaved=[];window.discoveryCalls=0;
      window.openCapabilities({host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,
      routes:{CapacidadesConfiguracion:'config',ConexionHerramienta:'conexiones',AccionHerramienta:'acciones',RecursoTrabajo:'recursos',EntornoEjecucion:'entornos',Permiso:'permisos',IntegracionesHerramientas:'integraciones'},
      notice:(text,error)=>{if(error)window.errors.push(text);},request:async(url,method='GET',body)=>{
        if(method==='PUT'){window.discoveredSaved.push(body);return body;}
        if(method==='POST'){window.discoveryCalls++;return [{codigo:'consultar',nombre:'<script>malicioso</script>',descripcion:'Contrato remoto',esquemaEntrada:'{"type":"object"}',esquemaSalida:'{"type":"object"}',configuracionOperacion:JSON.stringify({herramientaRemota:'consultar',argumentos:{},moneda:'',costoMaximo:0})}];}
        if(url==='/config/office')return {herramientas:[{id:'tool',nombre:'Servicio',conexionId:'conn',activo:true}],credenciales:[],reglas:[],asignaciones:[],permisos:[{id:'perm',nombre:'Consultar'}],agentes:[]};
        if(url==='/conexiones/office')return [{id:'conn',codigo:'mcp',nombre:'MCP',tipoAdaptador:'MCP_HTTP',activo:true,revision:1,configuracion:JSON.stringify({urlBase:'https://example.test/mcp',autenticacion:'NINGUNA',timeoutSegundos:15,maxRespuestaBytes:65536,maxPaginas:3})}];
        return [];
      }});`);
    await until("!!document.querySelector('[data-tab=conexiones]')");
    await click('[data-tab=conexiones]');
    await click('[data-edit="0"]');
    assert.equal(await evaluate('document.querySelector("[name=externalUrl]").value'),'https://example.test/mcp');
    await fill('[data-target]','tool');
    await click('[data-discover]');
    await until('window.discoveryCalls===1 && !!document.querySelector("[data-import]")');
    assert.equal(await evaluate('document.querySelector("[data-discovered] script")===null'),true);
    assert.equal(await evaluate('window.discoveredSaved.length'),0);
    await click('[data-import="0"]');
    assert.equal(await evaluate('document.querySelector("[name=nombre]").value'),'<script>malicioso</script>');
    assert.equal(await evaluate('document.querySelector("[name=herramientaId]").value'),'tool');
    assert.equal(await evaluate('window.discoveredSaved.length'),0);
    await send('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:false});
    assert.equal(await evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
    assert.deepEqual(await evaluate('window.errors'),[]);
    await evaluate(`window.openCapabilities({host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,
      routes:{CapacidadesConfiguracion:'config',ConexionHerramienta:'conexiones',AccionHerramienta:'acciones',RecursoTrabajo:'recursos',EntornoEjecucion:'entornos',Permiso:'permisos'},
      notice:()=>{},request:async(url)=>url==='/config/office'?{herramientas:Array.from({length:80},(_,i)=>({id:'tool-'+i,nombre:'Herramienta '+i,activo:i%2===0})),credenciales:[],reglas:[],asignaciones:[],permisos:[],proveedores:[],agentes:[]}:[]});`);
    await send('Emulation.setDeviceMetricsOverride',{width:1200,height:760,deviceScaleFactor:1,mobile:false});
    await until('document.querySelectorAll("[data-edit]").length===80');
    assert.equal(await evaluate('document.querySelector(".capability-list").scrollHeight>document.querySelector(".capability-list").clientHeight'),true);
    assert.equal(await evaluate('document.querySelector("#content").scrollHeight<=document.querySelector("#content").clientHeight+1'),true);
    await fill('[data-search]','Herramienta 79');
    await evaluate('document.querySelector("[data-search]").dispatchEvent(new Event("input"))');
    assert.equal(await evaluate('document.querySelectorAll("[data-edit]").length'),1);
    await fill('[data-status]','active');
    await evaluate('document.querySelector("[data-status]").dispatchEvent(new Event("change"))');
    assert.equal(await evaluate('document.querySelectorAll("[data-edit]").length'),0);
    await click('.inline-help summary');
    assert.equal(await evaluate('document.querySelector(".inline-help").open'),true);
    await evaluate(`window.wizardSaved=[];window.failResource=true;window.denyGit=true;window.gitChecks=[];
      window.openCapabilities({host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,
      routes:{CapacidadesConfiguracion:'config',ConexionHerramienta:'conexiones',AccionHerramienta:'acciones',RecursoTrabajo:'recursos',EntornoEjecucion:'entornos',Permiso:'permisos'},
      notice:()=>{},request:async(url,method='GET',body)=>{
        if(url==='/config/office/repositorios/probar') {
          window.gitChecks.push(body);
          return window.denyGit ? {exito:false,mensaje:'GitHub denego el acceso (HTTP 403).'} : {exito:true,mensaje:'Lectura verificada.'};
        }
        if(method==='PUT'){
          if(url.startsWith('/recursos/') && window.failResource){window.failResource=false;throw new Error('Fallo temporal');}
          window.wizardSaved.push({url,body});return body;
        }
        if(url==='/config/office')return {herramientas:[{id:'tool',nombre:'Git',activo:true}],credenciales:[{id:'existing',nombre:'GitHub guardado',activo:true}],agentes:[{id:'agent',nombre:'Agente'}]};
        if(url==='/acciones/office')return [{id:'action',nombre:'Clonar',herramientaId:'tool',permisoRequeridoId:'perm',activo:true,version:1}];
        return [];
      }});`);
    await until("!!document.querySelector('[data-connect]')");
    await click('[data-connect]');
    await fill('[name=repository]','https://github.com.evil.test/owner/repo');
    await fill('[name=token]','test-token');
    await submit('[data-connect-form]');
    assert.equal(await evaluate('window.wizardSaved.length'),0);
    await fill('[name=repository]','https://github.com/owner/repo');
    await fill('[name=accessAgent]','agent');
    await fill('[name=accessAction]','action');
    await submit('[data-connect-form]');
    await until('window.wizardSaved.length===1');
    assert.equal(await evaluate('document.querySelector("[name=token]").value'),'');
    assert.equal(await evaluate('document.querySelector("[role=alert]").hidden'),false);
    assert.equal(await evaluate('window.wizardSaved.some(x=>x.url.startsWith("/recursos/"))'),false);
    assert.equal(await evaluate('document.querySelector("[role=alert]").textContent.includes("403")'),true);
    assert.equal(await evaluate('window.gitChecks[0].credencialId===window.wizardSaved[0].url.split("/").pop()'),true);
    await evaluate('window.denyGit=false');
    await submit('[data-connect-form]');
    await until('document.querySelector("[role=alert]").textContent.includes("Fallo temporal")');
    await submit('[data-connect-form]');
    await until('window.wizardSaved.length===4');
    assert.equal(await evaluate('window.wizardSaved.filter(x=>x.url.includes("/credenciales/")).length'),1);
    assert.equal(await evaluate('window.wizardSaved[1].body.datos.localizador'),'https://github.com/owner/repo.git');
    assert.equal(await evaluate('window.wizardSaved[3].body.nivelAutorizacion'),'REQUIERE_APROBACION');
    assert.equal(await evaluate('window.wizardSaved[3].body.recursoId===window.wizardSaved[1].url.split("/").pop()'),true);
    await click('[data-connect]');
    await fill('[name=credential]','existing');
    await evaluate('document.querySelector("[name=credential]").dispatchEvent(new Event("change"))');
    assert.equal(await evaluate('document.querySelector("[name=token]").required'),false);
    await fill('[name=repository]','https://github.com/owner/another');
    await submit('[data-connect-form]');
    await until('window.wizardSaved.length===5');
    assert.equal(await evaluate('window.wizardSaved[4].body.datos.credencialId'),'existing');
    await click('[data-tab=credenciales]');
    await click('[data-new]');
    await fill('[name=credentialService]','github');
    await evaluate('document.querySelector("[name=credentialService]").dispatchEvent(new Event("change"))');
    assert.equal(await evaluate('document.querySelector("[name=tipoCredencial]").value'),'TOKEN');
    assert.equal(await evaluate('document.querySelector("[name=allowedOrigins]").value'),'https://github.com\nhttps://api.github.com');
    assert.equal(await evaluate('document.querySelector("[name=tipoCredencial]").closest("details").open'),false);
    await click('[data-connect]');
    await send('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:false});
    assert.equal(await evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
    const wizardShot=await send('Page.captureScreenshot',{format:'png'});
    await writeFile('.work/resource-assistant-mobile.png',Buffer.from(wizardShot.data,'base64'));
    await fill('[name=service]','manual');
    await evaluate('document.querySelector("[name=service]").dispatchEvent(new Event("change"))');
    await submit('[data-connect-form]');
    assert.equal(await evaluate('!!document.querySelector("[name=tipoAdaptador]")'),true);
    await evaluate(`window.editSaves=[];window.editDenied=true;
      window.openCapabilities({host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,
      routes:{CapacidadesConfiguracion:'config',ConexionHerramienta:'conexiones',AccionHerramienta:'acciones',RecursoTrabajo:'recursos',EntornoEjecucion:'entornos',Permiso:'permisos'},notice:()=>{},
      request:async(url,method='GET',body)=>{
        if(url==='/config/office/repositorios/probar')return {exito:!window.editDenied,mensaje:'GitHub denego el acceso (HTTP 403).'};
        if(method==='PUT'){window.editSaves.push(body);return body;}
        if(url==='/config/office')return {herramientas:[],credenciales:[{id:'existing',nombre:'Token guardado',activo:true}],agentes:[]};
        if(url==='/recursos/office')return [{id:'repo',revision:3,activo:true,codigo:'repo',nombre:'Repositorio',tipo:'REPOSITORIO',localizador:'https://github.com/owner/repo.git',credencialId:'existing',configuracion:JSON.stringify({protocolo:'GIT_HTTPS',usuarioToken:'x-access-token'})}];
        return [];
      }});`);
    await until("!!document.querySelector('[data-tab=recursos]')");
    await enterAdministration();
    await click('[data-tab=recursos]');
    await click('[data-edit]');
    await submit('.capability-editor form');
    await until('document.querySelector("[role=alert]").textContent.includes("403")');
    assert.equal(await evaluate('window.editSaves.length'),0);
    await evaluate('window.editDenied=false');
    await submit('.capability-editor form');
    await until('window.editSaves.length===1');
    assert.equal(await evaluate('window.editSaves[0].revision'),3);
    await evaluate(`window.environmentSaved=[];
      window.environmentData={codigo:'template',nombre:'Perfil',tipoAdaptador:'DOCKER',credencialId:null,
        configuracion:JSON.stringify({imagen:'sha256:authorized',maxSolicitudesGit:12,maxBytesGit:65536}),
        limiteCpuMillicores:1500,limiteMemoriaBytes:536870912,limiteDiscoBytes:104857600,limiteProcesos:32,tiempoMaximoSegundos:120,
        modoPersistencia:'REANUDABLE',retencionSegundos:86400,politicaRed:'{"modo":"SIN_RED"}',politicaArchivos:'{"raiz":"/workspace"}',
        politicaOperaciones:JSON.stringify({acciones:['leer','listar'],comandos:[]}),variablesEntorno:'{}'};
      window.openCapabilities({host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,
      routes:{CapacidadesConfiguracion:'config',ConexionHerramienta:'conexiones',AccionHerramienta:'acciones',RecursoTrabajo:'recursos',EntornoEjecucion:'entornos',Permiso:'permisos'},
      notice:()=>{},request:async(url,method='GET',body)=>{
        if(method==='PUT'){window.environmentSaved.push(body);return body;}
        if(url==='/config/office')return {perfilesEntorno:[{id:'local',nombre:'Espacio local',datos:window.environmentData}]};
        if(url==='/entornos/office')return [{...window.environmentData,id:'saved',nombre:'Existente',limiteCpuMillicores:900,revision:3,activo:true}];
        return [];
      }});`);
    await until("!!document.querySelector('[data-tab=entornos]')");
    await click('[data-tab=entornos]');
    await click('[data-new]');
    assert.equal(await evaluate('document.querySelector("[name=environmentProfile]").value'),'local');
    assert.equal(await evaluate('document.querySelector("[name=keepFiles]").checked'),true);
    assert.equal(await evaluate('document.querySelector("[name=codigo]").closest("details").open'),false);
    await fill('[name=nombre]','Mi espacio');
    await click('[name=keepFiles]');
    await submit('.capability-editor form');
    await until('window.environmentSaved.length===1');
    assert.equal(await evaluate('window.environmentSaved[0].datos.modoPersistencia'),'EFIMERO');
    assert.equal(await evaluate('window.environmentSaved[0].datos.limiteCpuMillicores'),1500);
    assert.equal(await evaluate('JSON.parse(window.environmentSaved[0].datos.configuracion).imagen'),'sha256:authorized');
    await click('[data-edit="0"]');
    assert.equal(await evaluate('document.querySelector("[name=limiteCpuMillicores]").value'),'900');
    await submit('.capability-editor form');
    await until('window.environmentSaved.length===2');
    assert.equal(await evaluate('window.environmentSaved[1].datos.limiteCpuMillicores'),900);
    assert.equal(await evaluate('window.environmentSaved[1].revision'),3);
    await click('[data-new]');
    await send('Emulation.setDeviceMetricsOverride',{width:1200,height:760,deviceScaleFactor:1,mobile:false});
    const environmentShot=await send('Page.captureScreenshot',{format:'png'});
    await writeFile('.work/environment-assistant.png',Buffer.from(environmentShot.data,'base64'));
    await send('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:false});
    assert.equal(await evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
    await click('[data-home]');
    assert.equal(await evaluate('document.querySelectorAll("[data-tab]").length'),0);
    await click('[data-home-tab=entornos]');
    await click('[data-create-space="0"]');
    assert.equal(await evaluate('document.querySelector(".capability-list").getBoundingClientRect().width'),0);
    assert.equal(await evaluate('document.querySelectorAll(".capability-editor input,.capability-editor select").length'),2);
    await fill('[name=spaceName]','Espacio sencillo');
    await submit('.capability-editor form');
    await until('window.environmentSaved.length===3');
    assert.equal(await evaluate('window.environmentSaved[2].datos.nombre'),'Espacio sencillo');
    assert.equal(await evaluate('window.environmentSaved[2].datos.limiteCpuMillicores'),1500);
    assert.equal(await evaluate('window.environmentSaved[2].datos.modoPersistencia'),'REANUDABLE');
    await click('[data-space="0"]');
    await fill('[name=spaceName]','Nombre actualizado');
    await submit('.capability-editor form');
    await until('window.environmentSaved.length===4');
    assert.equal(await evaluate('window.environmentSaved[3].datos.limiteCpuMillicores'),900);
    assert.equal(await evaluate('window.environmentSaved[3].revision'),3);
    await send('Emulation.setDeviceMetricsOverride',{width:1200,height:760,deviceScaleFactor:1,mobile:false});
    const homeShot=await send('Page.captureScreenshot',{format:'png'});
    await writeFile('.work/capability-home.png',Buffer.from(homeShot.data,'base64'));
    await click('[data-create-space="0"]');
    const simpleShot=await send('Page.captureScreenshot',{format:'png'});
    await writeFile('.work/capability-simple-space.png',Buffer.from(simpleShot.data,'base64'));
    await send('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:false});
    assert.equal(await evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
    await evaluate(`window.accessSaved=[];
      window.openCapabilities({host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,
      routes:{CapacidadesConfiguracion:'config',ConexionHerramienta:'conexiones',AccionHerramienta:'acciones',RecursoTrabajo:'recursos',EntornoEjecucion:'entornos',Permiso:'permisos'},
      notice:()=>{},request:async(url,method='GET',body)=>{
        if(method==='PUT'){window.accessSaved.push({url,body});return body;}
        if(url==='/config/office')return {herramientas:[{id:'tool',nombre:'Archivos',activo:true}],agentes:[{id:'agent',nombre:'Agente'}],reglas:[]};
        if(url==='/acciones/office')return [{id:'read',nombre:'Leer',herramientaId:'tool',permisoRequeridoId:'perm',requiereEntorno:true,version:1,activo:true}];
        if(url==='/recursos/office')return [{id:'resource',nombre:'Documentos',activo:true}];
        if(url==='/entornos/office')return [{id:'env',nombre:'Espacio',activo:true}];
        return [];
      }});`);
    await until('!!document.querySelector("[data-resource-access]")');
    await click('[data-resource-access="0"]');
    await fill('[name=accessAgent]','agent');
    await fill('[name=accessAction]','read');
    await submit('.capability-editor form');
    assert.equal(await evaluate('window.accessSaved.length'),0);
    assert.equal(await evaluate('document.querySelector("[role=alert]").hidden'),false);
    await fill('[name=accessEnvironment]','env');
    await submit('.capability-editor form');
    await until('window.accessSaved.length===2');
    assert.equal(await evaluate('window.accessSaved[1].body.recursoId'),'resource');
    assert.equal(await evaluate('window.accessSaved[1].body.entornoId'),'env');
    assert.equal(await evaluate('window.accessSaved[1].body.nivelAutorizacion'),'REQUIERE_APROBACION');
    await click('[data-access]');
    await fill('[name=accessResource]','resource');
    await fill('[name=accessAgent]','agent');
    await fill('[name=accessAction]','read');
    await fill('[name=accessEnvironment]','env');
    await fill('[name=accessLevel]','PROHIBIDO');
    await submit('.capability-editor form');
    await until('window.accessSaved.length===3');
    assert.equal(await evaluate('window.accessSaved[2].url.includes("/permisos/")'),true);
    assert.equal(await evaluate('window.accessSaved[2].body.nivelAutorizacion'),'PROHIBIDO');
    await evaluate(`window.guidedSaved=[];
      window.openCapabilities({host:document.querySelector('#content'),officeId:'office',isCurrent:()=>true,
      routes:{CapacidadesConfiguracion:'config',ConexionHerramienta:'conexiones',AccionHerramienta:'acciones',RecursoTrabajo:'recursos',EntornoEjecucion:'entornos',Permiso:'permisos'},
      notice:()=>{},request:async(url,method='GET',body)=>{
        if(method==='PUT'){window.guidedSaved.push({url,body});return body;}
        if(url==='/config/office')return {herramientas:[{id:'tool',nombre:'Archivos',conexionId:'conn',activo:true}],agentes:[{id:'agent',nombre:'Agente'}],permisos:[{id:'perm',nombre:'Consultar'}],reglas:[]};
        if(url==='/conexiones/office')return [{id:'conn',nombre:'Docker local',tipoAdaptador:'DOCKER',activo:true}];
        if(url==='/acciones/office')return [{id:'read',nombre:'Leer',herramientaId:'tool',permisoRequeridoId:'perm',version:1,activo:true}];
        return [];
      }});`);
    await enterAdministration();
    await click('[data-tab=conexiones]');
    await click('[data-new]');
    await fill('[name=nombre]','Conexion local');
    await fill('[name=tipoAdaptador]','DOCKER');
    await evaluate('document.querySelector("[name=tipoAdaptador]").dispatchEvent(new Event("change"))');
    assert.equal(await evaluate('document.querySelector("[name=tipoAdaptador]").selectedOptions[0].textContent'),'Docker local');
    assert.equal(await evaluate('document.querySelector("[name=codigo]").closest("details").open'),false);
    await submit('.capability-editor form');
    await until('window.guidedSaved.length===1');
    assert.ok(await evaluate('window.guidedSaved[0].body.datos.codigo.startsWith("conexiones-")'));
    assert.equal(await evaluate('window.guidedSaved[0].body.datos.configuracion'),'{}');
    await click('[data-tab=herramientas]');
    await click('[data-new]');
    await fill('[name=nombre]','Mis archivos');
    await fill('[name=conexionId]','conn');
    await evaluate('document.querySelector("[name=conexionId]").dispatchEvent(new Event("change"))');
    await submit('.capability-editor form');
    await until('window.guidedSaved.length===2');
    assert.equal(await evaluate('window.guidedSaved[1].body.tipo'),'DOCKER');
    await click('[data-tab=reglas]');
    await click('[data-new]');
    await fill('[name=agenteId]','agent');
    await fill('[name=accionHerramientaId]','read');
    await evaluate('document.querySelector("[name=accionHerramientaId]").dispatchEvent(new Event("change"))');
    assert.equal(await evaluate('document.querySelector("[name=permisoId]").value'),'perm');
    assert.equal(await evaluate('document.querySelector("[name=herramientaId]").value'),'tool');
    assert.equal(await evaluate('document.querySelector("[name=nivelAutorizacion]").value'),'REQUIERE_APROBACION');
    await submit('.capability-editor form');
    await until('window.guidedSaved.length===3');
    assert.equal(await evaluate('window.guidedSaved[2].body.permisoId'),'perm');
    await click('[data-tab=acciones]');
    await click('[data-new]');
    await fill('[name=herramientaId]','tool');
    await evaluate('document.querySelector("[name=herramientaId]").dispatchEvent(new Event("change"))');
    assert.equal(await evaluate('document.querySelector("[data-worker-op]").selectedOptions[0].textContent'),'Leer un archivo');
    assert.equal(await evaluate('document.querySelector("[data-workspace-type]").tagName'),'SELECT');
    assert.equal(await evaluate('document.querySelector("[name=version]").value'),'1');
    await click('[data-tab=conexiones]');
    await click('[data-new]');
    await send('Emulation.setDeviceMetricsOverride',{width:1200,height:760,deviceScaleFactor:1,mobile:false});
    const guidedShot=await send('Page.captureScreenshot',{format:'png'});
    await writeFile('.work/guided-connection.png',Buffer.from(guidedShot.data,'base64'));
    await send('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:false});
    assert.equal(await evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
    assert.deepEqual(browserErrors,[]);
    console.log('Capabilities UI: generic shared resources, three authorization levels, secret clearing, desktop and mobile OK');
} finally { socket?.close(); edge.kill(); }
