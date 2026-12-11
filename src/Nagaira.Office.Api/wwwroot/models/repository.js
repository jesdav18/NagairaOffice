import { same } from './presentation.js';

export class ModelRepository {
    constructor(options) {
        this.options = options;
    }

    snapshot() {
        return {
            models: this.options.models(),
            providers: this.options.list('Proveedor'),
            capabilities: this.options.list('Capacidad'),
            relations: this.options.list('ModeloCapacidad')
        };
    }

    async save(model, values, capabilityIds) {
        const { request, route, replace } = this.options;
        const current = await request(`${route('Modelo')}/${model.id}`);
        if (!same(current, model)) {
            replace('Modelo', this.options.list('Modelo').map(item => item.id === model.id ? current : item));
            throw new Error('El modelo cambi\u00f3 en el servidor. Conservamos tu borrador; volv\u00e9 al cat\u00e1logo y abrilo nuevamente para revisar la versi\u00f3n actual.');
        }
        const saved = await request(`${route('Modelo')}/${model.id}`, 'PUT', values);
        const verified = await request(`${route('Modelo')}/${model.id}`);
        const keys = ['nombre', 'descripcion', 'identificador', 'calidadEstimada', 'moneda', 'costoEntrada',
            'costoSalida', 'unidadPrecioTokens', 'ventanaContexto', 'maxTokensSalida', 'configuracionRuntime'];
        Object.assign(model, saved);
        replace('Modelo', this.options.list('Modelo').map(item => item.id === model.id ? verified : item));
        if (!keys.every(key => same(verified[key], values[key]))) {
            throw new Error('Los datos le\u00eddos no coinciden con los enviados. Revis\u00e1 el modelo antes de continuar.');
        }
        try {
            const existing = await request(route('ModeloCapacidad'));
            replace('ModeloCapacidad', existing);
            const wanted = new Set(capabilityIds);
            const actual = new Set(existing.filter(item => item.modeloId === model.id).map(item => item.capacidadId));
            for (const id of wanted) {
                if (actual.has(id)) continue;
                await request(route('ModeloCapacidad'), 'POST', {
                    modeloId: model.id,
                    capacidadId: id,
                    origenDato: 'MANUAL',
                    fechaVerificacion: new Date().toISOString()
                });
            }
            for (const id of actual) {
                if (!wanted.has(id)) await request(`${route('ModeloCapacidad')}/${model.id}/${id}`, 'DELETE');
            }
            const relations = await request(route('ModeloCapacidad'));
            replace('ModeloCapacidad', relations);
            const confirmed = new Set(relations.filter(item => item.modeloId === model.id).map(item => item.capacidadId));
            if (wanted.size !== confirmed.size || [...wanted].some(id => !confirmed.has(id))) {
                throw new Error('El modelo se guard\u00f3, pero sus capacidades no coinciden. Conservamos la selecci\u00f3n para que puedas revisarla.');
            }
        } catch (error) {
            throw new Error(`El modelo qued\u00f3 guardado, pero no se pudo confirmar la configuraci\u00f3n completa de capacidades. ${error.message}`);
        }
        return verified;
    }
}
