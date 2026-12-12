import type { ScenePayload, SceneLoadOptions } from './scene';

export interface OfficeTemplate { id: string; name: string; description: string; scene: string; resources: string; preview: string; }
export interface OfficeTemplateRepository {
    list(): Promise<OfficeTemplate[]>;
    load(template: OfficeTemplate, options?: SceneLoadOptions): Promise<ScenePayload>;
}
