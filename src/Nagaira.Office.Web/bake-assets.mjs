import { NodeIO, getBounds } from '@gltf-transform/core';
import { ALL_EXTENSIONS } from '@gltf-transform/extensions';
import { mkdir, readdir, writeFile } from 'node:fs/promises';
import { resolve, join } from 'node:path';
import { createHash } from 'node:crypto';

const source = resolve(process.argv[2]);
const destination = resolve(process.argv[3]);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const resources = [];
await mkdir(destination, { recursive: true });
for (const name of await readdir(source)) {
    const document = await io.read(join(source, name, name + '.gltf'));
    const bounds = getBounds(document.getRoot().listScenes()[0]);
    const bytes = await io.writeBinary(document);
    const hash = createHash('sha256').update(bytes).digest('hex');
    const file = name + '.v1.glb';
    await writeFile(join(destination, file), bytes);
    resources.push({ id: name + ':1', scope: 'GLOBAL', uri: '/scene/assets/' + file, sha256: hash,
        bounds, pivot: [(bounds.min[0] + bounds.max[0]) / 2, bounds.min[1], (bounds.min[2] + bounds.max[2]) / 2],
        license: 'CC0-1.0', source: 'https://polyhaven.com/a/' + name });
    console.log(name, bounds, bytes.length);
}
await writeFile(join(destination, '../resources.json'), JSON.stringify({ schemaVersion: 1, resources }, null, 2));
await writeFile(join(destination, 'LICENSES.txt'), 'Poly Haven - CC0 1.0\nhttps://polyhaven.com/license\nhttps://creativecommons.org/publicdomain/zero/1.0/\n\n' + resources.map(x => x.source + '\n' + x.uri + '\nSHA256 ' + x.sha256).join('\n\n'));
