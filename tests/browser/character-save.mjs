import assert from 'node:assert/strict';
import { build } from '../../src/Nagaira.Office.Web/node_modules/esbuild/lib/main.js';

const bundle = await build({stdin:{contents:"export {startConstruction} from './src/Nagaira.Office.Web/application/construction-editor'; export {startAmbient} from './src/Nagaira.Office.Web/application/ambient-office';",resolveDir:process.cwd()},bundle:true,write:false,platform:'node',format:'esm',plugins:[{name:'unused-dialog',setup(build){build.onResolve({filter:/^sweetalert2$/},()=>({path:'dialog',namespace:'test'}));build.onLoad({filter:/.*/,namespace:'test'},()=>({contents:'export default {fire(){return Promise.resolve()}}'}));}}]});
const {startConstruction,startAmbient}=await import('data:text/javascript;base64,'+Buffer.from(bundle.outputFiles[0].text).toString('base64'));
class Element {
 value=''; hidden=true; disabled=false; dataset={}; handlers={}; textContent='';
 elements={namedItem:name=>element('field:'+name)};
 addEventListener(name,handler){this.handlers[name]=handler;}
 querySelector(){return element('submit');}
 close(){this.closed=true;}
}
const elements=new Map();
function element(id){if(!elements.has(id))elements.set(id,new Element());return elements.get(id);}
globalThis.window=new Element();
globalThis.document=Object.assign(new Element(),{getElementById:element,body:{classList:{contains:()=>false}}});
const interval=globalThis.setInterval;globalThis.setInterval=()=>0;
let captured, saves=0, outcome=true;
startAmbient({}, {onSelection(){},configureActor:async(id,actor)=>{captured=actor;return true;}},async()=>true,async()=>{saves++;if(outcome==='error')throw Error('Storage unavailable');return outcome;});
globalThis.setInterval=interval;
element('actor-dialog').dataset.actor='platon';
element('field:jobTitle').value='  Desarrollador  ';
element('field:speed').value='0.8';element('field:radius').value='0.2';
await element('actor-form').handlers.submit({preventDefault(){}});
assert.equal(captured.jobTitle,'Desarrollador');assert.equal(saves,1);assert.equal(element('actor-dialog').closed,true);
for(const failure of [false,'error']){
 outcome=failure;element('actor-dialog').closed=false;
 await element('actor-form').handlers.submit({preventDefault(){}});
 assert.equal(element('actor-dialog').closed,false);
 assert.ok(element('actor-notice').textContent.length>0);
 assert.equal(element('submit').disabled,false);
}
console.log('Character configuration saves directly and keeps the form open on save failure: OK');
