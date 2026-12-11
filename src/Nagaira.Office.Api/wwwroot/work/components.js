import { markdown } from './markdown.js';
import { agentName, workingAgents } from './timeline.js';
import { avatar, badge, blockage, button, costSummary, date, esc, icon, json } from './presentation.js';

export function approvalMarkup(approval, data, config) {
    const pending = approval.estado === 'PENDIENTE';
    const allowed = pending && !approval.agenteAprobadorId && data.conversacion?.estado === 'ACTIVA';
    const title = approval.invocacionHerramientaId ? 'Autorización de operación'
        : approval.accion === 'ACEPTAR_SOLICITUD' ? 'Aceptación del resultado'
        : approval.accion === 'ACEPTAR_TAREA' ? 'Revisión de la tarea' : 'Aprobación solicitada';
    return `<section class="approval-card" id="approval-${esc(approval.id)}" aria-label="${title}">
        <div class="record-heading"><strong>${title}</strong>${badge(approval.estado)}</div>
        ${approval.motivo ? `<div class="markdown">${markdown(approval.motivo)}</div>` : ''}
        ${pending && approval.agenteAprobadorId ? `<p>Revisa ${esc(agentName(config, approval.agenteAprobadorId))}.</p>` : ''}
        ${pending && !allowed && !approval.agenteAprobadorId ? '<p>La conversación debe estar activa para registrar tu decisión.</p>' : ''}
        ${allowed ? `<form data-approval="${esc(approval.id)}">
            <label for="reason-${esc(approval.id)}">Motivo de tu decisión</label>
            <textarea id="reason-${esc(approval.id)}" data-draft="approval-${esc(approval.id)}" name="motivo" rows="2" required placeholder="Indicá si cumple los criterios o qué necesita cambiar."></textarea>
            <div class="inline-actions"><button type="submit" name="decision" value="approve" class="primary">Aprobar</button>
                <button type="submit" name="decision" value="reject">Rechazar</button></div>
        </form>` : ''}
        ${approval.invocacionHerramientaId ? `<button type="button" data-inspect="tools" data-focus-record="${esc(approval.invocacionHerramientaId)}">Revisar operación antes de autorizar</button>` : ''}
    </section>`;
}

export function messageMarkup(item, data, config) {
    if (item.kind === 'turn-status') {
        const active = item.turn.estado === 'EN_CURSO';
        return `<article class="message system-message" data-message="${esc(item.id)}">
            ${badge(item.turn.estado)}<p>${active ? 'El agente está preparando una respuesta.' : esc(blockage(item.body))}</p>
            ${data.turns.at(-1)?.id === item.turn.id ? `<button type="button" data-retry-turn="${esc(item.turn.id)}">Revisar y reintentar</button>` : ''}
            ${!active ? `<button type="button" data-inspect="audit" data-focus-record="${esc(item.turn.id)}">Ver motivo original</button>` : ''}
        </article>`;
    }
    const name = item.user ? 'Vos' : agentName(config, item.agent);
    const approvals = item.approvals || [];
    const task = (data.tareas || []).find(task => task.id === item.task);
    const evidence = json(item.artifact?.evidencias) || [];
    return `<article class="message ${item.user ? 'from-user' : ''} ${item.kind === 'delivery' ? 'delivery-message' : ''}" data-message="${esc(item.id)}" tabindex="-1">
        <header class="message-author">${avatar(name, item.user)}<strong>${esc(name)}</strong><time>${esc(date(item.time))}</time></header>
        <div class="message-body">
            ${item.kind === 'delivery' ? `<div class="delivery-heading"><span class="eyebrow">${item.task ? 'Entregable de tarea' : 'Resultado final'}</span>
                ${item.artifact.revisionEntregable ? `<span>Revisión ${esc(item.artifact.revisionEntregable)}</span>` : ''}</div>` : ''}
            ${task ? `<button type="button" class="text-button" data-task="${esc(task.id)}">${esc(task.nombre)}</button>` : ''}
            ${item.state && item.state !== 'COMPLETADA' ? '<p class="muted">Respuesta parcial; el turno todav\u00eda no est\u00e1 confirmado.</p>' : ''}
            <div class="markdown">${markdown(item.body || '')}</div>
            ${item.contract ? `<details data-preserve="criteria-${esc(item.id)}"><summary>Criterios de aceptación</summary>
                <div class="markdown">${markdown(item.contract.criterios)}</div></details>` : ''}
            ${Array.isArray(evidence) && evidence.length ? `<details data-preserve="evidence-${esc(item.id)}"><summary>Evidencias disponibles (${evidence.length})</summary>
                <ul>${evidence.map(id => {
                    const artifact = (data.artefactos || []).find(artifact => artifact.id === id);
                    return `<li><button type="button" class="text-button" data-evidence="${esc(id)}">${esc(artifact?.nombre || 'Consultar evidencia registrada')}</button></li>`;
                }).join('')}</ul></details>` : ''}
            ${item.body ? `<div class="message-actions"><button type="button" data-copy="${esc(item.id)}">${icon('copy')} Copiar respuesta</button>
                ${item.kind === 'delivery' ? `<button type="button" data-download="${esc(item.id)}">Descargar texto</button>` : ''}</div>` : ''}
            ${approvals.map(approval => approvalMarkup(approval, data, config)).join('')}
        </div>
    </article>`;
}

export function headerMarkup(data, item) {
    const state = data.solicitud?.estado || data.conversacion?.estado;
    const conversation = data.conversacion?.estado;
    const title = data.solicitud?.titulo || data.conversation?.titulo || item?.title || 'Conversación directa';
    return `<div class="thread-heading"><div><p class="eyebrow">${item?.kind === 'chat' ? 'Conversación directa' : data.solicitud ? 'Solicitud a la oficina' : 'Encargo a un agente'}</p>
        <h1 title="${esc(title)}">${esc(title)}</h1>
        <div class="thread-metrics">${state ? badge(state) : '<span>Chat</span>'}<span data-elapsed></span>
            <span title="Costos confirmados; los importes pendientes se informan por separado">${esc(item?.kind === 'chat' ? 'Costo no disponible en este chat' : costSummary(data.llamadasModelo, data.invocaciones))}</span></div></div>
        <div class="header-actions">
            ${conversation === 'ACTIVA' ? button('pausar', 'Pausar') : ''}
            ${conversation === 'PAUSADA' ? button('reanudar', 'Reanudar') : ''}
            ${conversation === 'BLOQUEADA' ? button('reactivar', 'Continuar tras resolver bloqueo') : ''}
            ${conversation && !['ACEPTADA', 'CANCELADA'].includes(conversation) ? button('cancelar', 'Cancelar', null, 'class="quiet"') : ''}
            ${['ACEPTADA', 'CANCELADA', 'BLOQUEADA'].includes(conversation) ? button('eliminar', 'Eliminar', null, 'class="quiet danger-text"') : ''}
            ${button('inspect', 'Inspeccionar', 'inspect', 'class="quiet"')}
        </div></div>`;
}

export function statusMarkup(data) {
    if (data.conversacion?.estado === 'BLOQUEADA') {
        const blocked = [...(data.mensajes || [])].reverse().find(message => message.tipo === 'BLOQUEO');
        const reason = blocked?.contenido;
        return `<div class="status-banner warning"><strong>Este trabajo necesita atención</strong><p>${esc(blockage(reason))}</p>
            <button type="button" data-inspect="audit" data-focus-record="${esc(blocked?.id)}">Ver detalle del bloqueo</button></div>`;
    }
    const waits = [...new Set((data.esperas || []).map(wait => wait.motivo))];
    if (waits.length) return `<div class="status-banner"><strong>Esperando el siguiente paso</strong><p>${esc(waits[0])}</p></div>`;
    return '';
}

export function sideMarkup(data, config) {
    const tasks = data.tareas || [];
    const participants = data.participantes || (data.conversation ? [{ agenteId: data.conversation.agenteId }] : []);
    const active = workingAgents(data);
    const approvals = (data.aprobaciones || []).filter(approval => approval.estado === 'PENDIENTE');
    const accepted = tasks.filter(task => task.estado === 'ACEPTADA').length;
    const taskMap = new Map(tasks.map(task => [task.id, task]));
    return `<section class="side-section"><h2>Participantes <span>${participants.length}</span></h2>
        ${participants.map(participant => {
            const name = agentName(config, participant.agenteId);
            return `<div class="participant">${avatar(name)}<div><strong>${esc(name)}</strong><small>${active.has(participant.agenteId) ? 'Trabajando ahora' : 'En el equipo'}</small></div>
                ${active.has(participant.agenteId) ? '<span class="activity-dot" aria-label="Activo"></span>' : ''}</div>`;
        }).join('') || '<p class="muted">Los participantes aparecerán aquí.</p>'}</section>
        <section class="side-section"><h2>Aprobaciones <span>${approvals.length}</span></h2>
            ${approvals.map(approval => `<button type="button" class="approval-link" data-jump-approval="${esc(approval.id)}">
                <strong>${approval.invocacionHerramientaId ? 'Autorizar operación' : 'Revisar entregable'}</strong>
                <small>${esc(agentName(config, approval.agenteSolicitanteId))}</small></button>`).join('') || '<p class="muted">No hay decisiones pendientes.</p>'}</section>
        <section class="side-section"><h2>Tareas <span>${tasks.length}</span></h2>
            ${tasks.length ? `<progress value="${accepted}" max="${tasks.length}" aria-label="Tareas aceptadas"></progress>
                <p class="muted">${accepted} de ${tasks.length} aceptadas</p>` : '<p class="muted">Todavía no hay tareas delegadas.</p>'}
            ${tasks.map(task => `<details class="task-card" data-task-card="${esc(task.id)}" data-preserve="task-${esc(task.id)}">
                <summary><span>${esc(task.nombre)}</span>${badge(task.estado)}</summary>
                <p>${esc(agentName(config, task.agenteId))}</p>
                ${task.tareaPadreId ? `<p class="muted">Subtarea de ${esc(taskMap.get(task.tareaPadreId)?.nombre || 'otra tarea')}</p>` : ''}
                <div class="markdown">${markdown(task.descripcion || '')}</div>
                ${task.criteriosAceptacion ? `<h3>Criterios</h3><div class="markdown">${markdown(task.criteriosAceptacion)}</div>` : ''}
                ${(data.dependencias || []).filter(dependency => dependency.tareaId === task.id).map(dependency =>
                    `<p class="dependency">Espera a: ${esc(taskMap.get(dependency.tareaPredecesoraId)?.nombre || 'Tarea predecesora')}</p>`).join('')}
                <button type="button" data-task-deliveries="${esc(task.id)}">Ver entregables</button>
            </details>`).join('')}
        </section>`;
}
