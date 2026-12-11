import { build } from 'esbuild';
import { copyFile, mkdir } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';

const output = new URL('../../Nagaira.Office.Api/wwwroot/work/', import.meta.url);
await mkdir(output, { recursive: true });
await build({
    entryPoints: [fileURLToPath(new URL('./markdown.ts', import.meta.url))],
    bundle: true,
    format: 'esm',
    outfile: fileURLToPath(new URL('markdown.js', output)),
    legalComments: 'external'
});
await copyFile(new URL('../node_modules/marked/LICENSE', import.meta.url), new URL('marked.LICENSE', output));
await copyFile(new URL('../node_modules/dompurify/LICENSE', import.meta.url), new URL('dompurify.LICENSE', output));
