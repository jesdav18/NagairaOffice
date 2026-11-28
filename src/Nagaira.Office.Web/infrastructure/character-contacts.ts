import * as T from 'three';
import type {RuntimePose,SceneDocument} from '../domain/scene';

const key=(name:string)=>name.toLowerCase().replace(/[^a-z]/g,'');
function bone(root:T.Object3D,name:string):T.Bone|undefined {
    let found:T.Bone|undefined;root.traverse(n=>{if(n instanceof T.Bone && key(n.name)===key(name))found=n;});return found;
}
/** Place the fingertips on a world-space furniture anchor after applying the body animation. */
export function reachHand(root:T.Object3D,side:'L'|'R',target:T.Vector3,forward:T.Vector3):number {
    const shoulder=bone(root,'upper_arm.'+side),elbow=bone(root,'forearm.'+side),hand=bone(root,'hand.'+side);
    if(!shoulder||!elbow||!hand)return Infinity;
    root.updateMatrixWorld(true);
    const contactDistance=hand.userData.nagairaContactDistance ?? .075;
    const contactDirection=hand.userData.nagairaContactDirection;
    const localForward=Array.isArray(contactDirection)?new T.Vector3(...contactDirection as [number,number,number]).normalize():new T.Vector3(0,1,0);
    const wrist=target.clone().addScaledVector(forward,-contactDistance*root.scale.x);
    for(let iteration=0;iteration<12;iteration++) for(const joint of [elbow,shoulder]) {
        const origin=joint.getWorldPosition(new T.Vector3()),from=hand.getWorldPosition(new T.Vector3()).sub(origin),to=wrist.clone().sub(origin);
        if(from.lengthSq()<1e-8||to.lengthSq()<1e-8)continue;
        const delta=new T.Quaternion().setFromUnitVectors(from.normalize(),to.normalize());
        const world=joint.getWorldQuaternion(new T.Quaternion()).premultiply(delta);
        joint.quaternion.copy(joint.parent!.getWorldQuaternion(new T.Quaternion()).invert().multiply(world));root.updateMatrixWorld(true);
    }
    hand.quaternion.copy(hand.parent!.getWorldQuaternion(new T.Quaternion()).invert().multiply(new T.Quaternion().setFromUnitVectors(localForward,forward)));
    root.updateMatrixWorld(true);return hand.getWorldPosition(new T.Vector3()).distanceTo(wrist);
}
export class CharacterContacts {
    private originals=new Map<T.Bone,{position:T.Vector3;quaternion:T.Quaternion;scale:T.Vector3}>();
    /** Undo procedural contacts before the mixer evaluates the next frame.
     * Constant animation tracks may not write their value again, so offsets must
     * never be left on the skeleton between frames. */
    restore():void {
        for(const [joint,pose] of this.originals){joint.position.copy(pose.position);joint.quaternion.copy(pose.quaternion);joint.scale.copy(pose.scale);}
        this.originals.clear();
    }
    private cups=new Map<string,{mesh:T.Group;home:T.Vector3}>();
    private targets=new Map<string,{keyboard:T.Vector3;mouse:T.Vector3}>();
    private material=new T.MeshStandardMaterial({color:'#eee7d9',roughness:.28});
    private coffeeMaterial=new T.MeshStandardMaterial({color:'#352116',roughness:.4});
    private geometries:T.BufferGeometry[]=[];
    private cup():T.Group {
        const group=new T.Group();
        const shape=new T.LatheGeometry([new T.Vector2(.033,0),new T.Vector2(.043,.006),new T.Vector2(.047,.09),new T.Vector2(.040,.09),new T.Vector2(.036,.012),new T.Vector2(0,.012)],24);
        const handle=new T.TorusGeometry(.027,.007,8,20),liquid=new T.CylinderGeometry(.038,.038,.002,24);
        this.geometries.push(shape,handle,liquid);group.add(new T.Mesh(shape,this.material));
        const h=new T.Mesh(handle,this.material);h.position.set(.06,.052,0);group.add(h);
        const coffee=new T.Mesh(liquid,this.coffeeMaterial);coffee.position.y=.076;group.add(coffee);
        group.traverse(n=>{if(n instanceof T.Mesh)n.castShadow=true;});return group;
    }
    update(poses:RuntimePose[],objects:Map<string,T.Object3D>,document:SceneDocument|undefined,scene:T.Object3D,now:number,mixers:Map<string,{mixer:T.AnimationMixer;clip:string}>):void {
        if(!document)return;
        scene.updateMatrixWorld(true);
        for(const item of document.instances.filter(i=>i.name.toLowerCase()==='cafetera')) if(!this.cups.has(item.id)) {
            const home=new T.Vector3(...item.position).add(new T.Vector3(-.26,.005,.10).applyAxisAngle(new T.Vector3(0,1,0),T.MathUtils.degToRad(item.rotation)));
            const mesh=this.cup();mesh.scale.setScalar(1.25);mesh.position.copy(home);scene.add(mesh);this.cups.set(item.id,{mesh,home});
        }
        for(const cup of this.cups.values()){cup.mesh.position.copy(cup.home);cup.mesh.quaternion.identity();}
        for(const pose of poses) {
            if(!pose.walkClip)continue;
            const root=objects.get(pose.id),current=mixers.get(pose.id);if(!root||!current)continue;
            root.traverse(n=>{if(n instanceof T.Bone)this.originals.set(n,{position:n.position.clone(),quaternion:n.quaternion.clone(),scale:n.scale.clone()});});
            const hiddenCup=bone(root,'prop.cup');if(hiddenCup)hiddenCup.scale.setScalar(.001);
            const forward=new T.Vector3(0,0,1).applyQuaternion(root.quaternion),right=new T.Vector3(1,0,0).applyQuaternion(root.quaternion);
            if(current.clip==='work'&&!pose.carryCup) {
                let targets=this.targets.get(pose.interactionId??pose.id);
                if(!targets) {
                    let keyboard:T.Vector3|undefined,mouse:T.Vector3|undefined,best=Infinity;
                    for(const item of document.instances.filter(i=>i.name.toLowerCase().includes('accesorios escritorio'))) {
                        const object=objects.get(item.id);if(!object)continue;
                        let k:T.Object3D|undefined,m:T.Object3D|undefined;
                        object.traverse(n=>{if(n instanceof T.Mesh){if(/^teclado/i.test(n.name))k=n;if(/^raton/i.test(n.name))m=n;}});
                        if(!k||!m)continue;
                        const kb=new T.Box3().setFromObject(k),mb=new T.Box3().setFromObject(m),point=kb.getCenter(new T.Vector3());point.y=kb.max.y+.015;
                        const d=point.distanceTo(root.position);if(d<best){best=d;keyboard=point;mouse=mb.getCenter(new T.Vector3());mouse.y=mb.max.y+.015;}
                    }
                    if(keyboard&&mouse&&best<1.8){targets={keyboard,mouse};this.targets.set(pose.interactionId??pose.id,targets);}
                }
                if(targets) {
                    const hips=bone(root,'hips');if(hips)hips.position.z+=.27;
                    root.updateMatrixWorld(true);
                    const left=targets.keyboard.clone().addScaledVector(right,-.075);left.y+=Math.sin(now*.025)*.003;
                    const cycle=(now%10000)/1000;
                    const mouseAmount=cycle>=5?Math.min(1,(cycle-5)/.6):Math.max(0,1-cycle/.6);
                    const mouseOnLeft=targets.mouse.clone().sub(targets.keyboard).dot(right)<0;
                    const mouseTarget=targets.mouse.clone().addScaledVector(right,Math.sin(now*.002)*.012);
                    const r=targets.keyboard.clone().addScaledVector(right,.075);
                    if(mouseOnLeft){left.lerp(mouseTarget,mouseAmount);r.lerp(targets.keyboard,mouseAmount);}
                    else {r.lerp(mouseTarget,mouseAmount);left.lerp(targets.keyboard,mouseAmount);}
                    reachHand(root,'L',left,forward);reachHand(root,'R',r,forward);
                }
            }
            const cup=pose.cupSourceId ? this.cups.get(pose.cupSourceId) : undefined;
            if(!cup)continue;
            const hand=bone(root,'hand.R');if(!hand)continue;
            if(pose.carryCup) {
                const head=bone(root,'head');root.updateMatrixWorld(true);
                const sipping=current.clip==='rest';
                const amount=sipping?Math.pow(Math.max(0,Math.sin(now*.0012)),2):0;
                const hold=root.localToWorld(new T.Vector3(.27,1.05+(sipping?-.11:0),.29));
                const mouth=(head?.getWorldPosition(new T.Vector3())??hold.clone()).addScaledVector(forward,.25).addScaledVector(right,.10).add(new T.Vector3(0,.13,0));
                const target=current.clip==='reach'&&pose.interactionId===pose.cupSourceId?cup.home.clone().add(new T.Vector3(.04,.06,0)):hold.lerp(mouth,amount);
                reachHand(root,'R',target,forward);root.updateMatrixWorld(true);
                cup.mesh.position.copy(hand.getWorldPosition(new T.Vector3())).addScaledVector(forward,.08).addScaledVector(right,.075).add(new T.Vector3(0,-.065,0));
                cup.mesh.quaternion.copy(root.quaternion).multiply(new T.Quaternion().setFromAxisAngle(new T.Vector3(0,1,0),Math.PI)).multiply(new T.Quaternion().setFromAxisAngle(new T.Vector3(1,0,0),-.35*amount));
            } else if(current.clip==='collect'||current.clip==='prepare_coffee') {
                const hips=bone(root,'hips');if(hips)hips.position.z+=.23;
                const spine=bone(root,'spine');if(spine)spine.rotation.x+=.4;
                reachHand(root,'R',cup.home.clone().add(new T.Vector3(.06,.05,0)),forward);
            }
        }
    }
    clear():void {this.restore();for(const cup of this.cups.values())cup.mesh.removeFromParent();this.cups.clear();this.targets.clear();this.geometries.forEach(g=>g.dispose());this.geometries=[];}
    dispose():void {this.clear();this.material.dispose();this.coffeeMaterial.dispose();}
}
