"use strict";
(async()=>{
 const host=document.querySelector('#content'),select=document.querySelector('#work-office');let revision=0;
 const notice=(text,error=false)=>Swal.fire({text,icon:error?'error':'success',confirmButtonText:'Aceptar',heightAuto:false});
 async function request(url,method='GET',body){const r=await fetch(url,{method,cache:'no-store',headers:body===undefined?{}:{'Content-Type':'application/json','X-Nagaira-Request':'1'},body:body===undefined?undefined:JSON.stringify(body)});if(r.status===204)return null;const data=await r.json().catch(()=>null);if(!r.ok)throw new Error(data?.detail||data?.title||(r.status===401?'Inicia sesion para ver tus solicitudes.':'No se pudo completar la operacion.'));return data;}
 function render(){const current=++revision;window.closeOrchestration();window.openOrchestration({host,officeId:select.value,request,notice,mode:'work',isCurrent:()=>revision===current});}
 try{const config=await request('/api/oficina-ui/configuracion');const offices=await request('/'+config.oficinas.replace(/^\//,''));for(const office of offices)select.add(new Option(office.nombre,office.id));const preferred=new URLSearchParams(location.search).get('office')||localStorage.getItem('nagaira.office');if(offices.some(o=>o.id===preferred))select.value=preferred;if(!offices.length){host.textContent='No hay oficinas disponibles.';return;}select.onchange=render;document.querySelector('#work-refresh').onclick=render;render();}catch(error){host.textContent=error.message;}
 window.addEventListener('pagehide',()=>{revision++;window.closeOrchestration();});
})();