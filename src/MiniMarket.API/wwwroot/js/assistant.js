(async()=>{
 const $=id=>document.getElementById(id),{escapeHtml:esc,money}=marketFormat;
 const session=await storeSession;
 if(!session || session.cashier)return;
 const setting='summary.'+session.name;
 $('onEntry').checked=marketPreferences.get(setting,'0')==='1';
 $('onEntry').onchange=()=>marketPreferences.set(setting,$('onEntry').checked?'1':'0');
 let report,seq=0,filter='all',sent=null,last='',pending=false;
 const normalize=s=>String(s||'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().trim();
 const labels={out:'Agotados',low:'Por reponer',ok:'Alcanza',unknown:'Sin proyección',slow:'Sin salida',expiry:'Revisar fechas'};
 const unit=p=>p.byWeight?' kg':' und.';
 const flag=p=>p.expiresIn!==null&&p.expiresIn<=14&&p.stock>0;
 const slow=p=>p.history>=7&&!p.sold&&!p.soldToday&&p.stock>0;
 const allowed=(p,key)=>key==='all'||p.status===key||key==='slow'&&slow(p)||key==='expiry'&&flag(p);
 const desc=p=>p.status==='unknown'?'Sin proyección':p.status==='out'?'Agotado':p.status==='low'?'Stock bajo':'Alcanza';
 const dateNote=p=>flag(p)?(p.expiresIn<0?'Vencido':p.expiresIn===0?'Vence hoy':'Vence en '+p.expiresIn+' días'):'';
 const matches=(p,q)=>normalize([p.name,p.category,p.code].join(' ')).includes(q);
 function table(){
   if(!report)return;
   const r=report;
   const next=[],expired=r.plans.filter(flag),missing=r.plans.filter(p=>p.status==='out'),buy=r.plans.filter(p=>p.order>0),held=r.plans.filter(p=>p.status==='ok');
   const names=list=>list.slice(0,3).map(p=>p.name).join(', ')+(list.length>3?' y '+(list.length-3)+' más':'');
   if(expired.length)next.push('Comprueba fechas y separa los lotes vencidos de '+names(expired)+'.');
   if(missing.length)next.push('Se agotó el stock de '+names(missing)+'.');
   if(buy.length)next.push('Pedido sugerido para una entrega en '+$('lead').value+' días · '+buy.slice(0,4).map(p=>p.name+' × '+p.order+unit(p)).join(', ')+(buy.length>4?' y '+(buy.length-4)+' más.':'.'));
   if(held.length)next.push('Ya cubren ese plazo y el mínimo · '+names(held)+'.');
   if(missing.some(p=>!p.order))next.push('Define el stock mínimo de los agotados sin historial para calcular cuánto pedir.');
   if(!next.length && r.plans.length)next.push('No hay pedidos sugeridos con los mínimos actuales. Para estimar la demanda se necesita historial de ventas.');
   $('todayAdvice').textContent=next.join('\n')||'Empieza registrando una factura o lista. Define un mínimo para recibir alertas incluso antes de tu primera venta.';
   $('checks').innerHTML=Object.entries(labels).map(([key,title])=>'<button class="paper" data-state="'+key+'" aria-pressed="'+(filter===key)+'"><b>'+r.plans.filter(p=>allowed(p,key)).length+'</b>'+title+'</button>').join('');
   $('title').textContent=labels[filter]||'Reposición sugerida';
   const subset=r.plans.filter(p=>allowed(p,filter)&&matches(p,normalize($('lookup').value)));
   $('plans').innerHTML=subset.map(p=>'<tr><td><b>'+esc(p.name)+'</b><small>'+esc(desc(p)+(slow(p)?' · Sin salida':'')+(flag(p)?' · '+dateNote(p):''))+'</small></td><td>'+p.stock+unit(p)+'</td><td>'+p.minimumStock+'</td><td>'+p.sold+'</td><td>'+(p.cover===null?'—':p.cover+' días')+'</td><td><b>'+(p.order||'—')+'</b></td></tr>').join('')||'<tr><td colspan="6">'+(r.plans.length?'No hay coincidencias con el filtro.':'Agrega productos desde Inventariar para ver el análisis.')+'</td></tr>';
 }
 $('checks').onclick=e=>{
   const b=e.target.closest('[data-state]');if(!b)return;
   filter=filter===b.dataset.state?'all':b.dataset.state;
   $('lookup').value='';table();interpret();
 };
 function interpret(){
   if(!report)return;
   const r=report,all=r.plans;
   let q=$('question').value.trim()||'¿Qué debo revisar hoy en el minimarket?';
   const query=normalize(q),lead=Number($('lead').value);
   const sales='Hoy '+money(r.value)+'. Ayer a la misma hora '+money(r.prior)+'. '+(r.prior?'Variación '+((r.value/r.prior-1)*100).toFixed(1)+' %.':'Falta una base para comparar.');
   const hours=r.peak===null?'Aún no hay días completos con ventas.':'Mayor número de ventas entre las '+r.peak+':00 y las '+(r.peak+1)+':00.';
   const margin=r.margin===null?'Sin datos para el margen.':'Margen bruto estimado de '+r.margin+' % antes de gastos.';
   $('summary').textContent=sales+' '+hours+' '+margin;
   const find=query.split(/[^a-z0-9]+/).filter(t=>t.length>=3&&!['que','con','los','las','tengo','hay','cuanto','para','del','una','tiene','por','mis','como','puedo','cual','debo','vender','comprar','productos','falta','producto','stock','estan','esta'].includes(t));
   let named=all.filter(p=>find.some(t=>t===normalize(p.code)||normalize(p.name+' '+(p.category||'')).split(/[^a-z0-9]+/).includes(t)));
   if(named.length){
     const score=p=>find.filter(t=>matches(p,t)).length;
     const max=Math.max(...named.map(score));named=named.filter(p=>score(p)===max);
   }
   const topic=/venc|caduc|expir/.test(query)?'expiry':/no se vende|no se muev|lento|rotacion|sin salida|promo|sobr/.test(query)?'slow':
     /no falta|alcanza|suficiente|no compr/.test(query)?'ok':/agotad/.test(query)?'out':/falt|compr|pedir|repon|priori/.test(query)?'buy':
     /margen|utilidad|gananc/.test(query)?'margin':/hora|turno/.test(query)?'hour':/venta|vendi/.test(query)?'sales':'all';
   const term=normalize($('lookup').value);
   let rows=named.length?named:all.filter(p=>term?matches(p,term):topic==='buy'?['low','out'].includes(p.status):labels[topic]?allowed(p,topic):allowed(p,filter));
   const totals=Object.entries(labels).map(([k,v])=>v+' '+all.filter(p=>allowed(p,k)).length).join(' · ');
   function reason(p){
     const u=unit(p);
     let line=p.name+' · '+p.stock+u+' en stock, mínimo '+p.minimumStock+u+'. ';
     if(flag(p))line+=dateNote(p)+'. '+(p.expiresIn<0?'Separa el lote y revisa las existencias. ':'Revisa el lote antes de comprar. ');
     if(p.soldToday)line+='Hoy vendiste '+p.soldToday+u+'. ';
     if(!p.stock)line+='Agotado. ';
     if(p.cover!==null)line+='Vendiste '+p.sold+u+' en el periodo. Cobertura estimada de '+p.cover+' días. ';
     if(p.order>0)line+='Pedido sugerido de '+p.order+u+' para cubrir el mínimo'+(p.cover!==null?' y la entrega. ':'. ');
     else if(p.status==='ok')line+='Alcanza para la entrega en '+lead+' días y el mínimo.';
     else if(p.status==='low')line+='Está en el mínimo. Revisa la demanda.';
     else if(!p.stock)line+='Define un mínimo para calcular el pedido.';
     if(p.status==='unknown')line+='Está por encima del mínimo. ';
     if(slow(p))line+='Sin ventas en días completos. Revisa rotación y fecha antes de pedir.';
     else if(p.history<7)line+='Falta historial para proyectar el consumo.';
     return line;
   }
   let answer=rows.slice(0,5).map(reason).join('\n\n');
   if(!all.length)answer='Todavía no hay productos activos. Empieza por Inventariar y registra una factura o lista.';
   else if(!rows.length)answer=topic==='ok'?'Ningún producto tiene una cobertura suficiente confirmada. Revisa los mínimos y el historial.':'No hay coincidencias para esa consulta. Prueba con el nombre, el código o la categoría.';
   else if(rows.length>5)answer+='\n\nSe muestran 5 de '+rows.length+' productos. Filtra la tabla para ver el detalle.';
   if(!named.length&&!term)answer=({margin,hour:hours,sales})[topic]||answer;
   if(topic==='all'&&all.length&&!named.length&&!term)answer=totals+'\n\n'+answer;
   $('answer').textContent=answer;
   const categories=[...new Set(all.map(p=>p.category).filter(Boolean))];
   if(/categorias|surtido|producto.*no tengo/.test(query)){
     $('answer').textContent='Categorías registradas · '+(categories.join(', ')||'Aún sin categorías')+'. Para detectar necesidades fuera de tu catálogo, contrasta las sugerencias con los pedidos de tus clientes.';
   }
   const facts=['Plazo de entrega '+lead+' días. Historial de la tienda '+r.observed+' días completos. '+totals+'.',
    'Tendencia de ventas '+JSON.parse(r.preview).tendencia+'. '+hours+' Margen '+JSON.parse(r.preview).margen+'.',
    'Categorías registradas: '+(categories.slice(0,40).join(', ')||'sin clasificación')+'. No se conoce la demanda de artículos ausentes del catálogo.',
    'Selección de '+Math.min(35,rows.length)+' de '+rows.length+' productos. Las alertas de fechas y rotación pueden coincidir.',
    ...rows.slice(0,35).map(p=>[p.name,desc(p),'stock '+p.stock+unit(p),'mínimo '+p.minimumStock,'vendido en días completos '+p.sold,'hoy '+p.soldToday,'historial '+p.history+' días','cobertura '+(p.cover??'desconocida'),'pedido '+p.order,dateNote(p)].join(' | '))];
   if($('follow').checked&&last)facts.push('Respuesta previa: '+last.slice(0,1800));
   sent={query:q,data:facts.join('\n')};
   $('preview').textContent=q+'\n\n'+sent.data;
   $('allow').checked=false;$('ask').disabled=true;
 }
 async function load(consult=false){
   const ticket=++seq;
   if(!$('lead').reportValidity())return;
   try{
     const data=await storeApi('insights?lead='+Number($('lead').value));
     if(ticket!==seq)return;
     report=data;
     $('basis').textContent='Pedidos según el mínimo y la demanda durante la entrega. Se consideran hasta 28 días completos. Sin siete días de historial por producto solo se usa el mínimo. Las fechas incluyen vencidos y próximos 14 días.';
     table();
     $('availability').textContent=report.enabled?'Clave configurada.':'Configura Gemini arriba para hacer consultas abiertas.';
     $('allow').disabled=!report.enabled;interpret();
     if(consult){$('reply').textContent='';$('gemini').open=report.enabled}
   }catch(e){sent=null;$('todayAdvice').textContent='Datos sin actualizar. Vuelve a intentarlo.';$('ask').disabled=true;$('summary').textContent='No se pudo actualizar el resumen. '+e.message}
 }
 $('chat').onsubmit=e=>{e.preventDefault();load(true)};
 $('ideas').onclick=e=>{if(e.target.tagName==='BUTTON'){$('question').value=e.target.textContent;load(true)}};
 $('question').oninput=()=>{sent=null;$('ask').disabled=true;$('allow').checked=false;$('preview').textContent='Pulsa Analizar en YOVI para actualizar la consulta.'};
 $('follow').onchange=interpret;
 $('allow').onchange=()=>{$('ask').disabled=pending||!sent||!report?.enabled||!$('allow').checked};
 $('ask').onclick=async()=>{
   if(!sent||!$('allow').checked||pending)return;
   pending=true;$('ask').disabled=true;renderAdvice($('reply'),sent.query,'Consultando a Gemini…','waiting');
   $('reply').scrollIntoView({block:'nearest'});
   const data={...sent,consent:true};
   $('allow').checked=false;
   try{
     const response=await storeApi('insights/chat',data);
     last=response.advice||'No se recibió respuesta.';
     renderAdvice($('reply'),data.query,last);
     $('followBox').hidden=false;$('follow').checked=false;
     $('reply').scrollIntoView({block:'start'});
   }catch(e){renderAdvice($('reply'),data.query,e.message,'error')}
   finally{pending=false}
 };
 async function state(){
   const status=await storeApi('gemini');
   $('apiStatus').textContent=status.enabled?'· Clave configurada':'· Sin clave';
   $('saveKey').hidden=!status.canStore;
   $('removeKey').hidden=!status.saved;
   $('testKey').disabled=!status.enabled;
   $('setup').open=location.hash==='#setup';
   if(location.hash==='#setup')$('setup').scrollIntoView({block:'start'});
   if(!status.canStore)$('keyMessage').textContent='Para guardar una clave abre la aplicación de Windows en la PC principal.';
 }
 async function changeKey(remove){
   if(remove&&!confirm('¿Quitar la clave guardada en Windows?'))return;
   const key=$('apiSecret').value.trim();$('apiSecret').value='';
   try{
     await storeApi('gemini/key',{remove,key:remove?null:key});
     await state();$('setup').open=true;
     $('keyMessage').textContent=remove?'Se quitó la clave guardada.':'Clave guardada. Pulsa Probar conexión.';
     await load();
   }catch(e){$('keyMessage').textContent=e.message}
 }
 $('saveKey').onsubmit=e=>{e.preventDefault();changeKey(false)};
 $('removeKey').onclick=()=>changeKey(true);
 $('testKey').onclick=async()=>{
   $('testKey').disabled=true;$('keyMessage').textContent='Comprobando conexión con Google…';
   try{$('keyMessage').textContent=(await storeApi('gemini/test',{})).message}
   catch(e){$('keyMessage').textContent=e.message}
   finally{$('testKey').disabled=false}
 };
 $('update').onclick=$('lead').onchange=()=>load();
 $('lookup').oninput=()=>{table();interpret()};
 $('showAll').onclick=()=>{filter='all';$('lookup').value='';table();interpret()};
 state().catch(e=>$('keyMessage').textContent=e.message);load();
})();