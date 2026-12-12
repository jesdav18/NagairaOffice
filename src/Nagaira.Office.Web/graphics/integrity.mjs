import { createHash } from 'node:crypto';

const digest = value => createHash('sha256').update(value).digest('hex');
const arrayHash = accessor => {
    if (!accessor) return null;
    const array = accessor.getArray();
    return [accessor.getType(), accessor.getNormalized(), digest(Buffer.from(array.buffer, array.byteOffset, array.byteLength))];
};

function primitiveFingerprint(primitive) {
    const semantics = primitive.listSemantics().sort();
    const attributes = semantics.map(semantic => primitive.getAttribute(semantic));
    const targets = primitive.listTargets().map(target => target.listSemantics().sort().map(semantic => [semantic, target.getAttribute(semantic)]));
    const count = attributes[0].getCount();
    const vertices = Array.from({length: count}, (_, index) => {
        const values = attributes.map(attribute => attribute.getElement(index, []));
        const morphs = targets.map(target => target.map(([semantic, attribute]) => [semantic, attribute.getElement(index, [])]));
        return digest(JSON.stringify([values, morphs]));
    });
    const indices = primitive.getIndices()?.getArray() ?? Uint32Array.from({length: count}, (_, index) => index);
    const hash = createHash('sha256');
    if (primitive.getMode() === 4) {
        for (let index = 0; index < indices.length; index += 3) {
            const corners = Array.from(indices.subarray(index, index + 3), vertex => vertices[vertex]);
            const rotations = corners.map((_, corner) => [...corners.slice(corner), ...corners.slice(0, corner)].join(''));
            hash.update(rotations.sort()[0]);
        }
    } else {
        for (const index of indices) hash.update(vertices[index]);
    }
    return {mode: primitive.getMode(), semantics, geometry: hash.digest('hex'), indices: indices.length};
}

export function describe(document) {
    const root = document.getRoot();
    const paths = new Map();
    const visit = (node, path) => {
        paths.set(node, path);
        node.listChildren().forEach((child, index) => visit(child, path + '/' + index));
    };
    root.listScenes().forEach((scene, sceneIndex) => scene.listChildren().forEach((node, index) => visit(node, sceneIndex + '/' + index)));
    const target = node => node ? paths.get(node) ?? node.getName() : null;
    const nodes = root.listNodes().map(node => ({
        path: target(node), name: node.getName(), translation: node.getTranslation(), rotation: node.getRotation(),
        scale: node.getScale(), weights: node.getWeights(), extras: node.getExtras(),
        children: node.listChildren().map(target),
        mesh: node.getMesh()?.listPrimitives().map(primitiveFingerprint),
        skin: node.getSkin() ? {
            joints: node.getSkin().listJoints().map(target), skeleton: target(node.getSkin().getSkeleton()),
            bind: arrayHash(node.getSkin().getInverseBindMatrices())
        } : null
    })).sort((a, b) => a.path.localeCompare(b.path));
    const animations = root.listAnimations().map(animation => ({
        name: animation.getName(), extras: animation.getExtras(), channels: animation.listChannels().map(channel => ({
            node: target(channel.getTargetNode()), path: channel.getTargetPath(), interpolation: channel.getSampler().getInterpolation(),
            input: arrayHash(channel.getSampler().getInput()), output: arrayHash(channel.getSampler().getOutput())
        }))
    }));
    return {nodes, animations};
}

export function statistics(document) {
    const root = document.getRoot();
    return {
        nodes: root.listNodes().length,
        meshes: root.listMeshes().length,
        materials: root.listMaterials().length,
        textures: root.listTextures().length,
        skins: root.listSkins().length,
        animations: root.listAnimations().map(animation => animation.getName()),
        vertices: root.listMeshes().flatMap(mesh => mesh.listPrimitives()).reduce((sum, primitive) => sum + primitive.getAttribute('POSITION').getCount(), 0)
    };
}

export function fingerprint(document) {
    return digest(JSON.stringify(describe(document)));
}
