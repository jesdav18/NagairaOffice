import type { SceneLoadOptions } from '../domain/scene';
import type { OfficeTemplate, OfficeTemplateRepository } from '../domain/office-templates';
import { JsonSceneRepository } from './json-scene-repository';

export class JsonOfficeTemplateRepository implements OfficeTemplateRepository {
    async list(): Promise<OfficeTemplate[]> {
        const response = await fetch('/scene/templates/index.json', { cache: 'no-store' });
        if (!response.ok) throw new Error('No se pudieron cargar las plantillas.');
        const manifest = await response.json();
        if (manifest.schemaVersion !== 1 || !Array.isArray(manifest.templates)) throw new Error('Plantillas incompatibles.');
        for (const item of manifest.templates) {
            for (const field of ['id', 'name', 'description', 'scene', 'resources', 'preview']) {
                if (typeof item[field] !== 'string' || !item[field].trim()) throw new Error('Plantilla incompleta.');
            }
            for (const field of ['scene', 'resources', 'preview']) {
                const url = new URL(item[field], location.origin);
                if (url.origin !== location.origin || !url.pathname.startsWith('/scene/templates/')) throw new Error('Plantilla fuera del origen permitido.');
            }
        }
        return manifest.templates;
    }
    load(template: OfficeTemplate, options: SceneLoadOptions = {}) {
        return new JsonSceneRepository(template.resources).load(template.scene, options.signal ?? new AbortController().signal, options);
    }
}
