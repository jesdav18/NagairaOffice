import Swal from 'sweetalert2';
interface SessionState { autenticado: boolean; nombre: string | null; administrador: boolean; requiereConfiguracion: boolean; puedeInicializar: boolean; }
export function startAuthentication(endpoint: string, catalogEndpoint: string): { ensure: () => Promise<boolean>; ensureInitial: () => Promise<boolean>; ensureAdmin: () => Promise<boolean> } {
    const dialog = document.getElementById('auth-dialog') as HTMLDialogElement;
    const form = document.getElementById('auth-form') as HTMLFormElement;
    const notice = document.getElementById('auth-notice')!;
    const button = document.getElementById('session-button')!;
    const submit = form.querySelector('button[type=submit]') as HTMLButtonElement;
    let state: SessionState | undefined;
    let refreshing: Promise<void> | undefined;
    let continuation: ((value: boolean) => void) | undefined;
    async function request(path: string, data?: unknown): Promise<Response> {
        const response = await fetch(endpoint + path, data ? { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Nagaira-Request': '1' }, body: JSON.stringify(data) } : undefined);
        if (!response.ok) { const error = await response.json().catch(() => ({})); throw new Error(error.detail || 'No se pudo acceder (' + response.status + ').'); }
        return response;
    }
    async function fetchState(): Promise<void> {
        state = await (await request('/estado')).json();
        button.textContent = state!.autenticado ? 'Salir · ' + state!.nombre : 'Ingresar';
        document.getElementById('manage-access')!.hidden = !state!.administrador;
        document.getElementById('open-settings')!.hidden = state!.autenticado && !state!.administrador;
    }
    function refresh(): Promise<void> {
        return refreshing ??= fetchState().finally(() => { refreshing = undefined; });
    }
    async function ensure(check = refresh()): Promise<boolean> {
        try { await check; }
        catch (error) { notice.textContent = error instanceof Error ? error.message : 'No se pudo consultar la sesión.'; dialog.showModal(); submit.disabled = true; return false; }
        if (state!.autenticado) return true;
        notice.textContent = state!.requiereConfiguracion ? 'Creá la primera cuenta administradora desde esta máquina.' : 'Ingresá para administrar tus recursos y oficinas.';
        document.getElementById('auth-name-label')!.hidden = !state!.requiereConfiguracion;
        (form.elements.namedItem('nombre') as HTMLInputElement).required = state!.requiereConfiguracion;
        (form.elements.namedItem('password') as HTMLInputElement).autocomplete = state!.requiereConfiguracion ? 'new-password' : 'current-password';
        (form.elements.namedItem('password') as HTMLInputElement).minLength = state!.requiereConfiguracion ? 12 : 1;
        submit.textContent = state!.requiereConfiguracion ? 'Crear cuenta administradora' : 'Ingresar';
        submit.disabled = state!.requiereConfiguracion && !state!.puedeInicializar;
        if (submit.disabled) notice.textContent = 'La primera cuenta debe crearse desde localhost en el servidor.';
        if (!dialog.open) dialog.showModal();
        return new Promise(resolve => { continuation?.(false); continuation = resolve; });
    }
    form.addEventListener('submit', async event => {
        event.preventDefault(); submit.disabled = true;
        const data = Object.fromEntries(new FormData(form));
        try {
            await request(state!.requiereConfiguracion ? '/inicializar' : '/ingresar', data);
            (form.elements.namedItem('password') as HTMLInputElement).value = '';
            await refresh(); continuation?.(true); continuation = undefined; dialog.close();
        } catch (error) { notice.textContent = error instanceof Error ? error.message : 'No se pudo ingresar.'; }
        finally { submit.disabled = false; }
    });
    dialog.addEventListener('close', () => { (form.elements.namedItem('password') as HTMLInputElement).value = ''; continuation?.(false); continuation = undefined; });
    document.getElementById('auth-close')!.addEventListener('click', () => dialog.close());
    button.addEventListener('click', async () => {
        if (!state?.autenticado) { await ensure(); return; }
        try { await request('/salir', {}); location.reload(); } catch (error) { notice.textContent = String(error); dialog.showModal(); }
    });
    const initial = refresh();
    void initial.catch(() => { button.textContent = 'Ingresar'; });
    const membersDialog = document.getElementById('members-dialog') as HTMLDialogElement;
    const memberForm = document.getElementById('member-form') as HTMLFormElement;
    const memberNotice = document.getElementById('member-notice')!;
    const officeSelection = document.getElementById('member-offices') as HTMLSelectElement;
    document.getElementById('manage-access')!.addEventListener('click', async () => {
        if (!await ensure()) return;
        membersDialog.showModal();
        try {
            const response = await fetch(catalogEndpoint + '/configuracion');
            if (!response.ok) throw new Error('No se pudieron consultar las oficinas.');
            const config = await response.json();
            officeSelection.replaceChildren(...config.oficinas.map((office: { id: string; nombre: string }) => new Option(office.nombre, office.id)));
            memberNotice.textContent = 'Creá una cuenta con acceso al catálogo. Elegí las oficinas privadas que podrá consultar.';
        } catch (error) { memberNotice.textContent = String(error); }
    });
    document.getElementById('members-close')!.addEventListener('click', () => membersDialog.close());
    membersDialog.addEventListener('close', () => { (memberForm.elements.namedItem('password') as HTMLInputElement).value = ''; });
    memberForm.addEventListener('submit', async event => {
        event.preventDefault();
        const button = memberForm.querySelector('button[type=submit]') as HTMLButtonElement;
        button.disabled = true;
        const data = new FormData(memberForm);
        try {
            await request('/miembros', { cuenta: { nombre: data.get('nombre'), email: data.get('email'), password: data.get('password') }, oficinas: data.getAll('oficinas'), rolOficina: data.get('rol') });
            memberForm.reset(); memberNotice.textContent = ''; void Swal.fire({ icon: 'success', titleText: 'Cuenta creada', text: 'La persona ya puede ingresar con su email y contraseña.', target: membersDialog, confirmButtonText: 'Aceptar', customClass: { popup: 'office-alert' }, heightAuto: false });
        } catch (error) { memberNotice.textContent = error instanceof Error ? error.message : 'No se pudo crear la cuenta.'; }
        finally { button.disabled = false; }
    });
    return { ensure: () => ensure(), ensureInitial: () => ensure(initial), ensureAdmin: async () => await ensure() && state?.administrador === true };
}
