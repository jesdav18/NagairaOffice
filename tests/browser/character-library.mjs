import { build } from '../../src/Nagaira.Office.Web/node_modules/esbuild/lib/main.js';
﻿import { spawn } from 'node:child_process';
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
    const css=await Promise.all(['scene/editor.css','forms.css'].map(p=>readFile('src/Nagaira.Office.Api/wwwroot/'+p,'utf8')));
    await send('Page.setDocumentContent',{frameId:(await send('Page.getFrameTree')).frameTree.frame.id,html:'<html><head><style>'+css.join('\n')+'</style></head><body><div id="ambient-panel"><div id="ambient-add-slot"></div></div></body></html>'});
    await evaluate(await readFile('src/Nagaira.Office.Api/wwwroot/ui.js','utf8'));
    const bundled=await build({stdin:{contents:"export {startCharacterLibrary} from './src/Nagaira.Office.Web/application/character-library';",resolveDir:process.cwd()},bundle:true,write:false,format:'iife',globalName:'Library'});
    await evaluate(bundled.outputFiles[0].text+`;window.added=[];window.disposals=0;
      const resources=['Astrid','Platon','Director'].map((nombre,i)=>({id:String(i),nombre,versiones:[{id:'v'+i,estado:'PUBLICADA',numero:1}]}));
      Library.startCharacterLibrary({configuration:async()=>({oficinas:[{id:'office'}],tamanoPagina:20}),list:async()=>resources,file:async id=>id},
      {agents:async()=>[]},{capture:()=>({instances:[]}),addCharacter:async(...args)=>window.added.push(args)},async()=>true,
      host=>({model:async bytes=>{host.textContent=bytes;return ['idle']},animate(){},dispose(){window.disposals++}}));`);
    // about:blank has an opaque origin; provide the single storage read locally.
    await evaluate("Object.defineProperty(window,'localStorage',{value:{getItem:()=>null}});void 0");
    for(const [width,height] of [[1440,900],[1366,768],[390,844],[390,500]]){
      await send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false});
      await click('#add-character');
      await until("document.querySelector('.character-counter').textContent==='1 de 3'");
      assert.equal(await evaluate("!!document.querySelector('select[name=model]')"),false);
      await click('.character-next');
      await until("document.querySelector('.character-preview').textContent==='v1'");
      assert.equal(await evaluate("document.querySelector('[name=model]').value"),'1');
      assert.equal(await evaluate("document.querySelector('[name=name]').value"),'Platon');
      await fill('[name=name]','Mi personaje');await click('.character-next');
      assert.equal(await evaluate("document.querySelector('[name=name]').value"),'Mi personaje');
      await click('.character-next');assert.equal(await evaluate("document.querySelector('[name=model]').value"),'0');
      await click('.character-previous');assert.equal(await evaluate("document.querySelector('[name=model]').value"),'2');
      assert.equal(await evaluate("(()=>{const d=document.querySelector('dialog'),f=d.querySelector('form'),p=d.querySelector('.character-preview').getBoundingClientRect(),l=d.querySelector('.character-previous').getBoundingClientRect(),r=d.querySelector('.character-next').getBoundingClientRect();return d.scrollHeight<=d.clientHeight+1&&getComputedStyle(f).overflowY==='auto'&&l.right<=p.left&&r.left>=p.right&&Math.abs((l.top+l.bottom-p.top-p.bottom)/2)<2&&!d.querySelector('.character-previous').dataset.uiIcon})()"),true,'Arrow layout or scroll owner incorrect at '+width+'x'+height);
      if(height===500)assert.equal(await evaluate("(()=>{const d=document.querySelector('dialog'),f=d.querySelector('form'),h=d.querySelector('.dialog-head');const top=h.getBoundingClientRect().top;f.scrollTop=100;return f.scrollTop>0&&h.getBoundingClientRect().top===top&&d.scrollTop===0})()"),true,'Only content should scroll');
      await submit('form');await until("!document.querySelector('dialog').open");
      assert.equal(await evaluate('window.added.at(-1)[0].id'),'2');
    }
    assert.deepEqual(browserErrors,[]);
    console.log('Carousel wrap, names, placement, preview and desktop/mobile layout: OK');
    await send('Browser.close');
} finally {socket?.close();edge.kill();}
