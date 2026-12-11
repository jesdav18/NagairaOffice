import { AmbientRequestError } from '../domain/ambient';
import type { AmbientRepository, AmbientFrame, AgentState } from '../domain/ambient';
export class ApiAmbientRepository implements AmbientRepository {
    constructor(private readonly endpoint: string) {}
    private async request<T>(path: string, body?: unknown): Promise<T> {
        const response = await fetch(this.endpoint + path, {cache: 'no-store', ...(body ? {method:'POST',headers:{'Content-Type':'application/json','X-Nagaira-Request':'1'},body:JSON.stringify(body)} : {})});
        if (!response.ok) { const error = await response.json().catch(() => ({})); throw new AmbientRequestError(error.detail ?? (response.status === 401 ? 'Ingresá nuevamente para ver la oficina.' : 'No se pudo completar la actividad (' + response.status + ').'), response.status); }
        return response.json();
    }
    state(office: string): Promise<AmbientFrame> { return this.request('/' + office); }
    start(office: string, revision: string): Promise<AmbientFrame> { return this.request('/' + office + '/iniciar', {revisionId: revision}); }
    stop(office: string): Promise<AmbientFrame> { return this.request('/' + office + '/detener', {}); }
    order(office: string, actor: string, object: string | null, action: string | null, cancel: boolean): Promise<AmbientFrame> { return this.request('/' + office + '/accion', {personajeId:actor,objetoId:object,accionId:action,cancelar:cancel}); }
    agents(office: string): Promise<AgentState[]> { return this.request('/' + office + '/agentes'); }
}
