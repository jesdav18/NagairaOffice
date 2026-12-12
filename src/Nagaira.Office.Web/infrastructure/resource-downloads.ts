import type { Resource } from '../domain/scene';
import { downloadAsset } from './asset-downloads';

export async function downloadResource(resource: Resource, signal?: AbortSignal) {
    const optimized = resource.optimized;
    if (optimized && optimized.originalSha256 === resource.sha256 && /^[a-f0-9]{64}$/.test(optimized.sha256)) {
        try {
            const result = await downloadAsset(optimized.uri, optimized.sha256, signal);
            return {...result, hash: optimized.sha256};
        } catch (error) {
            signal?.throwIfAborted();
            performance.mark('office:variant-fallback', {detail: {resource: resource.id, error: error instanceof Error ? error.message : String(error)}});
        }
    }
    return {...await downloadAsset(resource.uri, resource.sha256, signal), hash: resource.sha256};
}
