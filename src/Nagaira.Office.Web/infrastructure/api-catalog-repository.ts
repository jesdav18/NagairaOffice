import type { CatalogCategory, CatalogRepository, CatalogConfiguration, CatalogResource } from '../domain/catalog';

export class ApiCatalogRepository implements CatalogRepository {
    constructor(private readonly endpoint: string) {}
    private async request(path: string, init?: RequestInit): Promise<Response> {
        const response = await fetch(this.endpoint + path, { ...(!init?.method || init.method === 'GET' ? { signal: AbortSignal.timeout(30000) } : {}), ...init, headers: { 'X-Nagaira-Request': '1', ...init?.headers } });
        if (!response.ok) {
            const problem = await response.json().catch(() => ({}));
            throw new Error(response.status === 401 ? 'Tu sesión terminó. Volvé a ingresar.' : problem.detail || 'No se pudo completar la operación (' + response.status + ').');
        }
        return response;
    }
    async categories(office: string): Promise<CatalogCategory[]> { return (await this.request('/categorias' + (office ? '?' + new URLSearchParams({oficinaId: office}) : ''))).json(); }
    async saveCategory(id: string | null, name: string, office: string | null): Promise<CatalogCategory> {
        return (await this.request('/categorias' + (id ? '/' + encodeURIComponent(id) : ''), {method: id ? 'PUT' : 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify({nombre: name, oficinaId: office})})).json();
    }
    async configuration(): Promise<CatalogConfiguration> { return (await this.request('/configuracion')).json(); }
    async list(office: string, page: number, type?: string): Promise<CatalogResource[]> { return (await this.request('?' + new URLSearchParams({ pagina: String(page), ...(type ? { tipo: type } : {}), ...(office ? { oficinaId: office } : {}) }))).json(); }
    async import(data: FormData): Promise<CatalogResource> { return (await this.request('/importar', { method: 'POST', body: data })).json(); }
    async publish(version: string): Promise<void> { await this.request('/versiones/' + encodeURIComponent(version) + '/publicar', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ revisado: true }) }); }
    async archive(resource: string): Promise<void> { await this.request('/' + encodeURIComponent(resource) + '/archivar', { method: 'POST' }); }
    async file(version: string): Promise<ArrayBuffer> { return (await this.request('/versiones/' + encodeURIComponent(version) + '/archivo')).arrayBuffer(); }
}
