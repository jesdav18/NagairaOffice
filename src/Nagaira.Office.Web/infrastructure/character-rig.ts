import * as T from 'three';

interface BonePose {
    bone: T.Bone;
    position: T.Vector3;
    quaternion: T.Quaternion;
    scale: T.Vector3;
}

export class CharacterRig {
    private static readonly rigs = new WeakMap<T.Object3D, CharacterRig>();
    private readonly bones = new Map<string, T.Bone>();
    private readonly poses: BonePose[] = [];
    private readonly origin = new T.Vector3();
    private readonly from = new T.Vector3();
    private readonly to = new T.Vector3();
    private readonly wrist = new T.Vector3();
    private readonly localForward = new T.Vector3();
    private readonly delta = new T.Quaternion();
    private readonly world = new T.Quaternion();
    private readonly parent = new T.Quaternion();
    private readonly handPosition = new T.Vector3();

    private constructor(private readonly root: T.Object3D) {
        root.traverse(node => {
            if (!(node instanceof T.Bone)) return;
            this.bones.set(this.key(node.name), node);
            this.poses.push({
                bone: node,
                position: new T.Vector3(),
                quaternion: new T.Quaternion(),
                scale: new T.Vector3()
            });
        });
    }

    static for(root: T.Object3D): CharacterRig {
        let rig = this.rigs.get(root);
        if (!rig) {
            rig = new CharacterRig(root);
            this.rigs.set(root, rig);
        }
        return rig;
    }

    private key(name: string): string {
        return name.toLowerCase().replace(/[^a-z]/g, '');
    }

    bone(name: string): T.Bone | undefined {
        return this.bones.get(this.key(name));
    }

    capture(): void {
        for (const pose of this.poses) {
            pose.position.copy(pose.bone.position);
            pose.quaternion.copy(pose.bone.quaternion);
            pose.scale.copy(pose.bone.scale);
        }
    }

    restore(): void {
        for (const pose of this.poses) {
            pose.bone.position.copy(pose.position);
            pose.bone.quaternion.copy(pose.quaternion);
            pose.bone.scale.copy(pose.scale);
        }
    }

    reach(side: 'L' | 'R', target: T.Vector3, forward: T.Vector3): number {
        const shoulder = this.bone('upper_arm.' + side);
        const elbow = this.bone('forearm.' + side);
        const hand = this.bone('hand.' + side);
        if (!shoulder || !elbow || !hand) return Infinity;
        this.root.updateWorldMatrix(true, true);
        const contactDistance = hand.userData.nagairaContactDistance ?? .075;
        const contactDirection = hand.userData.nagairaContactDirection;
        if (Array.isArray(contactDirection)) {
            this.localForward.fromArray(contactDirection).normalize();
        } else {
            this.localForward.set(0, 1, 0);
        }
        this.wrist.copy(target).addScaledVector(forward, -contactDistance * this.root.scale.x);
        for (let iteration = 0; iteration < 12; iteration++) {
            this.rotateJoint(elbow, hand);
            this.rotateJoint(shoulder, hand);
        }
        hand.parent!.getWorldQuaternion(this.parent).invert();
        this.delta.setFromUnitVectors(this.localForward, forward);
        hand.quaternion.copy(this.parent.multiply(this.delta));
        hand.updateWorldMatrix(false, true);
        return hand.getWorldPosition(this.handPosition).distanceTo(this.wrist);
    }

    private rotateJoint(joint: T.Bone, hand: T.Bone): void {
        joint.getWorldPosition(this.origin);
        hand.getWorldPosition(this.from).sub(this.origin);
        this.to.copy(this.wrist).sub(this.origin);
        if (this.from.lengthSq() < 1e-8 || this.to.lengthSq() < 1e-8) return;
        this.delta.setFromUnitVectors(this.from.normalize(), this.to.normalize());
        joint.getWorldQuaternion(this.world).premultiply(this.delta);
        joint.parent!.getWorldQuaternion(this.parent).invert();
        joint.quaternion.copy(this.parent.multiply(this.world));
        joint.updateWorldMatrix(false, true);
    }
}
