import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';

const source = await readFile(new URL('../../src/Nagaira.Office.Api/wwwroot/office.js', import.meta.url), 'utf8');
const functionSource = source.slice(source.indexOf('function modelsView()'), source.indexOf('\nfunction ', source.indexOf('function modelsView()') + 1));
const values = { calidadEstimada: '8', moneda: 'USD', costoEntrada: '1.234567', costoSalida: '4.567891', unidadPrecioTokens: '1000000', ventanaContexto: '32768', maxTokensSalida: '2048' };
const numeric = key => key === 'moneda' ? values[key] : Number(values[key]);
for (const mismatch of [false, true]) {
    const controls = { '#model-select': {}, '#model-form': {} };
    const model = { id: 'model', proveedorId: 'provider', nombre: 'Test', identificador: 'test', activo: true };
    let stored;
    let task;
    let message;
    let reloads = 0;
    const context = vm.createContext({
        state: {}, content: { innerHTML: '', querySelector: key => controls[key] },
        officeModels: () => [model], list: () => [], intro: () => '', escapeHtml: value => String(value), providerName: () => 'Test',
        numberOrNull: value => value === '' ? null : Number(value), route: () => '/modelos',
        FormData: class { *[Symbol.iterator]() { yield* Object.entries(values); } },
        action: work => { task = work(); },
        request: async (url, method, body) => {
            assert.equal(url, '/modelos/model');
            if (method === 'PUT') { stored = structuredClone(body); return stored; }
            assert.ok(stored, 'Readback must happen after save');
            return mismatch ? { ...stored, costoEntrada: null } : structuredClone(stored);
        },
        load: async () => { reloads++; Object.assign(model, stored); }, notice: text => { message = text; }
    });
    vm.runInContext(functionSource + '\nmodelsView();', context);
    assert.match(context.content.innerHTML, /name="ventanaContexto"/);
    controls['#model-form'].onsubmit({ preventDefault() {}, currentTarget: {} });
    if (mismatch) {
        await assert.rejects(task, /no coinciden/);
        assert.equal(message, undefined);
        assert.equal(reloads, 0);
    } else {
        await task;
        for (const key of Object.keys(values)) assert.equal(stored[key], numeric(key));
        assert.match(message, /verificado/);
        vm.runInContext('modelsView();', context);
        for (const key of Object.keys(values)) assert.ok(context.content.innerHTML.includes(`value="${values[key]}"`), key);
    }
}
console.log('PASS model form: payload, readback, restored values and mismatch detection');
