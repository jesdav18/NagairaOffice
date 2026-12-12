import type { SceneDocument, ScenePayload, SceneLoadOptions, Resource } from './scene';

export interface Appearance { id: string; oficinaId: string; nombre: string; revisionActualId: string | null; }
export interface Revision { id: string; numero: number; fechaCreacion: string; }
export interface AppearanceState { seleccionadaId: string | null; apariencias: Appearance[]; }
export interface SavedAppearance { apariencia: Appearance; revision: Revision; documento: SceneDocument; recursos: (Resource & {mime?: string})[]; }
export interface AppearanceRepository {
    prepare(office: string): void;
    cancelPreparation(): void;
    remove(office: string, id: string): Promise<void>;
    rename(office: string, name: string): Promise<void>;
    list(office: string): Promise<AppearanceState>;
    revisions(office: string, appearance: string): Promise<Revision[]>;
    load(office: string, appearance: string, revision?: string, options?: SceneLoadOptions): Promise<{saved: SavedAppearance; payload: ScenePayload}>;
    preload(office: string, appearance: string, signal: AbortSignal): Promise<void>;
    save(office: string, id: string | null, expected: string | null, name: string, document: SceneDocument): Promise<SavedAppearance>;
    select(office: string, appearance: string, expected: string | null): Promise<void>;
}
export interface AppearanceWorkspace {
    ready(): Promise<void>;
    ensureScene?(): Promise<void>;
    capture(): SceneDocument;
    dirty(): boolean;
    freeze(value: boolean): void;
    restoring?(value: boolean): void;
    canReplace(): boolean;
    present(payload: ScenePayload, draft?: boolean): Promise<void>;
    rename(name: string): void;
    saved(document: SceneDocument): void;
    onReset(handler: () => void): void;
}
