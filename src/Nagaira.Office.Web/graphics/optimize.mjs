import { NodeIO, PropertyType } from '@gltf-transform/core';
import { ALL_EXTENSIONS, EXTMeshoptCompression, EXTTextureWebP } from '@gltf-transform/extensions';
import { dedup, weld } from '@gltf-transform/functions';
import { MeshoptEncoder, MeshoptDecoder } from 'meshoptimizer';
import sharp from 'sharp';
import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { resolve, join } from 'node:path';
import { createHash } from 'node:crypto';
import { describe, fingerprint, statistics } from './integrity.mjs';

const [inventoryPath, sourceDirectory, destinationDirectory] = process.argv.slice(2);
if (!inventoryPath || !sourceDirectory || !destinationDirectory) throw new Error('Use: optimize.mjs inventory.json original-directory destination-directory');
const source = resolve(sourceDirectory);
const destination = resolve(destinationDirectory);
if (source === destination) throw new Error('The destination must be separate from the originals.');
const inventory = JSON.parse(await readFile(inventoryPath, 'utf8'));
const resources = [...new Map(inventory.resources.filter(resource => resource.mime === 'model/gltf-binary').map(resource => [resource.hash, resource])).values()];
resources.sort((left, right) => right.bytes - left.bytes);
await Promise.all([MeshoptEncoder.ready, MeshoptDecoder.ready, mkdir(destination, {recursive: true})]);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({'meshopt.encoder': MeshoptEncoder, 'meshopt.decoder': MeshoptDecoder});
const hash = bytes => createHash('sha256').update(bytes).digest('hex');
const textureResults = new Map();
const entries = [];
const retained = [];

function preserveTransforms(original, encoded) {
    const source = JSON.parse(Buffer.from(original).subarray(20, 20 + Buffer.from(original).readUInt32LE(12)).toString('utf8'));
    const buffer = Buffer.from(encoded);
    const jsonLength = buffer.readUInt32LE(12);
    const output = JSON.parse(buffer.subarray(20, 20 + jsonLength).toString('utf8'));
    if (source.nodes.length !== output.nodes.length) throw new Error('Node count changed.');
    for (let index = 0; index < source.nodes.length; index++) {
        if (source.nodes[index].name !== output.nodes[index].name) throw new Error('Node identity changed.');
        for (const property of ['translation', 'rotation', 'scale', 'matrix']) {
            delete output.nodes[index][property];
            if (source.nodes[index][property]) output.nodes[index][property] = source.nodes[index][property];
        }
    }
    const json = Buffer.from(JSON.stringify(output));
    const padded = Buffer.alloc(Math.ceil(json.length / 4) * 4, ' ');
    json.copy(padded);
    const binary = buffer.subarray(20 + jsonLength);
    const header = Buffer.from(buffer.subarray(0, 20));
    header.writeUInt32LE(20 + padded.length + binary.length, 8);
    header.writeUInt32LE(padded.length, 12);
    return Buffer.concat([header, padded, binary]);
}

async function optimizeTexture(texture) {
    const image = texture.getImage();
    if (!image || texture.getMimeType() !== 'image/png') return;
    const identity = hash(image);
    let result = textureResults.get(identity);
    if (!result) {
        const original = await sharp(image).ensureAlpha().raw().toBuffer({resolveWithObject: true});
        const webp = await sharp(image).webp({lossless: true}).toBuffer();
        const decoded = await sharp(webp).ensureAlpha().raw().toBuffer({resolveWithObject: true});
        const identical = original.info.width === decoded.info.width && original.info.height === decoded.info.height && original.data.equals(decoded.data);
        result = identical && webp.length < image.length ? {image: webp, mime: 'image/webp'} : {image, mime: texture.getMimeType()};
        textureResults.set(identity, result);
    }
    texture.setImage(result.image).setMimeType(result.mime);
}

for (const resource of resources) {
    if (!/^[a-f0-9]{32}$/i.test(resource.key)) throw new Error('Invalid source storage key.');
    const bytes = await readFile(join(source, resource.key + '.asset'));
    if (hash(bytes) !== resource.hash) throw new Error('Original hash mismatch: ' + resource.name);
    const document = await io.readBinary(bytes);
    const before = statistics(document);
    const originalFingerprint = fingerprint(document);
    await document.transform(weld(), dedup({keepUniqueNames: true, propertyTypes: [PropertyType.ACCESSOR, PropertyType.MESH, PropertyType.TEXTURE, PropertyType.MATERIAL]}));
    for (const texture of document.getRoot().listTextures()) await optimizeTexture(texture);
    if (document.getRoot().listTextures().some(texture => texture.getMimeType() === 'image/webp')) document.createExtension(EXTTextureWebP).setRequired(true);
    document.createExtension(EXTMeshoptCompression).setRequired(true).setEncoderOptions({method: EXTMeshoptCompression.EncoderMethod.QUANTIZE});
    let optimized = preserveTransforms(bytes, await io.writeBinary(document));
    if (optimized.length >= bytes.length) {
        document.getRoot().listExtensionsUsed().find(extension => extension.extensionName === 'EXT_meshopt_compression')?.dispose();
        optimized = preserveTransforms(bytes, await io.writeBinary(document));
    }
    const restored = await io.readBinary(optimized);
    if (fingerprint(restored) !== originalFingerprint) {
        const original = describe(await io.readBinary(bytes));
        const after = describe(restored);
        console.error(JSON.stringify({original, after}));
        throw new Error('Geometry, hierarchy, skeleton or animation changed: ' + resource.name);
    }
    if (optimized.length >= bytes.length) {
        retained.push({originalHash: resource.hash, name: resource.name, bytes: bytes.length});
        console.log(JSON.stringify({name: resource.name, retainedOriginal: true, bytes: bytes.length}));
        continue;
    }
    const optimizedHash = hash(optimized);
    const file = optimizedHash + '.glb';
    await writeFile(join(destination, file), optimized, {flag: 'wx'}).catch(error => { if (error.code !== 'EEXIST') throw error; });
    const entry = {
        originalHash: resource.hash, hash: optimizedHash, file, originalBytes: bytes.length, bytes: optimized.length,
        name: resource.name, license: resource.license, author: resource.author,
        integrity: originalFingerprint, before, after: statistics(restored)
    };
    entries.push(entry);
    console.log(JSON.stringify({name: resource.name, before: bytes.length, after: optimized.length, reduction: (1 - optimized.length / bytes.length) * 100}));
}
await writeFile(join(destination, 'manifest.json'), JSON.stringify({schemaVersion: 1, encoding: 'lossless', entries, retained}, null, 2));
console.log(JSON.stringify({models: resources.length, variants: entries.length, retained: retained.length, before: entries.reduce((sum, item) => sum + item.originalBytes, 0) + retained.reduce((sum, item) => sum + item.bytes, 0), after: entries.reduce((sum, item) => sum + item.bytes, 0) + retained.reduce((sum, item) => sum + item.bytes, 0)}));
