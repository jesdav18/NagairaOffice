export async function request(url, method = 'GET', body, signal) {
    const response = await fetch(url, {
        method,
        signal,
        cache: 'no-store',
        headers: body === undefined ? {} : { 'Content-Type': 'application/json', 'X-Nagaira-Request': '1' },
        body: body === undefined ? undefined : JSON.stringify(body)
    });
    if (response.status === 204) return null;
    const data = await response.json().catch(() => null);
    if (!response.ok) {
        throw new Error(data?.detail || data?.title || (response.status === 401
            ? 'Iniciá sesión desde la oficina para ver tu trabajo.' : 'No se pudo completar la operación.'));
    }
    return data;
}

export class WorkApi {
    constructor(office) {
        this.office = office;
        this.base = `/api/orquestacion/${office}`;
    }

    config() {
        return request(this.base);
    }

    async list(page = 0) {
        const result = await request(`${this.base}/solicitudes?pagina=${page}`);
        return Array.isArray(result) ? { items: result, hayMas: false, limitado: true } : result;
    }

    followUp(id, body) {
        return request(`${this.base}/solicitudes/${id}/mensajes`, 'POST', body);
    }

    chats(agent) {
        return request(`/api/chat/${this.office}/${agent}`);
    }

    detail(item) {
        return request(item.kind === 'chat' ? `/api/chat/${this.office}/${item.agent}/${item.id}`
            : `${this.base}/solicitudes/${item.id}`);
    }

    create(kind, body) {
        return request(`${this.base}/${kind === 'request' ? 'solicitudes' : 'conversaciones'}`, 'POST', body);
    }

    createChat(agent, body) {
        return request(`/api/chat/${this.office}/${agent}`, 'POST', body);
    }

    send(item, body) {
        return request(`/api/chat/${this.office}/${item.agent}/${item.id}/mensajes`, 'POST', body);
    }

    control(id, action) {
        return request(`${this.base}/solicitudes/${id}${action === 'eliminar' ? '' : `/${action}`}`,
            action === 'eliminar' ? 'DELETE' : 'POST', {});
    }

    approve(approval, approved, reason) {
        const url = approval.invocacionHerramientaId
            ? `/api/herramientas/invocaciones/${this.office}/${approval.invocacionHerramientaId}/decision`
            : `${this.base}/aprobaciones/${approval.id}`;
        return request(url, 'POST', { aprobar: approved, motivo: reason });
    }

    retryTool(id) {
        return request(`/api/herramientas/invocaciones/${this.office}/${id}/reintentar`, 'POST', {});
    }
}
