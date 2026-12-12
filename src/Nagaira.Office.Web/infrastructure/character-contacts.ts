import * as T from 'three';
import type {RuntimePose,SceneDocument} from '../domain/scene';

import { CharacterRig } from './character-rig';

function bone(root: T.Object3D, name: string): T.Bone | undefined {
    return CharacterRig.for(root).bone(name);
}

export function reachHand(root: T.Object3D, side: 'L' | 'R', target: T.Vector3, forward: T.Vector3): number {
    return CharacterRig.for(root).reach(side, target, forward);
}

export class CharacterContacts {
    private readonly modified = new Set<CharacterRig>();
    private readonly forward = new T.Vector3();
    private readonly right = new T.Vector3();
    private readonly leftTarget = new T.Vector3();
    private readonly rightTarget = new T.Vector3();
    private readonly mouseTarget = new T.Vector3();
    private readonly difference = new T.Vector3();
    private readonly hold = new T.Vector3();
    private readonly mouth = new T.Vector3();
    private readonly target = new T.Vector3();
    private readonly offset = new T.Vector3();
    private readonly cupRotation = new T.Quaternion();
    private readonly cupTilt = new T.Quaternion();
    private coffeeSources: SceneDocument['instances'] = [];
    private preparedDocument?: SceneDocument;
    private preparedObjects?: Map<string, T.Object3D>;
    private furniture: { keyboard: T.Vector3; mouse: T.Vector3 }[] = [];

    restore(): void {
        for (const rig of this.modified) rig.restore();
        this.modified.clear();
    }

    private prepare(document: SceneDocument, objects: Map<string, T.Object3D>): void {
        if (this.preparedDocument === document && this.preparedObjects === objects) return;
        this.preparedDocument = document;
        this.preparedObjects = objects;
        this.targets.clear();
        this.furniture = [];
        this.coffeeSources = document.instances.filter(item => item.name.toLowerCase() === 'cafetera');
        for (const item of document.instances) {
            if (!item.name.toLowerCase().includes('accesorios escritorio')) continue;
            const object = objects.get(item.id);
            if (!object) continue;
            let keyboard: T.Object3D | undefined;
            let mouse: T.Object3D | undefined;
            object.traverse(node => {
                if (!(node instanceof T.Mesh)) return;
                if (/^teclado/i.test(node.name)) keyboard = node;
                if (/^raton/i.test(node.name)) mouse = node;
            });
            if (!keyboard || !mouse) continue;
            const keyboardBounds = new T.Box3().setFromObject(keyboard);
            const mouseBounds = new T.Box3().setFromObject(mouse);
            const keyboardPoint = keyboardBounds.getCenter(new T.Vector3());
            const mousePoint = mouseBounds.getCenter(new T.Vector3());
            keyboardPoint.y = keyboardBounds.max.y + .015;
            mousePoint.y = mouseBounds.max.y + .015;
            this.furniture.push({ keyboard: keyboardPoint, mouse: mousePoint });
        }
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
        this.prepare(document, objects);
        for(const item of this.coffeeSources) if(!this.cups.has(item.id)) {
            const home=new T.Vector3(...item.position).add(new T.Vector3(-.26,.005,.10).applyAxisAngle(new T.Vector3(0,1,0),T.MathUtils.degToRad(item.rotation)));
            const mesh=this.cup();mesh.scale.setScalar(1.25);mesh.position.copy(home);scene.add(mesh);this.cups.set(item.id,{mesh,home});
        }
        for(const cup of this.cups.values()){cup.mesh.position.copy(cup.home);cup.mesh.quaternion.identity();}
        for(const pose of poses) {
            if(!pose.walkClip)continue;
            const root=objects.get(pose.id),current=mixers.get(pose.id);if(!root||!current)continue;
            const rig = CharacterRig.for(root);
            rig.capture();
            this.modified.add(rig);
            const hiddenCup=bone(root,'prop.cup');if(hiddenCup)hiddenCup.scale.setScalar(.001);
            const forward = this.forward.set(0, 0, 1).applyQuaternion(root.quaternion);
            const right = this.right.set(1, 0, 0).applyQuaternion(root.quaternion);
            if(current.clip==='work'&&!pose.carryCup) {
                let targets=this.targets.get(pose.interactionId??pose.id);
                if(!targets) {
                    let keyboard:T.Vector3|undefined,mouse:T.Vector3|undefined,best=Infinity;
                    for (const furniture of this.furniture) {
                        const distance = furniture.keyboard.distanceTo(root.position);
                        if (distance < best) {
                            best = distance;
                            keyboard = furniture.keyboard;
                            mouse = furniture.mouse;
                        }
                    }
                    if(keyboard&&mouse&&best<1.8){targets={keyboard,mouse};this.targets.set(pose.interactionId??pose.id,targets);}
                }
                if(targets) {
                    const hips=bone(root,'hips');if(hips)hips.position.z+=.27;
                    root.updateMatrixWorld(true);
                    const left=this.leftTarget.copy(targets.keyboard).addScaledVector(right,-.075);left.y+=Math.sin(now*.025)*.003;
                    const cycle=(now%10000)/1000;
                    const mouseAmount=cycle>=5?Math.min(1,(cycle-5)/.6):Math.max(0,1-cycle/.6);
                    const mouseOnLeft=this.difference.copy(targets.mouse).sub(targets.keyboard).dot(right)<0;
                    const mouseTarget=this.mouseTarget.copy(targets.mouse).addScaledVector(right,Math.sin(now*.002)*.012);
                    const r=this.rightTarget.copy(targets.keyboard).addScaledVector(right,.075);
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
                const hold=root.localToWorld(this.hold.set(.27,1.05+(sipping?-.11:0),.29));
                const mouth=(head ? head.getWorldPosition(this.mouth) : this.mouth.copy(hold)).addScaledVector(forward,.25).addScaledVector(right,.10).add(this.offset.set(0,.13,0));
                const target=current.clip==='reach'&&pose.interactionId===pose.cupSourceId?this.target.copy(cup.home).add(this.offset.set(.04,.06,0)):hold.lerp(mouth,amount);
                reachHand(root,'R',target,forward);root.updateMatrixWorld(true);
                cup.mesh.position.copy(hand.getWorldPosition(this.target)).addScaledVector(forward,.08).addScaledVector(right,.075).add(this.offset.set(0,-.065,0));
                cup.mesh.quaternion.copy(root.quaternion).multiply(this.cupRotation.setFromAxisAngle(this.offset.set(0,1,0),Math.PI)).multiply(this.cupTilt.setFromAxisAngle(this.offset.set(1,0,0),-.35*amount));
            } else if(current.clip==='collect'||current.clip==='prepare_coffee') {
                const hips=bone(root,'hips');if(hips)hips.position.z+=.23;
                const spine=bone(root,'spine');if(spine)spine.rotation.x+=.4;
                reachHand(root,'R',this.target.copy(cup.home).add(this.offset.set(.06,.05,0)),forward);
            }
        }
    }
    clear(): void {
        this.restore();
        for (const cup of this.cups.values()) cup.mesh.removeFromParent();
        this.cups.clear();
        this.targets.clear();
        this.geometries.forEach(geometry => geometry.dispose());
        this.geometries = [];
        this.preparedDocument = undefined;
        this.preparedObjects = undefined;
        this.furniture = [];
        this.coffeeSources = [];
    }

    dispose(): void {
        this.clear();
        this.material.dispose();
        this.coffeeMaterial.dispose();
    }
}
