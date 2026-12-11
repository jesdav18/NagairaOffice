import { json, text } from './presentation.js';

export function timeline(data) {
    if (data.turns) {
        return data.turns.flatMap(turn => [
            { id: `${turn.id}-user`, kind: 'message', user: true, body: turn.solicitud, time: turn.fecha },
            ...(turn.respuesta ? [{ id: `${turn.id}-reply`, kind: 'message', agent: data.conversation.agenteId,
                body: turn.respuesta, time: turn.fecha, state: turn.estado }] : []),
            ...(turn.estado !== 'COMPLETADA' ? [{ id: `${turn.id}-status`, kind: 'turn-status', turn,
                body: turn.error, time: turn.fecha }] : [])
        ]);
    }
    const messages = data.mensajes || [];
    const messageMap = new Map(messages.map(message => [message.id, message]));
    const executions = new Map((data.ejecuciones || []).map(execution => [execution.id, execution]));
    const approvals = data.aprobaciones || [];
    const deliveries = (data.artefactos || []).filter(artifact => artifact.ubicacion?.startsWith('mensaje:'));
    const deliveredMessages = new Set(deliveries.map(artifact => artifact.ubicacion.slice(8)));
    const items = [];
    for (const message of messages) {
        if (deliveredMessages.has(message.id)) continue;
        const base = { id: message.id, agent: message.agenteEmisorId, user: !!message.usuarioEmisorId,
            time: message.fechaEnvio, task: message.tareaId };
        if (message.usuarioEmisorId || ['OBJETIVO', 'DIRECTO', 'CORRECCION'].includes(message.tipo)) {
            if (message.tipo === 'APROBACION') continue;
            items.push({ ...base, kind: 'message', body: message.contenido });
        }
    }
    for (const artifact of deliveries) {
        const message = messageMap.get(artifact.ubicacion.slice(8));
        const decision = json(message?.contenido);
        if (decision?.accion !== 'entregar' || typeof decision.texto !== 'string') continue;
        items.push({ id: artifact.id, kind: 'delivery', artifact, body: decision.texto,
            agent: message?.agenteEmisorId || executions.get(artifact.ejecucionId)?.agenteId,
            time: message?.fechaEnvio || artifact.fechaCreacion,
            task: artifact.tareaId,
            contract: (data.contratosFinalizacion || []).find(contract => contract.id === artifact.contratoFinalizacionId),
            approvals: approvals.filter(approval => approval.artefactoId === artifact.id) });
    }
    for (const approval of approvals) {
        if (items.some(item => item.kind === 'delivery' && item.artifact.id === approval.artefactoId)) continue;
        items.push({ id: approval.id, kind: 'approval', approvals: [approval], agent: approval.agenteSolicitanteId,
            body: typeof json(approval.parametrosAccion) === 'object' ? '' : text(approval.parametrosAccion),
            time: approval.fechaSolicitud, task: approval.tareaId });
    }
    return items.sort((left, right) => new Date(left.time || 0) - new Date(right.time || 0));
}

export function agentName(config, id) {
    return config?.agentes?.find(agent => agent.id === id)?.nombre || 'Agente de la oficina';
}

export function workingAgents(data) {
    return new Set((data.ejecuciones || []).filter(execution => execution.estado === 'EN_CURSO')
        .map(execution => execution.agenteId));
}
