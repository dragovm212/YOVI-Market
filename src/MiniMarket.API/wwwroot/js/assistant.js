(async()=>{
 const $=id=>document.getElementById(id),{escapeHtml:esc,money}=marketFormat;
 if(location.hash==='#setup'){location.replace('/settings.html#gemini');return}
 const session=await storeSession;
 if(!session||session.cashier)return;
 const policy=cloudPreference(session);
 let report,seq=0,filter='all',busy=false,last=null,history=[],manual=false;
 const ai=$('engine').querySelector('[value=gemini]');
 function choose(){
   const mode=policy.read();
   ai.disabled=!report?.enabled||mode==='local';
   if(!manual||ai.disabled)$('engine').value=ai.disabled?'local':'gemini';
   $('availability').textContent=!report?.enabled?'Configurar Gemini':mode==='local'?'Solo análisis local':'Gemini configurado';
   $('availability').dataset.ready=String(!ai.disabled);
   $('policyNote').textContent=$('engine').value==='local'?'Se analiza en esta PC.':
     mode==='always'?'Al preguntar se envía el resumen de la tienda a Google. Permiso guardado.':
       'Podrás revisar los datos antes de enviarlos a Google.';
 }
 function page(){
   const selected=['resumen','reposicion'].includes(location.hash.slice(1))?location.hash.slice(1):'consultas';
   for(const a of document.querySelectorAll('.aiTabs a')){
     const id=a.hash.slice(1);$(id).hidden=id!==selected;
     if(id===selected)a.setAttribute('aria-current','page');else a.removeAttribute('aria-current');
   }
   scrollTo(0,0);
 }
 addEventListener('hashchange',page);page();
 addEventListener('storage',()=>{manual=false;choose()});
 $('engine').onchange=()=>{manual=true;choose()};
 const normalize=s=>String(s||'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().trim();
 const labels={out:'Agotados',low:'Por reponer',ok:'Alcanza',unknown:'Sin proyección',slow:'Sin salida',expiry:'Revisar fechas'};
 const unit=p=>p.byWeight?' kg':' und';
 const flag=p=>p.expiresIn!==null&&p.expiresIn<=14&&p.stock>0;
 const slow=p=>p.history>=7&&!p.sold&&!p.soldToday&&p.stock>0;
 const allowed=(p,key)=>key==='all'||key==='buy'&&p.order>0||p.status===key||key==='slow'&&slow(p)||key==='expiry'&&flag(p);
 const desc=p=>p.status==='unknown'?'Sin proyección':p.status==='out'?'Agotado':p.status==='low'?'Stock bajo':'Alcanza';
 const dateNote=p=>flag(p)?(p.expiresIn<0?'Vencido':p.expiresIn===0?'Vence hoy':'Vence en '+p.expiresIn+' días'):'';
 const matches=(p,q)=>normalize([p.name,p.category,p.code,p.lastSupplier].join(' ')).includes(q);
 function table(){
   if(!report)return;
   const r=report;
   const next=[],expired=r.plans.filter(flag),missing=r.plans.filter(p=>p.status==='out'),buy=r.plans.filter(p=>p.order>0),held=r.plans.filter(p=>p.status==='ok');
   const priced=buy.filter(p=>p.purchaseCost>0);
   const total=priced.reduce((sum,p)=>sum+Math.round(p.order*p.purchaseCost*100+1e-7),0)/100;
   const unpriced=buy.length-priced.length;
   const current=r.days===Number($('lead').value)&&r.ticket===seq;
   $('orderSummary').textContent=!current?'Actualiza la lista para aplicar el plazo elegido.':!buy.length?'Sin cantidades sugeridas. Revisa los mínimos de productos agotados.':
     buy.length+(buy.length===1?' producto por pedir':' productos por pedir')+
     (priced.length?' · '+money(total)+(unpriced?' estimados (parcial)':' estimados'):'')+
     (unpriced?' · '+unpriced+' sin costo registrado':'');
   $('orderDownload').hidden=!current||!buy.length;
   $('orderDownload').href='/api/insights/order.xlsx?lead='+r.days;
   const names=list=>list.slice(0,3).map(p=>p.name).join(', ')+(list.length>3?' y '+(list.length-3)+' más':'');
   if(expired.length)next.push('Comprueba fechas y separa los lotes vencidos de '+names(expired)+'.');
   if(missing.length)next.push('Se agotó el stock de '+names(missing)+'.');
   if(buy.length)next.push('Pedido sugerido para una entrega en '+$('lead').value+' días · '+buy.slice(0,4).map(p=>p.name+' × '+p.order+unit(p)).join(', ')+(buy.length>4?' y '+(buy.length-4)+' más.':'.'));
   if(held.length)next.push('Ya cubren ese plazo y el mínimo · '+names(held)+'.');
   if(missing.some(p=>!p.order))next.push('Define el stock mínimo de los agotados sin historial para calcular cuánto pedir.');
   if(!next.length && r.plans.length)next.push('No hay pedidos sugeridos con los mínimos actuales. Para estimar la demanda se necesita historial de ventas.');
   $('todayAdvice').textContent=next.join('\n')||'Empieza registrando una factura o lista. Define un mínimo para recibir alertas incluso antes de tu primera venta.';
   $('checks').innerHTML=Object.entries({all:'Todos',buy:'Lista de compras',...labels}).map(([key,title])=>'<button data-state="'+key+'" aria-pressed="'+(filter===key)+'">'+title+'<b>'+r.plans.filter(p=>allowed(p,key)).length+'</b></button>').join('');

   const subset=r.plans.filter(p=>allowed(p,filter)&&matches(p,normalize($('lookup').value)));
   $('plans').innerHTML=subset.map(p=>'<tr><td><b>'+esc(p.name)+'</b><small>'+esc(desc(p)+(p.lastSupplier?' · '+p.lastSupplier:'')+(slow(p)?' · Sin salida':'')+(flag(p)?' · '+dateNote(p):''))+'</small></td><td>'+p.stock+unit(p)+'</td><td>'+p.minimumStock+'</td><td>'+p.soldToday+'</td><td>'+p.sold+'</td><td>'+(p.cover===null?'—':p.cover+' días')+'</td><td><b>'+(p.order||'—')+'</b></td></tr>').join('')||'<tr><td colspan="7">'+(r.plans.length?'No hay coincidencias con el filtro.':'Agrega productos desde Inventariar para ver el análisis.')+'</td></tr>';
 }

 $('checks').onclick=e=>{
   const b=e.target.closest('[data-state]');if(!b)return;
   filter=b.dataset.state;$('lookup').value='';table();
 };
 $('lookup').oninput=table;
 async function load(){
   if(!$('lead').reportValidity())return;
   const ticket=++seq, days=Number($('lead').value);
   $('orderDownload').hidden=true;
   $('orderSummary').textContent='Calculando…';
   try{
     const data=await storeApi('insights?lead='+days);
     if(ticket!==seq)return;
     report={...data,days,ticket};
     $('loadError').hidden=true;
     $('dayTotals').innerHTML=[
       ['Ventas de hoy',money(data.value)],['Ayer a esta hora',money(data.prior)],
       ['Productos activos',data.plans.length],['Productos por pedir',data.plans.filter(p=>p.order>0).length],
       ['Margen bruto · 28 días',data.margin===null?'Sin datos':data.margin+' %'],
       ['Hora pico · 28 días',data.peak===null?'Sin datos':data.peak+':00']
     ].map(([title,v])=>'<span>'+title+'<b>'+v+'</b></span>').join('');
     table();choose();
   }catch(e){if(ticket!==seq)return;$('orderSummary').textContent='No se pudo calcular la lista.';$('loadError').hidden=false;$('loadError').textContent='No se pudo actualizar la tienda. '+e.message}
   finally{if(ticket===seq)$('ask').disabled=busy||!report}
 }
 $('lead').oninput=()=>{++seq;$('orderDownload').hidden=true;$('orderSummary').textContent='Actualiza para aplicar el plazo elegido.'};
 $('update').onclick=$('refreshDay').onclick=$('lead').onchange=load;
 function localAnswer(question,f){
   const q=normalize(question), inv=f.inventarioActual, v=f.ventas;
   const period=f.desde===f.hasta?f.desde:f.desde+' a '+f.hasta;
   const amount=money;
   if(/\b(como|donde|ayuda)\b/.test(q)){
     if(/devol|devuel|reembol/.test(q))return 'En Ventas, busca el recibo y elige Devolver. Indica el producto, la cantidad y el motivo. Revisa el importe antes de confirmar. Para devolver toda la venta usa Anular. Se necesita un administrador.';
     if(/combo/.test(q))return 'En Productos → Combos elige dos o más productos, define las cantidades y el precio. En Vender busca el combo por su nombre. Cada producto usa su propio stock.';
     if(/paus|espera|f4/.test(q))return 'Pulsa F4 con productos para pausar. Con el carrito vacío pulsa F4 otra vez para elegir la venta. El stock solo se descuenta al cobrar.';
   }
   if(/redact|prepara|escrib|arma/.test(q)&&/pedido|proveedor/.test(q)){
     const orders=new Map();
     for(const p of report.plans.filter(p=>p.order>0)){
       const key=p.lastSupplier||'Proveedor por elegir';
       if(!orders.has(key))orders.set(key,[]);
       orders.get(key).push(p.order+unit(p)+' de '+p.name);
     }
     if(!orders.size)return 'Con los mínimos y las ventas actuales no hay cantidades sugeridas para pedir.';
     return Array.from(orders,([name,rows])=>name+'\nBuenos días. Quisiera pedir '+rows.join(', ')+'. ¿Me confirma los precios y la fecha de entrega? Gracias.').join('\n\n')+'\n\nBorrador para revisar. No se envió ningún mensaje.';
   }
   if(/proveedor|compras|cuanto compre/.test(q)){
     const suppliers=f.compras.proveedores.filter(p=>p.ingresos).sort((a,b)=>b.importe-a.importe);
     return 'Compras: '+amount(f.compras.total)+' en '+f.compras.ingresos+' ingresos.\nProveedores: '+
       (suppliers.slice(0,4).map(p=>p.proveedor+' · '+amount(p.importe)).join(', ')||'Sin compras para estas fechas.');
   }
   if(/gast|egreso/.test(q))return 'Gastos: '+amount(f.gastos.total)+' en '+f.gastos.cantidad+(f.gastos.cantidad===1?' registro':' registros')+'.\nPor categoría: '+
     (f.gastos.porCategoria.slice(0,5).map(g=>g.categoria+' · '+amount(g.importe)).join(', ')||'Sin movimientos.');
   if(/fiad|deuda|por cobrar|abono/.test(q))return 'Pendiente actual: '+amount(f.fiados.saldoActual)+' en '+f.fiados.pendientes+' ventas.\nCobrado en el periodo: '+amount(f.fiados.cobradoPeriodo);
   if(/margen|utilidad|gananc|cuanto gane|cuanto he ganado/.test(q))return 'Utilidad bruta: '+amount(v.utilidadBruta)+' tras descontar el costo de lo vendido.\nResultado estimado: '+amount(v.resultadoEstimado)+' después de gastos y mermas.';
   if(/yape|plin|tarjeta|efectivo/.test(q))return 'Pagos de ventas: Yape '+amount(v.yape)+', Plin '+amount(v.plin)+', efectivo '+amount(v.efectivo)+', tarjetas '+amount(v.tarjetas)+', otras billeteras '+amount(v.otrasBilleteras)+'.\nFiados: '+amount(v.fiado);
   if(/turno|caja/.test(q))return 'Turnos: '+f.cantidadTurnos+' en el periodo.\nVentas por caja: '+(v.porCaja.map(c=>c.caja+' · '+amount(c.ventas)).join(', ')||'Sin ventas.');
   if(/hora/.test(q)){
     const best=v.porHora.sort((a,b)=>b.operaciones-a.operaciones)[0];
     return 'Mayor actividad: '+(best?best.hora+':00, con '+best.operaciones+' ventas.':'Sin ventas en el periodo.');
   }
   if(/cuanto.*(?:reponer|pedir|necesito|comprar)|costo.*pedido/.test(q))return 'Costo del pedido: '+amount(inv.costoEstimadoPedido)+' estimados para '+inv.porReponer+' productos.'+(inv.sinCostoEnPedido?' Faltan costos de '+inv.sinCostoEnPedido+' productos.':'');
   const named=inv.detalle.filter(p=>q.includes(normalize(p.producto)));
   if(/venta|vendi|vendio|mas se vende/.test(q)&&!/no se vende/.test(q)){
     if(named.length)return named.slice(0,5).map(p=>p.producto+': '+p.vendidoPeriodo+' '+p.unidad+' vendidas.').join('\n');
     return 'Ventas: '+amount(v.importe)+' en '+v.operaciones+' ventas, del '+period+'.\nMayor importe: '+
       (v.masVendidosPorImporte.slice(0,4).map(p=>p.producto+' · '+amount(p.importe)).join(', ')||'No hay ventas.');
   }
   const all=report.plans;
   if(/categorias|surtido/.test(q))return 'Categorías: '+([...new Set(all.map(p=>p.category).filter(Boolean))].join(', ')||'Aún sin categorías')+'.';
   const terms=q.split(/[^a-z0-9]+/).filter(t=>t.length>2);
   const found=all.filter(p=>terms.some(t=>normalize(p.code)===t||normalize(p.name+' '+(p.category||'')).split(/[^a-z0-9]+/).includes(t)));
   const key=/venc|caduc/.test(q)?'expiry':/rotacion|no se vende|sin salida/.test(q)?'slow':/agotad/.test(q)?'out':/alcanza|suficiente/.test(q)?'ok':/falt|comprar|pedir|repon/.test(q)?'buy':null;
   const rows=found.length?found:key?all.filter(p=>key==='buy'?p.order>0||p.stock===0:allowed(p,key)):[];
   if(!found.length&&!key)return 'Consulta local: Puedo resumir ventas, pagos, ganancias, compras, gastos, fiados y existencias. Para una pregunta abierta, elige Gemini.';
   const detail=rows.slice(0,6).map(p=>p.name+': '+p.stock+unit(p)+' en stock, mínimo '+p.minimumStock+
     (p.order?' · Pedir '+p.order+unit(p):'')+(flag(p)?' · '+dateNote(p):'')+(p.history<7?' · Sin historial suficiente para proyectar.':''));
   return ['Inventario: '+rows.length+' coincidencias de '+all.length+' productos activos.',...detail,
     rows.length>6?'Detalle: Revisa la pestaña Reposición para consultar el resto.':''].join('\n');
 }
 function day(d){return d.getFullYear()+'-'+String(d.getMonth()+1).padStart(2,'0')+'-'+String(d.getDate()).padStart(2,'0')}
 function dates(){
   const mode=$('period').value;
   if(mode==='auto')return {};
   if(mode==='custom')return {from:$('from').value,to:$('to').value};
   const a=new Date(),b=new Date();
   if(mode==='yesterday'){a.setDate(a.getDate()-1);b.setDate(b.getDate()-1)}
   if(mode==='week')a.setDate(a.getDate()-6);
   if(mode==='month')a.setDate(1);
   return {from:day(a),to:day(b)};
 }
 $('period').onchange=()=>{
   const custom=$('period').value==='custom';
   $('range').hidden=!custom;
   for(const k of ['from','to']){$(k).disabled=!custom;$(k).required=custom;$(k).max=day(new Date())}
 };
 $('period').onchange();
 function inspect(f,send){
   const inv=f.inventarioActual;
   $('approveTitle').textContent=send?'Consultar con Gemini':'Datos de la consulta';
   $('explain').textContent=(send?'Se enviarán tu pregunta, el contexto de esta conversación y un resumen de la tienda. ':'')+
     f.desde+' a '+f.hasta+' · '+inv.productosActivos+' productos activos · '+f.ventas.operaciones+' ventas. '+
     'Incluye costos, importes, compras, proveedores, gastos, fiados y turnos.';
   $('dataDetails').open=!send;
   $('preview').textContent=JSON.stringify(f,null,2);
   $('warning').hidden=$('sendOnce').hidden=$('prefs').hidden=!send;
   $('cancelSend').textContent=send?'Cancelar':'Cerrar';
   const d=$('approval');d.returnValue='cancel';d.showModal();
   return new Promise(resolve=>d.addEventListener('close',()=>resolve(d.returnValue==='accept'),{once:true}));
 }
 $('sendOnce').onclick=()=>$('approval').close('accept');
 $('cancelSend').onclick=()=>$('approval').close('cancel');
 $('review').onclick=()=>{if(last)inspect(last,false)};
 $('ideas').onclick=e=>{if(e.target.tagName==='BUTTON'&&!busy){$('question').value=e.target.textContent;$('chat').requestSubmit()}};
 $('question').onkeydown=e=>{if(e.key==='Enter'&&!e.shiftKey&&!e.isComposing){e.preventDefault();$('chat').requestSubmit()}};
 function reset(){
   last=null;history=[];$('answerMeta').hidden=$('resetChat').hidden=$('thread').hidden=true;
   $('ideas').hidden=false;$('reply').replaceChildren();$('threadLog').replaceChildren();$('chatTitle').textContent='¿Qué quieres revisar?';
   $('question').placeholder='Ej. ¿Qué productos se están vendiendo más y cuánto debo pedir?';$('question').value='';$('question').focus();
 }
 $('resetChat').onclick=reset;
 function displayHistory(){
   const log=$('threadLog');log.replaceChildren();
   for(const item of history.slice(0,-1)){
     const q=document.createElement('b'),a=document.createElement('p');
     q.textContent=item.question;a.textContent=item.answer;log.append(q,a);
   }
   $('thread').hidden=history.length<2;$('thread').open=false;
 }
 function pending(value){
   busy=value;
   for(const key of ['ask','resetChat','engine','question','period','from','to','review'])$(key).disabled=value;
   if(!value)$('period').onchange();
   $('ask').textContent=value?'Consultando…':'Preguntar ↑';
 }
 $('chat').onsubmit=async e=>{
   e.preventDefault();
   const question=$('question').value.trim();
   if(!question||busy||!report)return;
   if(!$('lead').checkValidity()){location.hash='reposicion';$('lead').reportValidity();return}
   let cloud=$('engine').value==='gemini',source=cloud?'Gemini':'YOVI local';
   const mode=policy.read();
   if(cloud&&mode==='local'){choose();return}
   const selection=dates();
   pending(true);
   try{
     const data=await storeApi('insights/context',{query:question,lead:Number($('lead').value),...selection,
       history:cloud?history.filter(h=>h.cloud).slice(-3).map(h=>({question:h.question,answer:h.answer.slice(0,2000),from:h.from,to:h.to})):[]});
     const facts=JSON.parse(data.data);
     if(cloud&&mode==='ask'&&!(await inspect(facts,true)))return;
     if(cloud&&policy.read()!==mode)throw Error('Cambió el permiso. Revisa tus preferencias y vuelve a preguntar.');
     $('answerMeta').hidden=true;
     renderAdvice($('reply'),question,'Consultando…','waiting',source);
     let answer;
     if(cloud){
       try{
         const reply=await storeApi('insights/chat',{snapshot:data.snapshot,consent:true},AbortSignal.timeout(35000));
         if(!reply.advice)throw Error('Gemini no dio una respuesta.');
         answer=reply.advice;
       }catch(err){
         if(policy.read()!==mode)throw err;
         await load();
         if(!report)throw err;
         const notice=err.name==='TimeoutError'||err instanceof TypeError?'No se pudo conectar con Gemini.':err.message;
         answer=notice+' Se usó el análisis local de YOVI.\n\n'+localAnswer(question,facts);
         source='YOVI local';cloud=false;
       }
     }else{
       await load();
       answer=localAnswer(question,facts);
     }
     last=facts;
     history.push({question,answer,cloud,from:facts.desde,to:facts.hasta});history=history.slice(-4);
     displayHistory();
     renderAdvice($('reply'),question,answer,'ready',source);
     $('chatTitle').textContent=cloud?'Continúa la consulta':'Consulta local';
     $('question').placeholder=cloud?'Pregunta algo más sobre la respuesta…':'Haz otra pregunta sobre tu tienda…';
     $('question').value='';$('ideas').hidden=true;
     $('scope').textContent=facts.desde+' a '+facts.hasta+' · '+facts.inventarioActual.productosActivos+' productos activos'+
       (facts.inventarioActual.seleccionParcial?' · Detalle parcial de '+facts.inventarioActual.filasIncluidas:'');
     $('answerMeta').hidden=$('resetChat').hidden=false;
     $('answerMeta').scrollIntoView({block:'nearest'});
   }catch(err){
     $('answerMeta').hidden=true;
     renderAdvice($('reply'),question,err.message,'error',source);
   }finally{pending(false);choose()}
 };
 await load();
})();
