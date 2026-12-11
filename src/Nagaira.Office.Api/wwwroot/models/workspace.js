import { ModelRepository } from './repository.js';
import { catalogMarkup, catalogRows, filterRows, headings, pagination, rowsMarkup } from './catalog.js';
import { editorMarkup, readEditor, tabs } from './editor.js';

export class ModelWorkspace {
    constructor(options) {
        this.options = options;
        this.repository = new ModelRepository(options);
        this.root = document.createElement('section');
        this.root.className = 'models-workspace';
        this.state = { search: '', provider: '', capability: '', active: '', configuration: '',
            sort: 'name', direction: 1, page: 0, size: 24 };
        this.catalogScroll = 0;
        this.model = null;
        this.busy = false;
        this.bind();
    }

    mount(host) {
        host.replaceChildren(this.root);
        if (!this.model) this.showCatalog();
    }

    bind() {
        this.root.addEventListener('click', event => this.click(event));
        this.root.addEventListener('input', event => {
            if (event.target.dataset.filter === 'search') this.filter(event.target);
        });
        this.root.addEventListener('change', event => {
            const target = event.target;
            if (target.dataset.filter && target.dataset.filter !== 'search') this.filter(target);
            if (target.hasAttribute('data-page-size') && Number.isSafeInteger(target.valueAsNumber) && target.valueAsNumber > 0) {
                this.state.size = target.valueAsNumber;
                this.state.page = 0;
                this.renderRows();
                this.root.querySelector('[data-page-size]').focus({ preventScroll: true });
            }
            if (target.name === 'runtimeEnabled' || target.name === 'generationEnabled') this.configureFields();
            if (target.name === 'nombre') this.root.querySelector('.model-editor-heading h1').textContent = target.value || this.model.nombre;
        });
        this.root.addEventListener('keydown', event => {
            const tab = event.target.closest('[data-tab]');
            if (!tab || !['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
            event.preventDefault();
            const index = tabs.findIndex(([key]) => key === tab.dataset.tab);
            const next = event.key === 'Home' ? 0 : event.key === 'End' ? tabs.length - 1
                : (index + (event.key === 'ArrowRight' ? 1 : -1) + tabs.length) % tabs.length;
            this.selectTab(tabs[next][0], true);
        });
        this.root.addEventListener('submit', event => {
            event.preventDefault();
            this.save(event.target);
        });
    }

    click(event) {
        const button = event.target.closest('button');
        if (!button || button.disabled) return;
        if (button.dataset.edit) this.openEditor(button.dataset.edit);
        if (button.hasAttribute('data-providers')) this.options.navigate('providers');
        if (button.hasAttribute('data-cancel')) this.showCatalog();
        if (button.dataset.tab) this.selectTab(button.dataset.tab);
        if (button.dataset.sort) {
            const key = button.dataset.sort;
            this.state.direction = key === this.state.sort ? -this.state.direction : 1;
            this.state.sort = key;
            this.state.page = 0;
            this.renderRows();
            this.root.querySelector(`[data-sort="${key}"]`).focus({ preventScroll: true });
        }
        if (button.dataset.page != null) {
            this.state.page = Number(button.dataset.page);
            this.renderRows();
        }
        if (button.hasAttribute('data-clear')) {
            Object.assign(this.state, { search: '', provider: '', capability: '', active: '', configuration: '', page: 0 });
            this.showCatalog();
            this.root.querySelector('[data-filter="search"]').focus();
        }
    }

    filter(input) {
        this.state[input.dataset.filter] = input.value;
        this.state.page = 0;
        this.renderRows();
    }

    showCatalog(message) {
        this.model = null;
        this.data = this.repository.snapshot();
        this.root.innerHTML = catalogMarkup(this.data, this.state);
        const feedback = document.createElement('p');
        feedback.className = 'model-feedback';
        feedback.setAttribute('role', 'status');
        feedback.hidden = !message;
        feedback.textContent = message || '';
        this.root.querySelector('.model-heading').after(feedback);
        this.renderRows();
        this.root.querySelector('.model-table-scroll').scrollTop = this.catalogScroll;
    }

    renderRows() {
        const rows = filterRows(catalogRows(this.data), this.state);
        this.state.page = Math.min(this.state.page, Math.max(0, Math.ceil(rows.length / this.state.size) - 1));
        const start = this.state.page * this.state.size;
        this.root.querySelector('thead').innerHTML = headings(this.state);
        this.root.querySelector('tbody').innerHTML = rowsMarkup(rows.slice(start, start + this.state.size));
        this.root.querySelector('.model-pagination').innerHTML = pagination(this.state, rows.length);
        this.root.querySelector('.model-table-scroll').scrollTop = 0;
    }

    openEditor(id) {
        const model = this.data.models.find(item => item.id === id);
        if (!model) return;
        this.catalogScroll = this.root.querySelector('.model-table-scroll').scrollTop;
        this.model = structuredClone(model);
        this.editorData = structuredClone(this.data);
        this.root.innerHTML = editorMarkup(this.model, this.editorData);
        this.configureFields();
        this.root.querySelector('[data-tab="general"]').focus({ preventScroll: true });
    }

    selectTab(key, focus = false) {
        for (const button of this.root.querySelectorAll('[data-tab]')) {
            const selected = button.dataset.tab === key;
            button.setAttribute('aria-selected', String(selected));
            button.tabIndex = selected ? 0 : -1;
            if (selected && focus) button.focus({ preventScroll: true });
        }
        for (const panel of this.root.querySelectorAll('[role="tabpanel"]')) panel.hidden = panel.id !== `model-panel-${key}`;
        this.root.querySelector('.model-editor-scroll').scrollTop = 0;
    }

    configureFields() {
        const form = this.root.querySelector('form');
        const enabled = form.elements.runtimeEnabled.checked;
        for (const fields of form.querySelectorAll('[data-runtime]')) fields.disabled = !enabled;
        form.querySelector('[data-generation]').disabled = !enabled || !form.elements.generationEnabled.checked;
        for (const name of ['factorEstimacionEntrada', 'tokensAdicionalesEntrada', 'tokensSalidaIniciales', 'incrementoTokensSalida']) {
            form.elements[name].required = true;
        }
    }

    validate(form) {
        const invalid = [...form.elements].find(field => field.willValidate && !field.checkValidity());
        if (!invalid) return true;
        const panel = invalid.closest('[role="tabpanel"]');
        if (panel) this.selectTab(panel.id.replace('model-panel-', ''));
        invalid.focus();
        invalid.reportValidity();
        return false;
    }

    async save(form) {
        if (this.busy || !this.model?.activo || !this.validate(form)) return;
        const feedback = this.root.querySelector('.model-feedback');
        const controls = [...form.querySelectorAll('button, input, select, textarea, fieldset')];
        const disabled = controls.map(control => control.disabled);
        this.busy = true;
        try {
            const { values, capabilityIds } = readEditor(form, this.model, this.editorData);
            controls.forEach(control => control.disabled = true);
            feedback.textContent = 'Guardando y verificando con el servidor\u2026';
            feedback.hidden = false;
            feedback.classList.remove('error');
            await this.repository.save(this.model, values, capabilityIds);
            this.showCatalog('Modelo guardado. Datos y capacidades verificados en el servidor.');
        } catch (error) {
            feedback.textContent = `${error.message || 'No se pudo guardar el modelo.'} Los campos del formulario se conservan.`;
            feedback.classList.add('error');
            feedback.setAttribute('role', 'alert');
            feedback.hidden = false;
        } finally {
            controls.forEach((control, index) => control.disabled = disabled[index]);
            this.busy = false;
        }
    }
}
