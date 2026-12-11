import { marked } from 'marked';
import DOMPurify from 'dompurify';

export function markdown(text: string): string {
    const rendered = marked.parse(String(text ?? ''), { async: false, gfm: true });
    const clean = DOMPurify.sanitize(rendered, {
        USE_PROFILES: { html: true },
        FORBID_TAGS: ['img', 'video', 'audio', 'style', 'form', 'input', 'button'],
        FORBID_ATTR: ['style', 'id', 'name'],
        ALLOW_DATA_ATTR: false
    });
    const template = document.createElement('template');
    template.innerHTML = clean;
    for (const anchor of template.content.querySelectorAll('a')) {
        const href = anchor.getAttribute('href') || '';
        if (!/^(https?:|mailto:)/i.test(href)) {
            anchor.removeAttribute('href');
        } else {
            anchor.target = '_blank';
            anchor.rel = 'noopener noreferrer';
        }
    }
    return template.innerHTML;
}
