import { WorkApi, request } from './transport.js';
import { badge, date, elapsed, esc, icon, labels } from './presentation.js';
import { agentName, timeline } from './timeline.js';
import { headerMarkup, messageMarkup, sideMarkup, statusMarkup } from './components.js';
import { inspectionRecords, inspectionTabs, inspectorMarkup, sortInspectionRecords } from './inspector.js';
import { reconcileMessages, updateRegion } from './dom.js';

const PAGE_SIZE = 24;
const REFRESH_INTERVAL = 5000;

export class Workbench {
    constructor(root) {
        this.root = root;
        this.rows = [];
        this.chatRows = [];
        this.drafts = new Map();
        this.pending = new Map();
        this.inflight = new Set();
        this.detailLoad = 0;
        this.items = [];
        this.historyPage = 0;
        this.serverPage = 0;
        this.hasOlder = false;
        this.threadPage = null;
        this.inspectionPage = 0;
        this.inspectionTab = 'runs';
        this.inspectionSorts = new Map();
        this.epoch = 0;
        this.selection = 0;
        this.busy = false;
        this.disposed = false;
        this.el = id => document.getElementById(id);
    }

    async start() {
        this.bind();
        const initialParams = new URLSearchParams(location.search);
        try {
            const config = await request('/api/oficina-ui/configuracion');
            const offices = await request('/' + config.oficinas.replace(/^\//, ''));
            const select = this.el('work-office');
            for (const office of offices) select.add(new Option(office.nombre, office.id));
            const preferred = new URLSearchParams(location.search).get('office') || localStorage.getItem('nagaira.office');
            if (offices.some(office => office.id === preferred)) select.value = preferred;
            if (!offices.length) throw new Error('No hay oficinas disponibles para tu sesión.');
            await this.openOffice(select.value);
            const params = initialParams;
            const id = params.get('solicitud');
            if (id) {
                const item = [...this.rows, ...this.chatRows].find(item => item.id === id);
                await this.select(item || { id, kind: params.get('chat') ? 'chat' : 'request', agent: params.get('chat') });
            }
            this.poll();
        } catch (error) {
            this.connection(error.message);
        }
    }

    bind() {
        this.el('work-office').onchange = () => this.perform(() => this.openOffice(this.el('work-office').value));
        this.el('work-refresh').onclick = () => this.perform(async () => {
            if (!this.config) {
                await this.openOffice(this.el('work-office').value);
                return;
            }
            await this.refresh();
            await this.loadChats();
        });
        this.el('toggle-history').innerHTML = icon('menu') + '<span>Historial</span>';
        this.el('toggle-tracking').innerHTML = icon('panel') + '<span>Seguimiento</span>';
        this.el('work-refresh').innerHTML = icon('refresh') + '<span>Actualizar</span>';
        this.el('toggle-history').onclick = () => this.togglePanel('history');
        this.el('toggle-tracking').onclick = () => this.togglePanel('tracking');
        for (const input of ['history-search', 'history-state', 'history-kind']) {
            this.el(input).addEventListener(input === 'history-search' ? 'input' : 'change', () => {
                this.historyPage = 0;
                this.renderHistory();
            });
        }
        for (const [value, label] of Object.entries(labels)) this.el('history-state').add(new Option(label, value));
        this.el('compose-mode').onchange = () => this.composer();
        this.el('composer').onsubmit = event => {
            event.preventDefault();
            this.perform(() => this.send());
        };
        this.el('composer-text').addEventListener('input', () => {
            this.drafts.set(this.draftKey(), this.el('composer-text').value);
        });
        this.el('composer-text').addEventListener('keydown', event => {
            if (event.key === 'Enter' && (event.ctrlKey || event.metaKey) && !event.isComposing) {
                event.preventDefault();
                this.el('composer').requestSubmit();
            }
        });
        this.root.addEventListener('click', event => this.click(event));
        this.root.addEventListener('input', event => {
            if (event.target.dataset.draft) this.drafts.set(`${this.api.office}:${event.target.dataset.draft}`, event.target.value);
        });
        this.root.addEventListener('submit', event => {
            const form = event.target.closest('[data-approval]');
            if (!form) return;
            event.preventDefault();
            this.perform(() => this.approve(form, event.submitter?.value === 'approve'));
        });
        this.el('close-inspector').onclick = () => this.el('work-inspector').close();
        this.el('work-inspector').addEventListener('click', event => this.inspectorClick(event));
        this.el('inspection-content').addEventListener('toggle', event => {
            if (event.target.matches('details[data-record]') && event.target.open) this.expandRecord(event.target);
        }, true);
        this.el('inspection-tabs').addEventListener('keydown', event => {
            if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
            event.preventDefault();
            const index = inspectionTabs.findIndex(([key]) => key === this.inspectionTab);
            const next = event.key === 'Home' ? 0 : event.key === 'End' ? inspectionTabs.length - 1
                : (index + (event.key === 'ArrowRight' ? 1 : -1) + inspectionTabs.length) % inspectionTabs.length;
            this.openInspector(inspectionTabs[next][0]);
            this.el('inspection-tabs').querySelector('[aria-selected="true"]').focus();
        });
        this.el('new-messages').onclick = () => {
            this.threadPage = null;
            this.renderThread(true);
        };
        this.el('conversation-scroll').addEventListener('scroll', () => {
            const region = this.el('conversation-scroll');
            if (region.scrollHeight - region.scrollTop - region.clientHeight < 48) this.el('new-messages').hidden = true;
        });
        this.root.addEventListener('keydown', event => {
            if (event.key === 'Escape' && window.matchMedia('(max-width: 760px)').matches) {
                this.togglePanel('history', false);
                this.togglePanel('tracking', false);
            }
        });
        this.togglePanel('history', !window.matchMedia('(max-width: 760px)').matches);
        this.togglePanel('tracking', !window.matchMedia('(max-width: 1150px)').matches);
    }

    draftKey() {
        return `${this.api?.office}:${this.selected?.id || 'new'}`;
    }

    async openOffice(id) {
        const epoch = ++this.epoch;
        this.selection++;
        this.drafts.set(this.draftKey(), this.el('composer-text').value);
        const api = new WorkApi(id);
        this.api = api;
        this.selected = null;
        this.data = null;
        this.rows = [];
        this.chatRows = [];
        this.config = null;
        this.historyPage = 0;
        this.serverPage = 0;
        this.hasOlder = false;
        this.newWork('request', false);
        this.renderHistory();
        const config = await api.config();
        if (epoch !== this.epoch || this.disposed) return;
        this.config = config;
        this.el('compose-agent').replaceChildren(...config.agentes.map(agent => new Option(agent.nombre, agent.id)));
        localStorage.setItem('nagaira.office', id);
        this.composer();
        await this.refresh();
        await this.loadChats();
    }

    async loadChats() {
        const api = this.api;
        const results = await Promise.allSettled((this.config?.agentes || []).map(async agent => {
            const data = await api.chats(agent.id);
            return data.conversations.map(item => ({ id: item.id, kind: 'chat', agent: agent.id,
                title: item.titulo, time: item.fecha, state: null }));
        }));
        if (api !== this.api || this.disposed) return;
        this.chatRows = results.filter(result => result.status === 'fulfilled').flatMap(result => result.value);
        if (results.some(result => result.status === 'rejected')) this.connection('Algunas conversaciones no pudieron cargarse. Actualizá para volver a consultar.');
        this.renderHistory();
    }

    async refresh() {
        const api = this.api;
        if (!api) return;
        const page = await api.list();
        const rows = page.items;
        if (api !== this.api || this.disposed) return;
        this.historyLimited = page.limitado === true;
        const recent = this.mapRows(rows);
        const ids = new Set(recent.map(item => item.id));
        const oldest = recent.at(-1)?.time;
        this.rows = [...recent, ...this.rows.filter(item => !ids.has(item.id)
            && page.hayMas && oldest && new Date(item.time) <= new Date(oldest))];
        if (this.serverPage === 0) this.hasOlder = page.hayMas;
        this.renderHistory();
        if (this.selected) await this.loadDetail();
        this.connection('');
    }

    mapRows(rows) {
        return rows.map(item => ({ id: item.id, kind: item.solicitudId ? 'request' : 'assignment',
            title: item.objetivo || 'Conversaci\u00f3n directa', time: item.fechaCreacion, state: item.estadoSolicitud || item.estado }));
    }

    async loadOlder() {
        if (this.inflight.has('history')) return;
        const api = this.api;
        const pageNumber = this.serverPage + 1;
        this.inflight.add('history');
        try {
            const page = await api.list(pageNumber);
            if (api !== this.api || this.disposed) return;
            const ids = new Set(this.rows.map(item => item.id));
            this.rows.push(...this.mapRows(page.items).filter(item => !ids.has(item.id)));
            this.serverPage = pageNumber;
            this.hasOlder = page.hayMas;
            this.renderHistory();
        } finally {
            this.inflight.delete('history');
        }
    }

    async poll() {
        if (this.disposed) return;
        try {
            if (!document.hidden && !this.busy && this.inflight.size === 0) await this.refresh();
        } catch (error) {
            this.connection(`No se pudo actualizar. Se conserva la información visible. ${error.message}`);
        } finally {
            if (!this.disposed) this.timer = setTimeout(() => this.poll(), REFRESH_INTERVAL);
        }
    }

    async select(item) {
        this.drafts.set(this.draftKey(), this.el('composer-text').value);
        this.selection++;
        this.selected = item;
        this.data = null;
        this.detailSignature = null;
        this.threadPage = null;
        this.el('work-inspector').close();
        this.el('thread-messages').replaceChildren();
        this.el('thread-status').innerHTML = '';
        this.el('tracking-content').innerHTML = '<p class="empty-state">Cargando seguimiento…</p>';
        this.el('tracking-content').savedMarkup = null;
        this.el('thread-empty').hidden = false;
        this.el('thread-empty').textContent = 'Cargando conversación…';
        this.el('thread-pagination').innerHTML = '';
        this.el('thread-header').savedMarkup = null;
        this.el('thread-header').innerHTML = '<div class="welcome-heading"><h1>Cargando trabajo…</h1></div>';
        this.el('composer-text').value = this.drafts.get(this.draftKey()) || '';
        this.composer();
        this.renderHistory();
        if (window.matchMedia('(max-width: 760px)').matches) this.togglePanel('history', false);
        const url = new URL(location.href);
        url.searchParams.set('office', this.api.office);
        url.searchParams.set('solicitud', item.id);
        if (item.kind === 'chat') url.searchParams.set('chat', item.agent);
        else url.searchParams.delete('chat');
        history.replaceState(null, '', url);
        await this.loadDetail(true);
    }

    async loadDetail(initial = false) {
        const item = this.selected;
        if (!item) return;
        const api = this.api;
        const revision = this.selection;
        const load = ++this.detailLoad;
        const data = await api.detail(item);
        if (revision !== this.selection || load !== this.detailLoad || api !== this.api || this.disposed) return;
        if (JSON.stringify(data) === this.detailSignature && !initial) {
            const timer = this.el('thread-header').querySelector('[data-elapsed]');
            if (timer) timer.textContent = elapsed(data);
            return;
        }
        this.detailSignature = JSON.stringify(data);
        this.data = data;
        const row = this.rows.find(row => row.id === item.id);
        if (row) {
            row.state = data.solicitud?.estado || data.conversacion?.estado;
            row.title = data.solicitud?.titulo || row.title;
            this.renderHistory();
        }
        this.items = timeline(data);
        updateRegion(this.el('thread-header'), headerMarkup(data, item));
        this.el('thread-header').querySelector('[data-elapsed]').textContent = elapsed(data);
        updateRegion(this.el('thread-status'), statusMarkup(data));
        updateRegion(this.el('tracking-content'), sideMarkup(data, this.config));
        this.renderThread(initial);
        this.composer();
        if (this.el('work-inspector').open) this.renderInspector();
    }

    renderHistory() {
        const search = this.el('history-search').value.toLocaleLowerCase();
        const state = this.el('history-state').value;
        const kind = this.el('history-kind').value;
        const rows = [...this.rows, ...this.chatRows].filter(item => (!state || item.state === state)
            && (!kind || item.kind === kind) && item.title.toLocaleLowerCase().includes(search))
            .sort((left, right) => new Date(right.time) - new Date(left.time));
        this.historyPage = Math.min(this.historyPage, Math.max(0, Math.ceil(rows.length / PAGE_SIZE) - 1));
        const start = this.historyPage * PAGE_SIZE;
        const markup = rows.slice(start, start + PAGE_SIZE).map(item => `<button type="button" id="history-${esc(item.id)}" class="history-item ${item.id === this.selected?.id ? 'selected' : ''}" data-select="${esc(item.id)}" ${item.id === this.selected?.id ? 'aria-current="true"' : ''}>
            <span class="history-kind">${item.kind === 'chat' ? 'Conversación' : item.kind === 'request' ? 'Solicitud' : 'Encargo'}
                ${['ACTIVA', 'EN_CURSO'].includes(item.state) ? '<span class="activity-dot" aria-label="En actividad"></span>' : ''}</span>
            <strong>${esc(item.title)}</strong><span class="history-meta">${item.state ? badge(item.state) : esc(agentName(this.config, item.agent))}</span>
            <time>${esc(date(item.time))}</time></button>`).join('');
        updateRegion(this.el('history-list'), markup || '<p class="empty-state">No hay resultados para este filtro.</p>');
        this.root.querySelector('.history-note').innerHTML = this.hasOlder
            ? '<button type="button" data-load-history>Cargar solicitudes anteriores</button><span>Los filtros se aplican al historial cargado.</span>'
            : this.historyLimited ? 'La API activa devuelve solamente el historial reciente. Reiniciala para habilitar la paginaci\u00f3n.'
                : 'Todo el historial disponible est\u00e1 cargado.';
        updateRegion(this.el('history-pagination'), `<button type="button" data-history-page="${this.historyPage - 1}" ${start === 0 ? 'disabled' : ''}>Anterior</button>
            <span>${rows.length ? start + 1 : 0}–${Math.min(rows.length, start + PAGE_SIZE)} / ${rows.length}</span>
            <button type="button" data-history-page="${this.historyPage + 1}" ${start + PAGE_SIZE >= rows.length ? 'disabled' : ''}>Siguiente</button>`);
    }

    renderThread(scrollToEnd = false) {
        if (!this.data) return;
        const region = this.el('conversation-scroll');
        const bottom = region.scrollHeight - region.scrollTop - region.clientHeight < 48;
        const anchor = [...this.el('thread-messages').children].find(element => element.getBoundingClientRect().bottom > region.getBoundingClientRect().top);
        const anchorId = anchor?.dataset.message;
        const offset = anchor ? anchor.getBoundingClientRect().top - region.getBoundingClientRect().top : 0;
        const lastPage = Math.max(0, Math.ceil(this.items.length / PAGE_SIZE) - 1);
        if (!scrollToEnd && !bottom && this.threadPage === null && this.renderedPage != null) {
            this.threadPage = this.renderedPage;
        }
        const page = this.threadPage === null ? lastPage : Math.min(this.threadPage, lastPage);
        const start = page * PAGE_SIZE;
        this.renderedPage = page;
        reconcileMessages(this.el('thread-messages'), this.items.slice(start, start + PAGE_SIZE), item => messageMarkup(item, this.data, this.config));
        for (const field of this.el('thread-messages').querySelectorAll('[data-draft]')) {
            const saved = this.drafts.get(`${this.api.office}:${field.dataset.draft}`);
            if (saved != null) field.value = saved;
        }
        this.el('thread-empty').hidden = this.items.length > 0;
        this.el('thread-empty').textContent = 'El trabajo está registrado. Las respuestas y entregas aparecerán aquí.';
        updateRegion(this.el('thread-pagination'), this.items.length > PAGE_SIZE ? `<button type="button" data-thread-page="${page - 1}" ${page === 0 ? 'disabled' : ''}>Mensajes anteriores</button>
            <span>${start + 1}–${Math.min(start + PAGE_SIZE, this.items.length)} de ${this.items.length}</span>
            <button type="button" data-thread-page="${page + 1}" ${page === lastPage ? 'disabled' : ''}>Siguientes</button>` : '');
        if (scrollToEnd || bottom && this.threadPage === null) {
            region.scrollTop = region.scrollHeight;
            this.el('new-messages').hidden = true;
        } else {
            const next = [...this.el('thread-messages').children].find(element => element.dataset.message === anchorId);
            if (next) region.scrollTop += next.getBoundingClientRect().top - region.getBoundingClientRect().top - offset;
            this.el('new-messages').hidden = false;
        }
        this.el('work-announcement').textContent = 'Trabajo actualizado.';
    }

    newWork(kind, preserveDraft = true) {
        if (preserveDraft) this.drafts.set(this.draftKey(), this.el('composer-text').value);
        this.selected = null;
        this.data = null;
        this.detailSignature = null;
        this.items = [];
        this.selection++;
        this.el('work-inspector').close();
        const url = new URL(location.href);
        url.searchParams.delete('solicitud');
        url.searchParams.delete('chat');
        if (this.api) url.searchParams.set('office', this.api.office);
        history.replaceState(null, '', url);
        this.el('compose-mode').value = kind;
        this.el('composer-text').value = this.drafts.get(this.draftKey()) || '';
        updateRegion(this.el('thread-header'), '<div class="welcome-heading"><p class="eyebrow">Tu oficina, en conversación</p><h1>¿En qué trabajamos hoy?</h1></div>');
        updateRegion(this.el('thread-status'), '');
        this.el('thread-messages').replaceChildren();
        this.el('thread-pagination').innerHTML = '';
        this.el('new-messages').hidden = true;
        this.el('thread-empty').hidden = false;
        this.el('thread-empty').innerHTML = '<h2>Del pedido al resultado, en un solo lugar</h2><p>Contale a tu oficina qué necesitás. Aquí vas a poder seguir los avances y revisar las entregas.</p>';
        updateRegion(this.el('tracking-content'), '<p class="empty-state">El equipo y las tareas aparecerán al iniciar el trabajo.</p>');
        this.composer();
        this.renderHistory();
        this.el('composer-text').focus();
    }

    composer() {
        const kind = this.el('compose-mode').value;
        const chat = this.selected?.kind === 'chat';
        this.el('compose-options').hidden = !!this.selected;
        this.el('compose-agent').hidden = kind === 'request';
        let allowed = !!this.config && (!this.selected || !!this.data);
        let hint = 'Enter agrega una línea. Ctrl/⌘ + Enter envía.';
        if (!this.selected && kind !== 'chat' && !this.config?.politica?.activo) {
            allowed = false;
            hint = 'Configurá el coordinador y el presupuesto en Configuración → Orquestación.';
        }
        if (!this.selected && kind !== 'request' && !this.el('compose-agent').value) allowed = false;
        if (this.selected && !chat && this.data?.conversacion?.estado !== 'ACTIVA') {
            allowed = false;
            hint = 'Los mensajes de seguimiento se habilitan cuando la conversación está activa.';
        }
        if (this.selected?.kind === 'assignment') {
            allowed = false;
            hint = 'Este encargo conserva su flujo de entrega y aprobaci\u00f3n. Para intercambiar mensajes, abr\u00ed una conversaci\u00f3n directa.';
        }
        if (this.data?.solicitud && !['EN_CURSO', 'EN_REVISION'].includes(this.data.solicitud.estado)) {
            allowed = false;
            hint = 'Esta solicitud no admite seguimiento en su estado actual.';
        }
        if (this.selected?.kind === 'request' && allowed) {
            hint = 'El coordinador recibir\u00e1 tu seguimiento en su pr\u00f3xima intervenci\u00f3n. Las operaciones en curso contin\u00faan.';
        }
        if (chat && this.data?.turns?.length && this.data.turns.at(-1).estado !== 'COMPLETADA') {
            allowed = false;
            hint = 'Esperá el resultado del último mensaje o revisá su reintento en la conversación.';
        }
        this.el('composer-text').disabled = this.busy || !allowed;
        this.el('send-message').disabled = this.busy || !allowed;
        this.el('compose-mode').disabled = this.busy;
        this.el('compose-agent').disabled = this.busy;
        this.el('send-message').textContent = this.busy ? 'Enviando…' : 'Enviar';
        this.el('composer-label').textContent = this.selected ? 'Tu mensaje' : kind === 'request' ? 'Tu solicitud' : 'Mensaje al agente';
        this.el('composer-help').textContent = hint;
    }

    async send() {
        if (this.busy || this.el('send-message').disabled) return;
        const value = this.el('composer-text').value.trim();
        if (!value) return;
        const api = this.api;
        const epoch = this.epoch;
        const original = this.selected;
        const selection = this.selection;
        const draftKey = this.draftKey();
        const kind = this.el('compose-mode').value;
        const agent = this.el('compose-agent').value;
        const key = JSON.stringify([draftKey, value, kind, agent]);
        let operation = this.pending.get(key);
        if (!operation) {
            operation = { id: crypto.randomUUID(), turn: crypto.randomUUID() };
            this.pending.set(key, operation);
        }
        this.busy = true;
        this.composer();
        try {
            let selected = original;
            if (!original && kind === 'chat') {
                const created = await api.createChat(agent, { id: operation.id, titulo: value.slice(0, 100) });
                selected = { id: created.id, kind: 'chat', agent, title: created.titulo, time: created.fecha };
                await api.send(selected, { id: operation.turn, texto: value, reintentar: false });
            } else if (!original) {
                const created = await api.create(kind, kind === 'request'
                    ? { id: operation.id, objetivo: value } : { id: operation.id, agenteId: agent, texto: value });
                selected = { id: created.id, kind, title: value };
            } else if (original.kind === 'chat') {
                await api.send(original, { id: operation.turn, texto: value, reintentar: false });
            } else {
                await api.followUp(original.id, { id: operation.turn, texto: value });
            }
            this.pending.delete(key);
            this.drafts.delete(draftKey);
            if (epoch !== this.epoch || selection !== this.selection || this.disposed) return;
            this.el('composer-text').value = '';
            this.drafts.set(draftKey, '');
            await this.select(selected);
            await this.refresh();
            if (selected.kind === 'chat') await this.loadChats();
        } finally {
            this.busy = false;
            this.composer();
        }
    }

    async approve(form, approved) {
        const approval = this.data?.aprobaciones?.find(item => item.id === form.dataset.approval);
        if (!approval || this.inflight.has(approval.id)) return;
        const reason = form.elements.motivo.value.trim();
        if (!reason) return;
        this.inflight.add(approval.id);
        const api = this.api;
        const selected = this.selected?.id;
        const buttons = [...form.querySelectorAll('button')];
        buttons.forEach(button => button.disabled = true);
        try {
            await api.approve(approval, approved, reason);
            if (api === this.api && selected === this.selected?.id) await this.loadDetail();
        } finally {
            this.inflight.delete(approval.id);
            buttons.forEach(button => button.disabled = false);
        }
    }

    async control(action) {
        const item = this.selected;
        if (!item || item.kind === 'chat' || this.inflight.has(item.id)) return;
        const api = this.api;
        if (['cancelar', 'eliminar', 'reactivar'].includes(action)) {
            const accepted = await this.confirm(action === 'eliminar' ? '¿Eliminar de tu lista?' : action === 'cancelar' ? '¿Cancelar este trabajo?' : '¿Continuar el trabajo?',
                action === 'eliminar' ? 'El historial técnico y los consumos se conservan.'
                    : action === 'reactivar' ? 'Confirmá que revisaste y resolviste el motivo del bloqueo.' : 'Se solicitará la cancelación de las operaciones pendientes.');
            if (!accepted) return;
        }
        this.inflight.add(item.id);
        try {
            await api.control(item.id, action);
        } finally {
            this.inflight.delete(item.id);
        }
        if (api !== this.api) return;
        if (this.selected?.id !== item.id) return;
        if (action === 'eliminar') {
            this.rows = this.rows.filter(row => row.id !== item.id);
            this.newWork('request');
        }
        await this.refresh();
    }

    async click(event) {
        const target = event.target.closest('button');
        if (!target || target.disabled) return;
        await this.perform(async () => {
            if (target.hasAttribute('data-load-history')) {
                target.disabled = true;
                try {
                    await this.loadOlder();
                } finally {
                    target.disabled = false;
                }
            } else if (target.dataset.new) this.newWork(target.dataset.new);
            else if (target.dataset.collapse) this.togglePanel(target.dataset.collapse, false);
            else if (target.dataset.select) {
                const item = [...this.rows, ...this.chatRows].find(item => item.id === target.dataset.select);
                if (item) await this.select(item);
            } else if (target.dataset.historyPage != null) {
                this.historyPage = Number(target.dataset.historyPage);
                this.renderHistory();
                this.el('history-list').scrollTop = 0;
            } else if (target.dataset.threadPage != null) {
                this.threadPage = Number(target.dataset.threadPage);
                this.renderThread();
                this.el('conversation-scroll').scrollTop = 0;
            } else if (target.dataset.action === 'inspect' || target.dataset.inspect) {
                this.openInspector(target.dataset.inspect || 'runs', target.dataset.focusRecord);
            } else if (target.dataset.action) await this.control(target.dataset.action);
            else if (target.dataset.copy || target.dataset.download) {
                const item = this.items.find(item => item.id === (target.dataset.copy || target.dataset.download));
                if (!item) return;
                if (target.dataset.copy) {
                    await navigator.clipboard.writeText(item.body);
                    this.el('work-announcement').textContent = 'Respuesta copiada.';
                    target.textContent = 'Copiado';
                } else {
                    const href = URL.createObjectURL(new Blob([item.body], { type: 'text/plain;charset=utf-8' }));
                    const anchor = document.createElement('a');
                    anchor.href = href;
                    anchor.download = `${(item.artifact?.nombre || 'Entregable').replace(/[^\p{L}\p{N} _-]/gu, '')}.txt`;
                    anchor.click();
                    URL.revokeObjectURL(href);
                }
            } else if (target.dataset.jumpApproval) {
                this.jump(item => item.approvals?.some(approval => approval.id === target.dataset.jumpApproval));
            } else if (target.dataset.taskDeliveries) {
                this.jump(item => item.task === target.dataset.taskDeliveries && item.kind === 'delivery');
            } else if (target.dataset.task) {
                this.togglePanel('tracking', true);
                const card = [...this.root.querySelectorAll('[data-task-card]')].find(card => card.dataset.taskCard === target.dataset.task);
                if (card) {
                    card.open = true;
                    card.scrollIntoView({ block: 'nearest' });
                }
            } else if (target.dataset.evidence) {
                const tool = this.data.invocaciones?.some(item => item.id === target.dataset.evidence);
                this.openInspector(tool ? 'tools' : 'audit', target.dataset.evidence);
            }
            else if (target.dataset.retryTurn) await this.retryTurn(target.dataset.retryTurn);
        });
    }

    jump(predicate) {
        const index = this.items.findIndex(predicate);
        if (index < 0) {
            this.connection('Todavía no hay una entrega disponible para esta tarea.');
            return;
        }
        this.threadPage = Math.floor(index / PAGE_SIZE);
        this.renderThread();
        const element = [...this.el('thread-messages').children].find(element => element.dataset.message === this.items[index].id);
        element?.scrollIntoView({ block: 'start', behavior: 'smooth' });
        element?.focus({ preventScroll: true });
        if (window.matchMedia('(max-width: 760px)').matches) this.togglePanel('tracking', false);
    }

    async retryTurn(id) {
        const turn = this.data?.turns?.find(turn => turn.id === id);
        const selected = this.selected;
        const api = this.api;
        if (!turn || this.busy) return;
        if (!await this.confirm('¿Reintentar el último mensaje?', 'Un intento sin confirmar pudo generar consumo. El mismo mensaje se conserva; no se creará otro.')) return;
        if (this.busy) return;
        this.busy = true;
        this.composer();
        try {
            await api.send(selected, { id, texto: turn.solicitud, reintentar: true });
            if (api === this.api && this.selected?.id === selected.id) await this.loadDetail();
        } finally {
            this.busy = false;
            this.composer();
        }
    }

    openInspector(tab, focusId) {
        if (!this.data) return;
        this.inspectionTab = tab;
        this.inspectionPage = 0;
        const records = this.sortedInspectionRecords(tab);
        const index = focusId ? records.findIndex(record => record.id === focusId) : -1;
        if (index >= 0) this.inspectionPage = Math.floor(index / PAGE_SIZE);
        this.renderInspector();
        if (!this.el('work-inspector').open) this.el('work-inspector').showModal();
        if (index >= 0) {
            const detail = this.el('inspection-content').querySelector(`[data-record="${index}"]`);
            detail.open = true;
            this.expandRecord(detail);
            detail.scrollIntoView({ block: 'nearest' });
        }
    }

    sortedInspectionRecords(tab) {
        return sortInspectionRecords(inspectionRecords(tab, this.data, this.config), this.inspectionSorts.get(tab));
    }

    renderInspector() {
        this.records = this.sortedInspectionRecords(this.inspectionTab);
        this.inspectionPage = Math.min(this.inspectionPage, Math.max(0, Math.ceil(this.records.length / PAGE_SIZE) - 1));
        updateRegion(this.el('inspection-tabs'), inspectionTabs.map(([key, label]) => `<button type="button" role="tab" id="tab-${key}" aria-controls="inspection-content" tabindex="${key === this.inspectionTab ? 0 : -1}" aria-selected="${key === this.inspectionTab}" data-inspection-tab="${key}">${label}</button>`).join(''));
        this.el('inspection-content').setAttribute('aria-labelledby', `tab-${this.inspectionTab}`);
        updateRegion(this.el('inspection-content'), inspectorMarkup(this.records, this.inspectionTab, this.data, this.inspectionPage, PAGE_SIZE, this.inspectionSorts.get(this.inspectionTab)));
        for (const detail of this.el('inspection-content').querySelectorAll('details[open][data-record]')) this.expandRecord(detail);
    }

    expandRecord(detail) {
        const record = this.records[Number(detail.dataset.record)];
        if (!record) return;
        const region = detail.closest('.inspection-record').querySelector('[data-record-content]');
        const raw = JSON.stringify(record.raw, null, 2);
        if (region.savedValue === raw) return;
        const pre = document.createElement('pre');
        pre.textContent = raw;
        const copy = document.createElement('button');
        copy.type = 'button';
        copy.textContent = 'Copiar registro';
        copy.onclick = () => this.perform(async () => {
            await navigator.clipboard.writeText(raw);
            copy.textContent = 'Copiado';
        });
        region.replaceChildren(copy, pre);
        region.savedValue = raw;
    }

    inspectorClick(event) {
        const target = event.target.closest('button');
        if (!target || target.disabled) return;
        if (target.dataset.inspectionTab) this.openInspector(target.dataset.inspectionTab);
        if (target.dataset.inspectSort) {
            const key = target.dataset.inspectSort;
            const previous = this.inspectionSorts.get(this.inspectionTab);
            const direction = previous?.key === key && previous.direction === 'ascending'
                ? 'descending' : 'ascending';
            this.inspectionSorts.set(this.inspectionTab, { key, direction });
            this.inspectionPage = 0;
            this.renderInspector();
            this.el('inspection-content').scrollTop = 0;
        }
        if (target.dataset.inspectPage != null) {
            this.inspectionPage = Number(target.dataset.inspectPage);
            this.renderInspector();
            this.el('inspection-content').scrollTop = 0;
        }
        if (target.dataset.retryTool) this.perform(async () => {
            const api = this.api;
            const selected = this.selected?.id;
            const invocation = target.dataset.retryTool;
            if (this.inflight.has(invocation)) return;
            if (!await this.confirm('¿Solicitar un reintento seguro?', 'El dominio verificará si la operación puede repetirse. Revisá antes su resultado original.')) return;
            if (this.inflight.has(invocation)) return;
            this.inflight.add(invocation);
            target.disabled = true;
            try {
                await api.retryTool(invocation);
                if (api === this.api && selected === this.selected?.id) await this.loadDetail();
            } finally {
                this.inflight.delete(invocation);
                target.disabled = false;
            }
        });
    }

    togglePanel(panel, visible) {
        const className = `${panel}-collapsed`;
        const show = visible ?? this.root.classList.contains(className);
        if (show && window.matchMedia('(max-width: 760px)').matches) {
            const other = panel === 'history' ? 'tracking' : 'history';
            this.root.classList.add(`${other}-collapsed`);
            this.el(`toggle-${other}`).setAttribute('aria-expanded', 'false');
        }
        this.root.classList.toggle(className, !show);
        this.el(`toggle-${panel}`).setAttribute('aria-expanded', String(show));
        if (!show && this.el(`${panel}-panel`).contains(document.activeElement)) {
            this.el(`toggle-${panel}`).focus();
        }
    }

    connection(message) {
        if (this.disposed) return;
        this.el('connection-status').textContent = message;
        this.el('connection-status').hidden = !message;
    }

    async perform(action) {
        try {
            await action();
        } catch (error) {
            if (!this.disposed) await Swal.fire({ icon: 'error', titleText: 'No se pudo completar', text: error.message,
                target: this.el('work-inspector').open ? this.el('work-inspector') : document.body,
                confirmButtonText: 'Entendido', heightAuto: false });
        }
    }

    async confirm(title, description) {
        const result = await Swal.fire({ titleText: title, text: description, icon: 'question',
            target: this.el('work-inspector').open ? this.el('work-inspector') : document.body,
            showCancelButton: true, confirmButtonText: 'Confirmar', cancelButtonText: 'Volver', heightAuto: false });
        return result.isConfirmed;
    }

    dispose() {
        this.disposed = true;
        this.epoch++;
        this.selection++;
        clearTimeout(this.timer);
    }
}
