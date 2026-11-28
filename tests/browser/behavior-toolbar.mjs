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
    const css=await Promise.all(['office.css','forms.css','behavior.css','settings.css'].map(p=>readFile(root+p,'utf8')));
    await send('Emulation.setDeviceMetricsOverride',{width:1200,height:720,deviceScaleFactor:1,mobile:false});
    await send('Page.setDocumentContent',{frameId:(await send('Page.getFrameTree')).frameTree.frame.id,html:'<html><head><style>'+css.join('\n')+'</style></head><body class="settings-page"><aside></aside><main><header class="settings-tools"><button id="refresh">Actualizar</button><details id="page-help"><summary>Info</summary></details></header><section id="content"></section></main></body></html>'});
    await evaluate(await readFile(root+'behavior.js','utf8'));
    await evaluate(`window.openBehavior({officeId:'test',host:document.querySelector('#content'),request:async()=>({profiles:[{Id:'p',Nombre:'Oficina',Actividades:[],Reacciones:[]}],environment:{PerfilPredeterminadoId:'p'},characters:[],routines:Array.from({length:20},(_,i)=>({Id:String(i),Nombre:"Actividad "+i})),assignments:[]}),notice:async()=>{},isCurrent:()=>true})`);
    await until("!!document.querySelector('.settings-tools .behavior-tabs')");
    const positions=await evaluate(`(()=>{const a=document.querySelector('.behavior-tabs').getBoundingClientRect(),b=document.querySelector('#refresh').getBoundingClientRect();return {tabs:a.y+a.height/2,refresh:b.y+b.height/2,count:document.querySelectorAll('.behavior-tabs').length}})()`);
    assert.ok(Math.abs(positions.tabs-positions.refresh)<2,JSON.stringify(positions));
    assert.equal(positions.count,1);
    const scrolling=await evaluate(`(()=>{const main=document.querySelector('main'),content=document.querySelector('#content'),bar=document.querySelector('.settings-tools');const y=bar.getBoundingClientRect().top;content.scrollTop=150;return {overflow:getComputedStyle(main).overflowY,scrolled:content.scrollTop,stable:y===bar.getBoundingClientRect().top}})()`);
    assert.equal(scrolling.overflow,'hidden');
    assert.ok(scrolling.scrolled>0);
    assert.equal(scrolling.stable,true);
    assert.equal(await evaluate("document.querySelector('#office-settings-panel').hidden"),true);
    await click('#office-settings-toggle');
    assert.equal(await evaluate("document.querySelector('#office-settings-panel').hidden"),false);
    await click('#office-settings-toggle');
    assert.equal(await evaluate("document.querySelector('#office-settings-panel').hidden"),true);
    assert.equal(await evaluate("document.querySelector('#office-settings-toggle').nextElementSibling.id"),'page-help');
    await click('[data-tab="characters"]');
    assert.equal(await evaluate("document.querySelector('#office-settings-toggle')===null"),true);
    assert.equal(await evaluate("document.querySelectorAll('.settings-tools .behavior-tabs').length"),1);
    const historyScroll=await evaluate(`(()=>{const content=document.querySelector('#content');content.innerHTML='<table>'+Array.from({length:60},(_,i)=>'<tr><td>Registro '+i+'</td></tr>').join('')+'</table>';const bar=document.querySelector('.settings-tools'),top=bar.getBoundingClientRect().top;content.scrollTop=150;return {scrolled:content.scrollTop,stable:top===bar.getBoundingClientRect().top,outer:document.querySelector('main').scrollHeight<=document.querySelector('main').clientHeight}})()`);
    assert.ok(historyScroll.scrolled>0);
    assert.equal(historyScroll.stable,true);
    assert.equal(historyScroll.outer,true);
    console.log('Settings content scrolls independently; toolbar remains fixed: OK');
} finally { socket?.close(); edge.kill(); }
