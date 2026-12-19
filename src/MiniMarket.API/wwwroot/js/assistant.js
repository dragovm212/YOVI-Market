(async()=>{
 const $=id=>document.getElementById(id),{escapeHtml:esc,money}=marketFormat;
 const session=await storeSession;
 if(!session || session.cashier)return;
 const setting='summary.'+session.name;
 $('onEntry').checked=marketPreferences.get(setting,'0')==='1';
 $('onEntry').onchange=()=>marketPreferences.set(setting,$('onEntry').checked?'1':'0');
 let report,topic='ventas',seq=0;
 function interpret(){
   if(!report)return;
   const r=report,query=$('question').value.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase();
   topic=/promo|lento|rotacion|oferta/.test(query)?'promociones':/stock|repon|compr|pedi|agot|falt|inventario/.test(query)?'stock':/gan|utilidad|margen|cost/.test(query)?'margen':/hora|turno|horario/.test(query)?'horas':'ventas';
   const few=r.observed<7;
   const slow=r.plans.filter(p=>!p.sold&&p.stock>0);
   const low=r.plans.filter(p=>p.order>0);
   const sales='Hoy '+money(r.value)+'. Ayer a la misma hora '+money(r.prior)+'. '+(r.prior?'Variación '+((r.value/r.prior-1)*100).toFixed(1)+' %.':'Falta una base para comparar.');
   const hours=r.peak===null?'Aún no hay días completos con ventas.':'Mayor número de ventas entre las '+r.peak+':00 y las '+(r.peak+1)+':00. Revisa la cobertura del turno.';
   const margin=r.margin===null?'Sin datos para el margen.':'Margen bruto estimado de '+r.margin+' % antes de gastos. Revisa los costos registrados antes de decidir descuentos.';
   const advice={ventas:sales,horas:hours,margen:margin,
     stock:low.length?'Prioriza '+low.slice(0,5).map(p=>p.name+' ('+p.order+(p.byWeight?' kg':' und.')+')').join(', ')+'.':'El inventario cubre el mínimo previsto.',
     promociones:few?'Reúne al menos siete días de historial para evaluar la rotación.':slow.length?'Sin ventas en el periodo: '+slow.slice(0,6).map(p=>p.name).join(', ')+'. Comprueba cuándo ingresaron y evalúa un combo sin bajar del costo.':'Todos los productos disponibles tuvieron ventas en el periodo.'};
   $('summary').textContent=sales+'\n'+hours+' '+margin;
   $('answer').textContent=advice[topic];
   $('preview').textContent='Tema: '+topic+'\n'+JSON.stringify(JSON.parse(r.preview),null,2);
   $('allow').checked=false;$('ask').disabled=true;$('reply').textContent='';
 }
 async function load(){
   const ticket=++seq;
   if(!$('lead').reportValidity())return;
   try{
     const data=await storeApi('insights?lead='+Number($('lead').value));
     if(ticket!==seq)return;
     report=data;
     $('basis').textContent=report.observed<7?'Historial menor a siete días. Se recomienda solo lo necesario para recuperar el stock mínimo.':'Promedio diario de los últimos '+report.observed+' días completos. Se suma la demanda durante la entrega al mínimo y se descuenta el stock actual. Verifica productos nuevos y faltantes previos.';
     $('plans').innerHTML=report.plans.map(p=>'<tr><td>'+esc(p.name)+(p.byWeight?' (kg)':'')+'</td><td>'+p.stock+'</td><td>'+p.sold+'</td><td>'+(p.cover===null?'—':p.cover+' días')+'</td><td><b>'+p.order+'</b></td></tr>').join('')||'<tr><td colspan="5">Aún no hay productos.</td></tr>';
     $('availability').textContent=report.enabled?'Gemini está configurado.':'Desactivado. Para activarlo, configura YOVI_GEMINI_API_KEY en el entorno del usuario de Windows de la PC principal y vuelve a abrir YOVI.';
     $('allow').disabled=!report.enabled;interpret();
   }catch(e){$('summary').textContent='No se pudo actualizar el resumen. '+e.message}
 }
 $('chat').onsubmit=e=>{e.preventDefault();interpret()};
 $('allow').onchange=()=>{$('ask').disabled=!report.enabled||!$('allow').checked};
 $('ask').onclick=async()=>{
   $('ask').disabled=true;$('reply').textContent='Consultando…';
   const data={topic,preview:report.preview,consent:$('allow').checked};
   $('allow').checked=false;
   try{$('reply').textContent=(await storeApi('insights/ask',data)).advice||'No se recibió respuesta.'}
   catch(e){$('reply').textContent=e.message}
 };
 $('update').onclick=$('lead').onchange=load;load();
})();