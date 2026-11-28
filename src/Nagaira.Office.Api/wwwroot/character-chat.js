"use strict";
(async () => {
    const params = new URLSearchParams(location.search);
    const officeId = params.get('office'), agentId = params.get('agent');
    const host = document.querySelector('#conversation-content');
    const notice = (text,error=false) => Swal.fire({icon:error?'error':'success',titleText:error?'No se pudo completar':'Listo',text,confirmButtonText:'Aceptar',confirmButtonColor:'#087f70',heightAuto:false});
    async function request(url,method='GET',body) {
        const response=await fetch(url,{method,cache:'no-store',headers:body===undefined?{}:{'Content-Type':'application/json','X-Nagaira-Request':'1'},body:body===undefined?undefined:JSON.stringify(body)});
        if(response.status===204)return null;
        const data=await response.json().catch(()=>null);
        if(!response.ok)throw new Error(data?.detail||data?.title||(response.status===401?'Inicia sesión para conversar.':'No se pudo abrir la conversación.'));
        return data;
    }
    if(!officeId||!agentId){host.textContent='Selecciona un personaje para abrir su conversación.';return;}
    await window.openAgentChat({host,officeId,agents:[{id:agentId,nombre:params.get('name')||'Agente'}],selectedAgent:agentId,request,notice,onAgent:()=>{},configure:()=>{},models:()=>{},isCurrent:()=>true,conversationOnly:true});
})();
