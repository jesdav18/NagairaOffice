const copySuffix = /(?:\s*·\s*copia(?:\s+\d+)?)+$/i;

export function nextCopyName(name: string, existing: Iterable<string>): string {
    const base = name.replace(copySuffix, '').trim() || 'Elemento';
    const names = new Set(existing);
    for (let index = 1; ; index++) {
        const suffix = ' · copia ' + index;
        const candidate = base.slice(0, 150 - suffix.length).trimEnd() + suffix;
        if (!names.has(candidate)) return candidate;
    }
}

export function repairRepeatedCopyNames(elements: { name: string }[]): void {
    const names = new Set(elements.map(element => element.name));
    for (const element of elements) {
        const suffix = element.name.match(copySuffix)?.[0];
        if (!suffix || (suffix.match(/·/g)?.length ?? 0) < 2) continue;
        element.name = nextCopyName(element.name, names);
        names.add(element.name);
    }
}
