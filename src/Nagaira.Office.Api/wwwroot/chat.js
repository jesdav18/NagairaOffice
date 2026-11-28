"use strict";
window.openAgentChat = async function ({host,officeId,agents,selectedAgent,request,notice,onAgent,configure,models,isCurrent,conversationOnly=false}) {
    const escape = value => String(value ?? "").replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
    const agent = agents.find(a=>a.id===selectedAgent) || agents[0];
    if(!agent){host.innerHTML='<div class="card">Crea un agente para abrir su chat.</div>';return;}
    onAgent(agent.id);
    const root=document.createElement('div');root.className='agent-chat';host.replaceChildren(root);
    const current=()=>isCurrent()&&root.isConnected;
    const base=`/api/chat/${officeId}/${agent.id}`;
    const key=`nagaira.chat.${officeId}.${agent.id}`;
    let conversation=null,turns=[],busy=false,pendingId=null;
    root.innerHTML=`<div class="chat-toolbar"><label>Agente<select id="chat-agent">${agents.map(a=>`<option value="${a.id}" ${a.id===agent.id?'selected':''}>${escape(a.nombre)}</option>`).join('')}</select></label><button class="secondary" id="chat-configure">Instrucciones</button><button id="chat-new">Nueva conversación</button></div>
      <div class="chat-layout"><aside class="card chat-sidebar"><h2>Conversaciones</h2><div id="chat-list"></div><details><summary>Memoria de este agente</summary><textarea id="chat-memory" rows="6" maxlength="6000" aria-label="Memoria guardada para este agente"></textarea><button class="secondary" id="chat-memory-save">Guardar memoria</button></details><details><summary>Contexto resumido</summary><pre id="chat-summary"></pre></details></aside>
      <section class="card chat-thread"><h2 id="chat-title">Nueva conversación</h2><div id="chat-messages" role="log" aria-live="polite"></div><form id="chat-form"><label for="chat-text">Tu mensaje para ${escape(agent.nombre)}</label><textarea id="chat-text" required maxlength="12000" rows="3" placeholder="Escribe tu solicitud…"></textarea><div class="chat-send"><span id="chat-status" role="status"></span><button type="submit">Enviar</button></div></form></section></div>`;
    const el=id=>root.querySelector('#'+id);
    if(conversationOnly){root.classList.add('conversation-only');el('chat-agent').closest('label').hidden=true;el('chat-configure').hidden=true;root.querySelectorAll('.chat-sidebar details').forEach(e=>e.hidden=true);}
    el('chat-agent').onchange=e=>{onAgent(e.target.value);window.openAgentChat({host,officeId,agents,selectedAgent:e.target.value,request,notice,onAgent,configure,models,isCurrent});};
    el('chat-configure').onclick=configure;
    function setBusy(value){busy=value;root.querySelectorAll('button,select,textarea').forEach(e=>e.disabled=value);el('chat-status').textContent=value?'Escribiendo…':'';}
    function draw(){
        el('chat-title').textContent=conversation?.titulo||'Nueva conversación';
        el('chat-summary').textContent=conversation?.resumen||'Todavía no hay un resumen.';
        el('chat-messages').innerHTML=turns.map(t=>`<article class="chat-message chat-user"><strong>Tú</strong><p>${escape(t.solicitud)}</p></article>${t.respuesta?`<article class="chat-message"><strong>${escape(agent.nombre)}</strong><p>${escape(t.respuesta)}</p>${t.estado!=='COMPLETADA'?'<small>Respuesta incompleta</small>':''}</article>`:''}${t.id===pendingId && t.estado==='EN_CURSO'?`<article class="chat-message chat-pending"><strong>${escape(agent.nombre)}</strong><p>Escribiendo&hellip;</p></article>`:t.estado!=='COMPLETADA'?`<div class="chat-error" role="status">${escape(t.error||'No se confirmó la respuesta. Actualiza antes de reintentar.')}<div><button class="secondary" data-retry="${t.id}">Reintentar</button><button class="secondary" data-models>Revisar modelos</button></div></div>`:''}`).join('');
        root.querySelectorAll('[data-retry]').forEach(b=>b.onclick=async()=>{
            const turn=turns.find(t=>t.id===b.dataset.retry);
            if(turn.estado==='INCIERTA'||turn.estado==='EN_CURSO'){
                const answer=await Swal.fire({icon:'warning',titleText:'¿Reintentar esta solicitud?',text:'El proveedor pudo procesar el intento anterior. Repetirlo puede generar otro consumo.',showCancelButton:true,confirmButtonText:'Reintentar',cancelButtonText:'Cancelar',heightAuto:false});
                if(!answer.isConfirmed)return;
            }
            await send(turn.id,turn.solicitud,true);
        });
        root.querySelectorAll('[data-models]').forEach(b=>{b.hidden=conversationOnly;b.onclick=models;});
        el('chat-messages').scrollTop=el('chat-messages').scrollHeight;
    }
    async function list(){
        const data=await request(base);if(!current())return;
        el('chat-memory').value=data.memory;
        el('chat-list').innerHTML=data.conversations.map(c=>`<button class="secondary" data-conversation="${c.id}">${escape(c.titulo)}</button>`).join('')||'<span>Sin conversaciones</span>';
        root.querySelectorAll('[data-conversation]').forEach(b=>b.onclick=()=>load(b.dataset.conversation).catch(e=>notice(e.message,true)));
        return data;
    }
    async function load(id){
        const data=await request(`${base}/${id}`);if(!current())return;
        conversation=data.conversation;turns=data.turns;sessionStorage.setItem(key,id);draw();
    }
    el('chat-new').onclick=()=>{conversation=null;turns=[];sessionStorage.removeItem(key);el('chat-text').value='';draw();el('chat-text').focus();};
    el('chat-memory-save').onclick=async()=>{
        try{await request(base+'/memoria','PUT',{texto:el('chat-memory').value});notice('Memoria guardada para este agente.');}catch(e){notice(e.message,true);}
    };
    async function send(id,text,retry=false){
        if(busy)return;setBusy(true);
        try{
            if(!conversation){
                const newId=crypto.randomUUID();
                conversation=await request(base,'POST',{id:newId,titulo:text.slice(0,80)});
                sessionStorage.setItem(key,conversation.id);
            }
            // Stable ID is retained after transport errors: retries never create a second user message.
            const pending={id,solicitud:text,estado:'EN_CURSO',respuesta:null};
            pendingId=id;
            if(!turns.some(t=>t.id===id))turns.push(pending);
            else turns=turns.map(t=>t.id===id?pending:t);
            if(current())el('chat-text').value='';
            if(current()){draw();setBusy(true);}
            const response=await request(`${base}/${conversation.id}/mensajes`,'POST',{id,texto:text,reintentar:retry});
            if(current()){turns=turns.map(t=>t.id===id?response:t);el('chat-text').value='';await load(conversation.id);await list();}
        }catch(e){if(current()){notice(e.message,true);try{if(conversation)await load(conversation.id);}catch{} }}
        finally{pendingId=null;if(current()){draw();setBusy(false);}}
    }
    el('chat-form').onsubmit=async e=>{e.preventDefault();if(turns.length&&turns.at(-1).estado!=='COMPLETADA'){notice('Reintenta el último mensaje o abre una nueva conversación.',true);return;}const text=el('chat-text').value.trim();if(text)await send(crypto.randomUUID(),text);};
    try{const data=await list();if(!current())return;const saved=sessionStorage.getItem(key);const previous=data.conversations.find(c=>c.id===saved)||data.conversations[0];if(previous)await load(previous.id);else draw();}catch(e){if(current())notice(e.message,true);}
};
