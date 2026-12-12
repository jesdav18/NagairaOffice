import { startRoomControls } from './application/room-controls';
import { startCharacterLibrary } from './application/character-library';
import { startEditorLayout } from './application/editor-layout';
import { startAmbient } from './application/ambient-office';
import { ApiAmbientRepository } from './infrastructure/api-ambient-repository';
import { startAppearances } from './application/appearance-library';
import { ApiAppearanceRepository } from './infrastructure/api-appearance-repository';
import { JsonOfficeTemplateRepository } from './infrastructure/json-office-template-repository';
import { startOfficeViewer } from './application/office-viewer';
import { JsonSceneRepository } from './infrastructure/json-scene-repository';
import { ThreeSceneRenderer } from './infrastructure/three-scene-renderer';
import { startAuthentication } from './application/authentication';
import { startCatalog } from './application/catalog-view';
import { ApiCatalogRepository } from './infrastructure/api-catalog-repository';
import { ThreeResourcePreview } from './infrastructure/three-resource-preview';

const resources = document.getElementById('scene')!.dataset.resources!;
const session = startAuthentication(document.body.dataset.auth!, document.body.dataset.catalog!);
const catalog = new ApiCatalogRepository(document.body.dataset.catalog!);
const office = startOfficeViewer(new JsonSceneRepository(resources), (host, selection, error) => new ThreeSceneRenderer(host, selection, error), session.ensureAdmin, catalog, !!localStorage.getItem('nagaira-office-id'));
startCatalog(catalog, host => new ThreeResourcePreview(host), session.ensure, office.use);

const ambient = startAmbient(new ApiAmbientRepository('/api/ambiente'), office, session.ensure, () => appearances.saveCurrent());
startCharacterLibrary(catalog, new ApiAmbientRepository('/api/ambiente'), office, session.ensure, host=>new ThreeResourcePreview(host));
const appearances = startAppearances(new ApiAppearanceRepository('/api/apariencias'), catalog, office, session.ensure, ambient.context, new JsonOfficeTemplateRepository(), session.ensureInitial);

startEditorLayout();

startRoomControls(office);
