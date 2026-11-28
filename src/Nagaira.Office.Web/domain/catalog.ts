export interface CatalogVersion { id: string; numero: number; hash: string; mime: string; bytes: number; estado: string; manifiestoJson: string; informeJson: string; licencia: string; autor: string; }
export interface CatalogResource { id: string; nombre: string; categoria: string; categoriaId: string; tipo: string; alcance: string; oficinaId: string | null; versiones: CatalogVersion[]; }
export interface CatalogConfiguration { maxArchivoBytes: number; tamanoPagina: number; administrador: boolean; oficinas: {id: string; nombre: string; puedeEditar: boolean}[]; extensionesGlb: string[]; }
export interface CatalogCategory { id: string; nombre: string; oficinaId: string | null; }
export interface CatalogRepository {
    categories(office: string): Promise<CatalogCategory[]>;
    saveCategory(id: string | null, name: string, office: string | null): Promise<CatalogCategory>;
    configuration(): Promise<CatalogConfiguration>;
    list(office: string, page: number, type?: string): Promise<CatalogResource[]>;
    import(data: FormData): Promise<CatalogResource>;
    publish(version: string): Promise<void>;
    archive(resource: string): Promise<void>;
    file(version: string): Promise<ArrayBuffer>;
}
export interface ResourcePreview {
    model(bytes: ArrayBuffer): Promise<string[]>;
    image(bytes: ArrayBuffer, mime: string): Promise<void>;
    animate(index: number): void;
    dispose(): void;
}
