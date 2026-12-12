import type { ScenePayload } from '../domain/scene';
import type { OfficeTemplateRepository } from '../domain/office-templates';

// Layouts and asset versions are authored data. The editor receives an ordinary,
// independently editable scene and persists it through the existing appearance API.
export async function showOfficeTemplates(host: HTMLElement, repository: OfficeTemplateRepository, open: (load: () => Promise<ScenePayload>) => Promise<void>): Promise<void> {
    const templates = await repository.list();
    host.closest<HTMLElement>('section')!.hidden = templates.length < 2;
    if (templates.length < 2) { host.replaceChildren(); return; }
    const cards = templates.map(template => {
        const card = document.createElement('article'); card.className = 'office-template';
        const image = document.createElement('img'); image.src = template.preview; image.alt = template.name; image.loading = 'lazy';
        const title = document.createElement('h3'); title.textContent = template.name;
        const description = document.createElement('p'); description.textContent = template.description;
        const button = document.createElement('button'); button.textContent = 'Abrir esta oficina';
        button.addEventListener('click', () => void open(async () => {
            const payload = await repository.load(template, {progressive: true});
            // Each copy owns its element identities; templates never carry agents or sessions.
            for (const item of [...payload.document.instances, ...payload.document.surfaces]) item.id = crypto.randomUUID();
            return payload;
        }));
        card.append(image, title, description, button); return card;
    });
    host.replaceChildren(...cards);
}
