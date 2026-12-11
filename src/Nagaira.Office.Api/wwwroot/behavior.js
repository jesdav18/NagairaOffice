(() => {
 let generation=0;
 const esc=v=>String(v??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
 const labels={Nombre:'Nombre del perfil',EstrategiaSeleccion:'Cómo elegir actividades',PausaEntreActividadesSegundos:'Pausa entre actividades (s)',EsperaLugarSegundos:'Espera máxima por un lugar (s)',MargenActividadSegundos:'Margen para completar una actividad (s)',LimiteSalidaSegundos:'Tiempo máximo para salir del puesto (s)',ReintentoTrabajoSegundos:'Reintentar trabajo después de (s)',MaximoCandidatos:'Muebles a evaluar',IntentosPaseo:'Intentos para encontrar un paseo',AlcancePaseo:'Distancia máxima del paseo',PasoMuestreoPaseo:'Separación de puntos del paseo',EsperaPaseoSegundos:'Pausa si no hay actividad (s)',PriorizarTrabajo:'Priorizar las tareas del agente',RegresarAlPuesto:'Regresar al puesto después de una actividad',AsignarPuestoAutomaticamente:'Asignar un puesto libre automáticamente',VolverAlOrigen:'Volver al punto de inicio',PermitirPaseos:'Pasear cuando no hay actividades'};
 const flags=['PriorizarTrabajo','RegresarAlPuesto','AsignarPuestoAutomaticamente','VolverAlOrigen','PermitirPaseos'];
 const nums=['PausaEntreActividadesSegundos','EsperaLugarSegundos','MargenActividadSegundos','LimiteSalidaSegundos','ReintentoTrabajoSegundos','MaximoCandidatos','IntentosPaseo','AlcancePaseo','PasoMuestreoPaseo','EsperaPaseoSegundos'];
 const bounds={PausaEntreActividadesSegundos:[0,3600,.1],MaximoCandidatos:[1,1000,1],IntentosPaseo:[1,100,1]};
 const number=(key,label,value,min=0,max=3600,step=.1)=>`<label>${esc(label)}<input name="${key}" type="number" value="${esc(value)}" min="${min}" max="${max}" step="${Number.isInteger(step)?step:'any'}" required></label>`;
 const check=(key,label,value)=>`<label class="behavior-toggle"><input name="${key}" type="checkbox" ${value?'checked':''}><span>${esc(label)}</span></label>`;
 const select=(key,label,values,value)=>`<label>${esc(label)}<select name="${key}">${values.map(([id,name])=>`<option value="${esc(id)}" ${String(id)===String(value??'')?'selected':''}>${esc(name)}</option>`).join('')}</select></label>`;
 const save='<div class="behavior-footer"><button type="submit">Guardar cambios</button></div>';
 const activityPreference=a=>{
  const options=[['off','No hacer'],['0.25','Poco'],['1','Normal'],['3','Mucho']];
  if(![.25,1,3].includes(a.PesoSeleccion))options.push([String(a.PesoSeleccion),'Personalizado (conservar)']);
  return options.map(([value,label])=>`<option value="${esc(value)}" ${value===(a.Habilitada?String(a.PesoSeleccion):'off')?'selected':''}>${label}</option>`).join('');
 };
 window.openBehavior=async({officeId,host,request,notice,isCurrent})=>{
  const turn=++generation;let data,tab='profiles',profileId='',assignmentId='',characterId='',steps=[];
  const current=()=>turn===generation&&isCurrent();
  host.innerHTML='<div class="empty" role="status">Cargando comportamiento…</div>';
  const load=async()=>{data=await request('/api/comportamiento/'+officeId);if(current())render();};
  const post=async(section,body)=>{
   const controls=[...host.querySelectorAll('button,input,select')].filter(e=>!e.disabled);controls.forEach(e=>e.disabled=true);
   try{const result=await request('/api/comportamiento/'+officeId+'/'+section,'POST',body);if(result?.profileId)profileId=result.profileId;window.parent.postMessage({type:'nagaira-behavior-saved',officeId},location.origin);if(!current())return;await load();await notice('Cambios guardados.');}
   catch(e){if(current())await notice(e.message,true);}finally{controls.forEach(e=>e.disabled=false);}
  };
  const profileOptions=()=>data.profiles.map(p=>[p.Id,p.Nombre]);
  const assignment=()=>data.assignments.find(a=>a.Id===assignmentId)||data.assignments[0];
  function render(){
   if(!current())return;
   document.getElementById('office-settings-toggle')?.remove();
   host.innerHTML=`<div class="behavior"><div class="behavior-tabs" role="tablist" aria-label="Comportamiento">${[['profiles','Actividades'],['characters','Personajes'],['routines','Rutinas'],['interactions','Interacciones'],['runtime','Motor ambiental']].map(([id,label])=>`<button type="button" role="tab" aria-selected="${tab===id}" data-tab="${id}">${label}</button>`).join('')}</div><div id="behavior-body" role="tabpanel"></div></div>`;
   host.querySelectorAll('[data-tab]').forEach(b=>b.onclick=()=>{tab=b.dataset.tab;render();});
   const toolbar=document.querySelector('.settings-tools');
   if(toolbar){toolbar.querySelector('.behavior-tabs')?.remove();toolbar.prepend(host.querySelector('.behavior-tabs'));}
   if (tab === 'profiles') {
    profiles();
   } else if (tab === 'characters') {
    characters();
   } else if (tab === 'runtime') {
    void window.openAmbientRuntime({
     officeId,
     host: body(),
     request,
     notice,
     isCurrent: () => current() && tab === 'runtime'
    });
   } else if (!data.assignments.length) {
    body().innerHTML = '<div class="empty">Guardá un diseño con personajes y muebles para configurar sus rutinas.</div>';
   } else if (tab === 'routines') {
    routines();
   } else {
    interactions();
   }
  }
  const body=()=>host.querySelector('#behavior-body');
  function profiles(){
   const p=data.profiles.find(p=>p.Id===profileId)||data.profiles.find(p=>p.Id===data.environment.PerfilPredeterminadoId)||data.profiles[0];profileId=p.Id;
   const e=data.environment;
   const users=data.characters.filter(c=>(c.PerfilId||e.PerfilPredeterminadoId)===p.Id);
   body().innerHTML=`<div class="behavior-columns"><section class="behavior-card"><h2>Preferencias de actividades</h2><details class="behavior-profile-context"><summary>Preferencias: ${esc(p.Nombre)} <span>· ${users.length} ${users.length===1?'personaje':'personajes'}</span></summary><p>Estas preferencias se comparten entre los personajes que usan el mismo perfil. Cambiarlas afecta a todos ellos.</p>${select('profile-picker','Cambiar perfil',profileOptions(),profileId)}<p><strong>Se aplica a:</strong> ${users.length?users.map(c=>esc(c.Nombre)).join(', '):'Ningún personaje de este diseño'}${p.Id===e.PerfilPredeterminadoId?' · Perfil predeterminado de la oficina':''}</p></details><form id="behavior-profile"><div class="behavior-table"><table><thead><tr><th>Actividad</th><th data-choice-column>Preferencia</th><th data-priority-column>Orden (primero el menor)</th></tr></thead><tbody>${data.routines.map(r=>{const a=(p.Actividades||[]).find(a=>a.RutinaId===r.Id)||{Habilitada:false,Prioridad:0,PesoSeleccion:1};return `<tr data-activity="${r.Id}"><td>${esc(r.Nombre)}</td><td><select name="preference" aria-label="Preferencia para ${esc(r.Nombre)}">${activityPreference(a)}</select></td><td data-priority-column><input aria-label="Orden de ${esc(r.Nombre)}" name="priority" type="number" min="0" max="10000" step="1" value="${a.Prioridad}" required></td></tr>`;}).join('')}</tbody></table></div><details class="behavior-details"><summary>Nombre de estas preferencias</summary><label>Nombre<input name="Nombre" maxlength="100" value="${esc(p.Nombre)}" required></label></details><details class="behavior-details"><summary>Opciones avanzadas</summary>${select('EstrategiaSeleccion','Cómo elegir actividades',[['ALEATORIA','Elegir al azar según sus preferencias'],['PRIORIDAD','Elegir primero las de mayor prioridad']],p.EstrategiaSeleccion)}${number('PausaEntreActividadesSegundos',labels.PausaEntreActividadesSegundos,p.PausaEntreActividadesSegundos)}<div class="behavior-toggles">${flags.map(k=>check(k,labels[k],p[k])).join('')}</div><div class="behavior-fields">${nums.filter(k=>k!=='PausaEntreActividadesSegundos').map(k=>number(k,labels[k],p[k],...(bounds[k]||[.001,3600,.001]))).join('')}</div><details class="behavior-details"><summary>Reacciones del agente</summary>${(p.Reacciones||[]).map(r=>`<div class="behavior-reaction" data-event="${esc(r.Evento)}"><strong>${r.Evento==='COMPLETADA'?'Tarea completada':r.Evento==='FALLIDA'?'Tarea fallida':esc(r.Evento)}</strong><label>Animación<input name="reactionClip" maxlength="100" value="${esc(r.Animacion)}" required></label>${number('reactionTime','Duración (s)',r.DuracionSegundos,.001,3600,.001)}</div>`).join('')}</details></details><div class="behavior-footer"><button type="button" id="copy-profile">Crear una copia</button><button type="submit">Guardar preferencias</button></div></form></section><section id="office-settings-panel" class="behavior-card behavior-office" hidden><h2>Ajustes de la oficina</h2><form id="behavior-environment">${check('MostrarEtiquetasPersonajes','Mostrar etiquetas de personajes',e.MostrarEtiquetasPersonajes)}${select('PerfilPredeterminadoId','Preferencias predeterminadas',profileOptions(),e.PerfilPredeterminadoId)}<details class="behavior-details"><summary>Capacidad y conexión</summary>${number('MaximoPersonajes','Máximo de personajes',e.MaximoPersonajes,1,100,1)}${number('ReservaSegundos','Vigencia de reservas (s)',e.ReservaSegundos,.1,3600,.1)}${number('DesconexionSegundos','Cerrar por inactividad (s)',e.DesconexionSegundos,.1,3600,.1)}</details>${save}</form></section></div>`;
   body().querySelector('[name="profile-picker"]').onchange=e=>{profileId=e.target.value;profiles();};
   const form=host.querySelector('#behavior-profile');
   function updateStrategy(){
    const priority=form.elements.EstrategiaSeleccion.value==='PRIORIDAD';
    form.querySelectorAll('[data-priority-column]').forEach(el=>el.hidden=!priority);
    form.querySelector('[data-choice-column]').textContent=priority?'Permitir actividad':'Preferencia';
    form.querySelectorAll('[name=preference]').forEach(input=>{
     const previous=input.value;
     if(priority){input.dataset.weight=previous==='off'?(input.dataset.weight||'1'):previous;input.innerHTML='<option value="off">No hacer</option><option value="'+esc(input.dataset.weight)+'">Permitir</option>';input.value=previous==='off'?'off':input.dataset.weight;}
     else input.innerHTML=activityPreference({Habilitada:previous!=='off',PesoSeleccion:Number(previous==='off'?(input.dataset.weight||'1'):previous)});
    });
   }
   form.elements.EstrategiaSeleccion.onchange=updateStrategy;updateStrategy();
   const submit=copy=>{if(!form.reportValidity())return;const values=new FormData(form);const profile={...p,Nombre:values.get('Nombre'),EstrategiaSeleccion:values.get('EstrategiaSeleccion')};nums.forEach(k=>profile[k]=Number(values.get(k)));flags.forEach(k=>profile[k]=values.has(k));if(copy)profile.Nombre+=' (copia)';
    const activities=[...form.querySelectorAll('[data-activity]')].map(row=>{const old=(p.Actividades||[]).find(a=>a.RutinaId===row.dataset.activity);const value=row.querySelector('[name=preference]').value;return {RutinaId:row.dataset.activity,Habilitada:value!=='off',Prioridad:Number(row.querySelector('[name=priority]').value),PesoSeleccion:value==='off'?(old?.PesoSeleccion||1):Number(value)};});
    const reactions=[...form.querySelectorAll('[data-event]')].map(row=>({Evento:row.dataset.event,Animacion:row.querySelector('[name=reactionClip]').value,DuracionSegundos:Number(row.querySelector('[name=reactionTime]').value)}));post('profile',{profile,activities,reactions,copy});};
   form.onsubmit=e=>{e.preventDefault();submit(false);};host.querySelector('#copy-profile').onclick=()=>submit(true);
   const toolbar=document.querySelector('.settings-tools');
   if(toolbar){
    document.getElementById('office-settings-toggle')?.remove();
    const toggle=document.createElement('button');
    toggle.id='office-settings-toggle';toggle.type='button';toggle.title='Ajustes de la oficina';
    toggle.setAttribute('aria-label','Ajustes de la oficina');toggle.setAttribute('aria-expanded','false');toggle.setAttribute('aria-controls','office-settings-panel');
    toggle.innerHTML='<svg viewBox="0 0 24 24" width="19" height="19" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><path d="M4 7h16M4 17h16M9 4v6M15 14v6"/></svg>';
    toolbar.insertBefore(toggle,document.getElementById('page-help'));
    toggle.onclick=()=>{const panel=host.querySelector('#office-settings-panel');panel.hidden=!panel.hidden;toggle.setAttribute('aria-expanded',String(!panel.hidden));};
   }
   host.querySelector('#behavior-environment').onsubmit=e=>{e.preventDefault();const f=new FormData(e.target);post('environment',{MostrarEtiquetasPersonajes:f.has('MostrarEtiquetasPersonajes'),PerfilPredeterminadoId:f.get('PerfilPredeterminadoId'),MaximoPersonajes:Number(f.get('MaximoPersonajes')),ReservaSegundos:Number(f.get('ReservaSegundos')),DesconexionSegundos:Number(f.get('DesconexionSegundos'))});};
  }
  function characters(){
   if(!data.characters.length){body().innerHTML='<div class="empty">Este diseño todavía no tiene personajes guardados.</div>';return;}
   const c=data.characters.find(c=>c.InstanciaPersonajeId===characterId)||data.characters[0];characterId=c.InstanciaPersonajeId;
   body().innerHTML=`<section class="behavior-card behavior-narrow"><h2>Comportamiento del personaje</h2>${select('character-picker','Personaje',data.characters.map(c=>[c.InstanciaPersonajeId,c.Nombre]),characterId)}<form id="behavior-character">${select('PerfilId','Preferencias de este personaje',[['','Usar las de toda la oficina'],...profileOptions()],c.PerfilId)}${check('Autonomo','Elegir actividades automáticamente',c.Autonomo)}<div class="behavior-fields">${number('Velocidad','Velocidad al caminar',c.Velocidad,.1,5,.05)}${number('Radio','Espacio de separación',c.Radio,.05,2,.01)}</div>${save}</form></section>`;
   host.querySelector('[name=character-picker]').onchange=e=>{characterId=e.target.value;characters();};
   host.querySelector('form').onsubmit=e=>{e.preventDefault();const f=new FormData(e.target);post('character',{revisionId:data.revisionId,InstanciaPersonajeId:characterId,PerfilId:f.get('PerfilId')||null,Velocidad:Number(f.get('Velocidad')),Radio:Number(f.get('Radio')),Autonomo:f.has('Autonomo')});};
  }
  function picker(){const a=assignment();assignmentId=a.Id;return select('assignment-picker','Actividad y mueble',data.assignments.map(a=>[a.Id,`${a.Mueble} · ${a.Nombre}`]),a.Id);}
  const kinds=[['ACTOR_CLIP','Animación del personaje'],['MOVE_LOCAL','Mover al destino'],['WAIT','Esperar'],['SET_STATE','Cambiar estado del mueble'],['OBJECT_CLIP','Animación del mueble']];
  function routines(){const a=assignment();steps=structuredClone(a.Steps||[]);body().innerHTML=`<section class="behavior-card">${picker()}<form id="behavior-routine"><div class="behavior-section-title"><h2>Pasos de la rutina</h2><button type="button" id="add-step">Agregar paso</button></div><div id="behavior-steps"></div>${save}</form></section>`;
   host.querySelector('[name=assignment-picker]').onchange=e=>{assignmentId=e.target.value;routines();};
   host.querySelector('#add-step').onclick=()=>{readSteps();steps.push({TipoAccion:'WAIT',Animacion:'',DuracionSegundos:1,Repetir:false,RolDestino:null,X:null,Y:null,Z:null,DesplazamientoVertical:0,Oculto:false,Abierto:null,LlevaTaza:null});drawSteps();};
   host.querySelector('form').onsubmit=e=>{e.preventDefault();readSteps();post('routine',{revisionId:data.revisionId,assignmentId:a.Id,versionId:a.VersionRutinaId,steps});};drawSteps();
  }
  function readSteps(){host.querySelectorAll('[data-step]').forEach(row=>{const s=steps[Number(row.dataset.step)];row.querySelectorAll('[name]').forEach(input=>{const k=input.name;s[k]=input.type==='checkbox'?input.checked:['Abierto','LlevaTaza'].includes(k)?input.value===''?null:input.value==='true':input.type==='number'?input.value===''?null:Number(input.value):input.value||(['RolDestino'].includes(k)?null:'');});});}
  function drawSteps(){const targets=(assignment().Targets||[]).map(t=>[t.RolDestino,t.RolDestino==='origen'?'Mueble de origen':t.RolDestino.replace('_',' ')]);const clips=[...new Set(data.characters.flatMap(c=>c.Clips||[]))];
   host.querySelector('#behavior-steps').innerHTML=steps.map((s,n)=>`<fieldset class="behavior-step" data-step="${n}"><legend>Paso ${n+1}</legend><div class="behavior-step-actions"><button type="button" data-up="${n}" aria-label="Mover paso ${n+1} arriba" ${n===0?'disabled':''}>↑</button><button type="button" data-down="${n}" aria-label="Mover paso ${n+1} abajo" ${n===steps.length-1?'disabled':''}>↓</button><button type="button" data-remove="${n}" aria-label="Eliminar paso ${n+1}">Eliminar</button></div><div class="behavior-fields">${select('TipoAccion','Acción',kinds,s.TipoAccion)}${number('DuracionSegundos','Duración (s)',s.DuracionSegundos,.001,3600,.001)}<label>Animación<input name="Animacion" list="behavior-clips" maxlength="100" value="${esc(s.Animacion)}"></label>${select('RolDestino','Destino',[['','Mantener destino'],...targets],s.RolDestino)}</div>${check('Repetir','Repetir animación durante el paso',s.Repetir)}<details class="behavior-details"><summary>Posición y estado</summary><div class="behavior-fields">${['X','Y','Z'].map(k=>`<label>${k}<input name="${k}" type="number" min="-100" max="100" step="any" value="${s[k]??''}"></label>`).join('')}${number('DesplazamientoVertical','Altura de la postura',s.DesplazamientoVertical,-5,5,.001)}${select('Abierto','Mueble abierto',[['','Mantener'],['true','Sí'],['false','No']],s.Abierto==null?'':String(s.Abierto))}${select('LlevaTaza','Llevar taza',[['','Mantener'],['true','Sí'],['false','No']],s.LlevaTaza==null?'':String(s.LlevaTaza))}</div>${check('Oculto','Ocultar durante el paso',s.Oculto)}</details></fieldset>`).join('')+`<datalist id="behavior-clips">${clips.map(c=>`<option value="${esc(c)}">`).join('')}</datalist>`;
   host.querySelectorAll('[data-up],[data-down],[data-remove]').forEach(b=>b.onclick=()=>{readSteps();if(b.dataset.remove!==undefined)steps.splice(Number(b.dataset.remove),1);else{const n=Number(b.dataset.up??b.dataset.down),to=n+(b.dataset.up!==undefined?-1:1);[steps[n],steps[to]]=[steps[to],steps[n]];}drawSteps();});
  }
  function interactions(){const a=assignment();body().innerHTML=`<section class="behavior-card behavior-narrow"><h2>Muebles y destinos</h2>${picker()}<form id="behavior-interaction">${check('enabled','Actividad habilitada',a.Habilitada)}<h3>Destinos de la actividad</h3>${(a.Targets||[]).map(t=>select('target:'+t.RolDestino,t.RolDestino==='origen'?'Mueble de origen':t.RolDestino==='dispositivo'?'Televisor o dispositivo':t.RolDestino.replace('_',' '),t.RolDestino==='origen'?data.instances.filter(i=>i.InstanciaId===a.InstanciaMuebleId).map(i=>[i.InstanciaId,i.Nombre]):data.instances.filter(i=>i.VersionRecursoId===data.instances.find(i=>i.InstanciaId===t.InstanciaMuebleId)?.VersionRecursoId).map(i=>[i.InstanciaId,i.Nombre]),t.InstanciaMuebleId)).join('')}<details class="behavior-details"><summary>Punto de acercamiento</summary><div class="behavior-fields">${['X','Y','Z'].map((k,n)=>number(k,k,a.Point[n],-100,100,.001)).join('')}${number('orientation','Orientación (grados)',a.Orientation,-360,360,.1)}</div></details>${save}</form></section>`;
   host.querySelector('[name=assignment-picker]').onchange=e=>{assignmentId=e.target.value;interactions();};host.querySelector('form').onsubmit=e=>{e.preventDefault();const f=new FormData(e.target);post('interaction',{revisionId:data.revisionId,assignmentId:a.Id,versionId:a.VersionRutinaId,enabled:f.has('enabled'),point:['X','Y','Z'].map(k=>Number(f.get(k))),orientation:Number(f.get('orientation')),targets:(a.Targets||[]).map(t=>({RolDestino:t.RolDestino,InstanciaMuebleId:f.get('target:'+t.RolDestino)}))});};
  }
  try{await load();}catch(e){if(current()){host.innerHTML='<div class="empty">No se pudo cargar el comportamiento.</div>';notice(e.message,true);}}
 };
})();
