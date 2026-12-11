import { Workbench } from './work/workbench.js';

const workspace = new Workbench(document.querySelector('#workspace'));
workspace.start();
window.addEventListener('pagehide', () => workspace.dispose());
window.addEventListener('pageshow', event => {
    if (event.persisted) location.reload();
});
