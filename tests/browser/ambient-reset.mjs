import assert from 'node:assert/strict';
import {build} from '../../src/Nagaira.Office.Web/node_modules/esbuild/lib/main.js';

const bundle=await build({stdin:{contents:`
export {ThreeSceneRenderer} from './src/Nagaira.Office.Web/infrastructure/three-scene-renderer';
export {CharacterContacts} from './src/Nagaira.Office.Web/infrastructure/character-contacts';
export * as T from './src/Nagaira.Office.Web/node_modules/three/build/three.module.js';
`,resolveDir:process.cwd()},bundle:true,write:false,platform:'node',format:'esm'});
const {ThreeSceneRenderer,CharacterContacts,T}=await import('data:text/javascript;base64,'+Buffer.from(bundle.outputFiles[0].text).toString('base64'));

for(const poses of [null,[]]) {
    const actor=new T.Group(),hips=new T.Bone();hips.name='hips';actor.add(hips);
    actor.position.set(9,1,9);actor.userData.selection={position:[9,1,9]};
    const clip=new T.AnimationClip('work',1,[new T.NumberKeyframeTrack('hips.position[z]',[0,1],[.5,.5])]);
    const mixer=new T.AnimationMixer(actor);mixer.clipAction(clip).play();mixer.update(.1);
    assert.equal(hips.position.z,.5);
    const document={instances:[{id:'actor',name:'Actor',position:[1,0,2],rotation:90}]};
    const objects=new Map([['actor',actor]]),mixers=new Map([['actor',{mixer,clip:'work',loop:true}]]);
    const contacts=new CharacterContacts();
    contacts.update([{id:'actor',walkClip:'walk'}],objects,document,actor,0,mixers);
    const renderer=Object.assign(Object.create(ThreeSceneRenderer.prototype),{
        contacts,objects,mixers,document,doorHinges:new Map(),deviceScreens:new Map(),
        badges:new Map(),motion:new Map(),lastPoseAt:0,
    });
    renderer.animate(poses);
    // The next render tick must not restore the old seated pose after shutdown.
    contacts.restore();
    assert.equal(hips.position.z,0,'Stopped actors must keep their original standing pose');
    assert.equal(mixers.size,0);
    if(poses===null){assert.deepEqual(actor.position.toArray(),[1,0,2]);assert.equal(actor.rotation.y,Math.PI/2);}
    // A new ambient session must still be able to animate the same skeleton.
    const resumed=new T.AnimationMixer(actor);resumed.clipAction(clip).play();resumed.update(.1);
    assert.equal(hips.position.z,.5);
    contacts.dispose();
}
console.log('Ambient shutdown and actor removal restore bones; animation resumes: OK');
