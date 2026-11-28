import Swal from 'sweetalert2';
import type { CatalogRepository, CatalogResource, CatalogVersion, ResourcePreview } from '../domain/catalog';
import type { AmbientRepository, AmbientWorkspace } from '../domain/ambient';

export function startCharacterLibrary(catalog: CatalogRepository, ambient: AmbientRepository, workspace: AmbientWorkspace & {addCharacter(resource: CatalogResource, version: CatalogVersion, character: {name: string; agentId: string | null; workplaceId?: string | null}): Promise<void>}, ensure: () => Promise<boolean>, createPreview: (host:HTMLElement)=>ResourcePreview) {
    const panel=document.getElementById('ambient-panel')!;
    const button=document.createElement('button'); button.type='button'; button.id='add-character';button.textContent='Agregar';button.setAttribute('aria-label','Agregar personaje');panel.querySelector('#ambient-add-slot')!.append(button);
    const dialog=document.createElement('dialog');dialog.className='appearance-dialog character-library';dialog.setAttribute('aria-label','Agregar personaje');
    dialog.innerHTML=`<div class="dialog-head"><span>Agregar personaje</span><button type="button" class="icon-button" aria-label="Cerrar">&times;</button></div>
    <form class="appearance-body">
      <div class="character-carousel" role="region" aria-roledescription="carrusel" aria-label="Personajes disponibles" tabindex="0">
        <div class="character-stage"><button type="button" class="character-previous" aria-label="Personaje anterior"><svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="m14 5-7 7 7 7"/></svg></button><div class="character-preview" aria-label="Vista previa 3D del personaje"></div><button type="button" class="character-next" aria-label="Personaje siguiente"><svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="m10 5 7 7-7 7"/></svg></button></div>
        <div class="character-caption" aria-live="polite"><strong class="character-model-name"></strong><span class="character-counter"></span></div>
        <p class="character-preview-status" role="status"></p>
      </div>
      <div class="character-fields"><input type="hidden" name="model"><label>Agente<select name="agent"><option value="">Sin agente</option></select></label><label>Puesto de trabajo<select name="workplace"><option value="">Sin puesto asignado</option></select></label><label>Nombre<input name="name" required maxlength="150" placeholder="Nombre del personaje"></label><div class="actions"><button type="submit" class="primary-action">Colocar en la oficina</button></div></div>
    </form>`;
    document.body.append(dialog);const form=dialog.querySelector('form')!;
    const previewHost=dialog.querySelector<HTMLElement>('.character-preview')!;
    const carousel=dialog.querySelector<HTMLElement>('.character-carousel')!;
    const previous=dialog.querySelector<HTMLButtonElement>('.character-previous')!, next=dialog.querySelector<HTMLButtonElement>('.character-next')!;
    const previewStatus=dialog.querySelector<HTMLElement>('.character-preview-status')!;
    let preview:ResourcePreview|undefined;let generation=0;
    const releasePreview=()=>{generation++;preview?.dispose();preview=undefined;};
    const closeDialog=()=>{releasePreview();dialog.close();};
    dialog.addEventListener('close',releasePreview);
    const field=(name:string)=>form.elements.namedItem(name) as HTMLInputElement;
    dialog.querySelector('button')!.onclick=closeDialog;
    let resources:CatalogResource[]=[];
    async function showPreview(){
        const token=++generation;preview?.dispose();preview=undefined;previewHost.replaceChildren();
        const resource=resources.find(r=>r.id===field('model').value);
        const version=resource?.versiones.filter(v=>v.estado==='PUBLICADA').sort((a,b)=>b.numero-a.numero)[0];if(!version)return;
        previewStatus.textContent='Cargando personaje…';carousel.setAttribute('aria-busy','true');
        try {
            const bytes=await catalog.file(version.id);if(token!==generation||!dialog.open)return;
            const current=createPreview(previewHost);preview=current;
            const clips=await current.model(bytes);if(token!==generation||!dialog.open)return;
            current.animate(clips.indexOf('idle'));previewStatus.textContent='';
        } catch(error) {
            if(token===generation&&dialog.open)previewStatus.textContent='No se pudo cargar la vista previa. Podés elegir otro personaje.';
        } finally { if(token===generation)carousel.setAttribute('aria-busy','false'); }
    }
    let selectedIndex=0;
    function selectModel(index:number){
        const old=resources[selectedIndex];selectedIndex=(index+resources.length)%resources.length;
        const resource=resources[selectedIndex];field('model').value=resource.id;
        if(!field('name').value||field('name').value===old?.nombre)field('name').value=resource.nombre;
        dialog.querySelector('.character-model-name')!.textContent=resource.nombre;
        dialog.querySelector('.character-counter')!.textContent=`${selectedIndex+1} de ${resources.length}`;
        previous.disabled=next.disabled=resources.length<2;
        void showPreview();
    }
    previous.onclick=()=>selectModel(selectedIndex-1);next.onclick=()=>selectModel(selectedIndex+1);
    carousel.addEventListener('keydown',event=>{
        if(event.key==='ArrowLeft'||event.key==='ArrowRight'){
            event.preventDefault();selectModel(selectedIndex+(event.key==='ArrowLeft'?-1:1));
        }
    });
    let busy=false;
    const alert=(text:string)=>Swal.fire({icon:'error',titleText:'No se pudo agregar',text,target:dialog.open?dialog:document.body,heightAuto:false,confirmButtonText:'Aceptar',customClass:{popup:'office-alert'}});
    button.onclick=async()=>{
        if(busy||!await ensure())return;
        busy=true;button.disabled=true;
        try {
            const config=await catalog.configuration();
            const stored=localStorage.getItem('nagaira-office-id');
            const office=config.oficinas.find(o=>o.id===stored)?.id ?? config.oficinas[0]?.id;
            if(!office)throw Error('Crea o selecciona una oficina primero.');
            resources=[];
            for(let page=0;page<50;page++){
                const items=await catalog.list(office,page,'PERSONAJE');resources.push(...items);
                if(items.length<config.tamanoPagina)break;
            }
            resources=resources.filter(r=>r.versiones.some(v=>v.estado==='PUBLICADA'));
            if(!resources.length)throw Error('No hay personajes publicados en el catálogo.');
            selectedIndex=0;
            const assigned=new Set(workspace.capture().instances.map(i=>i.actor?.agentId).filter(Boolean));
            const agents=await ambient.agents(office);
            (field('agent') as unknown as HTMLSelectElement).replaceChildren(new Option('Personaje ambiental · sin agente',''),...agents.filter(a=>!assigned.has(a.id)).map(a=>new Option(a.nombre,a.id)));
            (field('workplace') as unknown as HTMLSelectElement).replaceChildren(new Option('Sin puesto asignado',''),...workspace.capture().instances.filter(i=>/^silla /i.test(i.name)||i.interactions?.some(a=>a.steps.some(s=>s.clip==='work'))).map(i=>new Option(i.name,i.id)));field('name').value=resources[0].nombre;
            field('agent').onchange=()=>{ const agent=agents.find(a=>a.id===field('agent').value);if(agent)field('name').value=agent.nombre; };
            dialog.showModal();
            selectModel(0);
        }catch(e){await alert(e instanceof Error?e.message:String(e));}
        finally{busy=false;button.disabled=false;}
    };
    form.onsubmit=async e=>{
        e.preventDefault();if(busy)return;busy=true;
        const submit=form.querySelector<HTMLButtonElement>('[type=submit]')!;submit.disabled=true;
        try{
            const resource=resources.find(r=>r.id===field('model').value)!;
            const version=resource.versiones.filter(v=>v.estado==='PUBLICADA').sort((a,b)=>b.numero-a.numero)[0];
            await workspace.addCharacter(resource,version,{name:field('name').value.trim(),agentId:field('agent').value||null,workplaceId:field('workplace').value||null});
            closeDialog();panel.hidden=true;
        }catch(e){await alert(e instanceof Error?e.message:String(e));}
        finally{busy=false;submit.disabled=false;}
    };
}
