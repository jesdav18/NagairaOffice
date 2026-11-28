import assert from 'node:assert/strict';
import { build } from '../../src/Nagaira.Office.Web/node_modules/esbuild/lib/main.js';

const bundle = await build({stdin:{contents:"export {startConstruction} from './src/Nagaira.Office.Web/application/construction-editor'; export {startAmbient} from './src/Nagaira.Office.Web/application/ambient-office';",resolveDir:process.cwd()},bundle:true,write:false,platform:'node',format:'esm',plugins:[{name:'unused-dialog',setup(build){build.onResolve({filter:/^sweetalert2$/},()=>({path:'dialog',namespace:'test'}));build.onLoad({filter:/.*/,namespace:'test'},()=>({contents:'export default {fire(){throw new Error("Unexpected dialog")}}'}));}}]});
const {startConstruction,startAmbient}=await import('data:text/javascript;base64,'+Buffer.from(bundle.outputFiles[0].text).toString('base64'));
class Element extends EventTarget {
    value='0'; hidden=true; dataset={}; options=[];
    elements={namedItem:name=>element('field:'+name)};
    setAttribute(){} replaceChildren(){} querySelectorAll(){return [];} focus(){}
    click(){this.dispatchEvent(new Event('click'));}
}
const elements=new Map();
function element(id){if(!elements.has(id))elements.set(id,new Element());return elements.get(id);}
const classes=new Set();
globalThis.window=new EventTarget();
globalThis.document=Object.assign(new EventTarget(),{getElementById:element,body:{classList:{add:v=>classes.add(v),remove:v=>classes.delete(v),contains:v=>classes.has(v)}}});
const savedInterval=globalThis.setInterval;
globalThis.setInterval=()=>0;
let visiblePosition=[9,0,9];
startAmbient({}, {dirty:()=>false,poses:value=>{if(value===null)visiblePosition=[0,0,0];},onSelection(){}},async()=>true);
globalThis.setInterval=savedInterval;
let previewPosition;
const renderer={pointer(){},preview(value){if(value)previewPosition=[...visiblePosition];},showGrid(){},update:async()=>{}};
const bytes=new Uint8Array([1,2,3]);
const hash=Buffer.from(await crypto.subtle.digest('SHA-256',bytes)).toString('hex');
const editor=startConstruction(renderer,{file:async()=>bytes},()=>{});
editor.reset({document:{instances:[],surfaces:[]},resources:[],binaries:new Map(),images:new Map()});
await editor.use({nombre:'Director',tipo:'PERSONAJE'},{id:'director',estado:'PUBLICADA',mime:'model/gltf-binary',hash,manifiestoJson:JSON.stringify({animaciones:[{nombre:'idle'},{nombre:'walk'}]})},{name:'Director',agentId:null});
assert.ok(classes.has('building'));
assert.deepEqual(previewPosition,[0,0,0],'Catalog placement must restore saved positions before preview');
element('open-editor').click();
assert.equal(classes.has('building'),false);
visiblePosition=[9,0,9];
element('open-editor').click();
assert.deepEqual(visiblePosition,[0,0,0],'Manual construction must also restore saved positions');
console.log('Catalog placement and manual construction restore saved actor positions: OK');
