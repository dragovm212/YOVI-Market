(async()=>{
 const $=id=>document.getElementById(id), {money,escapeHtml:esc}=marketFormat;
 const session=await storeSession;
 if(!session)return;
 const dateText=new Intl.DateTimeFormat('es-PE',{dateStyle:'short',timeStyle:'short',timeZone:window.marketTimeZone});
 const methodName={1:'Efectivo',2:'Tarjeta',3:'Billetera',4:'Mixto',5:'Fiado'};
 let page=1,revision=0,timer,serverDate=null;
 const code=id=>'V-'+String(id).padStart(6,'0');
 const dateStr=d=>[d.getFullYear(),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')].join('-');
 function days(){
   const now=serverDate?new Date(serverDate+'T12:00:00'):new Date();
   const first=new Date(now);
   switch($('range').value){
     case 'custom':return [$('from').value,$('to').value];
     case 'week':first.setDate(first.getDate()-6);break;
     case 'yesterday':first.setDate(first.getDate()-1);return [dateStr(first),dateStr(first)];
     case 'month':first.setDate(1);break;
     default:return [null,null];
   }
   return [dateStr(first),dateStr(now)];
 }
 function setupRange(){
   const custom=$('range').value==='custom';
   document.querySelectorAll('.customDate').forEach(el=>el.hidden=!custom);
   for(const k of ['from','to']){
     $(k).required=custom;$(k).disabled=!custom;
     if(custom&&!$(k).value)$(k).value=serverDate||dateStr(new Date());
   }
 }
 function row(s){
   const station=s.number.split('-').length>=3?s.number.split('-')[1]:'Local';
   const method=s.paymentMethod===3?s.walletKind||'Yape / Plin':methodName[s.paymentMethod]+(s.walletKind?' · '+s.walletKind:'');
   const receipt='<b>'+code(s.id)+'</b>'+(s.cancelled?'<span class="cancelled">Anulada</span>':'');
   const partial=session.cashier||s.cancelled&&!s.refunded?'':'<button class="small" data-return="'+s.id+'">'+(s.cancelled?'Ver devoluciones':'Devolver')+'</button>';
   const cancel=s.cancelled||session.cashier?'':' <button class="small danger" data-cancel-sale="'+s.id+'" data-refund="'+Number(s.cash||0)+'" data-station="'+esc(station)+'">Anular</button>';
   const more=s.quantity>1?' y '+(s.quantity-1)+' más':'';
   return '<tr><td>'+receipt+(s.refunded?'<div class="sub refunded">Con devolución</div>':'')+'<div class="sub">Caja '+esc(station)+'</div></td><td>'+dateText.format(new Date(s.createdAtUtc))+
     '<div class="sub">'+esc(s.cashier||'')+'</div></td><td class="saleProduct">'+esc(s.firstItem||'—')+more+'</td><td>'+esc(method)+
     '</td><td class="money">'+(s.cancelled?'<s>'+money(s.total)+'</s>':money(s.total))+'</td><td><button class="small" data-receipt="'+s.id+'">'+(s.refunded?'Ver original':'Ver recibo')+'</button>'+partial+cancel+'</td></tr>';
 }
 async function load(newPage=1){
   clearTimeout(timer);
   const current=++revision;
   const [from,to]=days();
   const params=new URLSearchParams({page:newPage,q:$('search').value.trim(),state:$('stateFilter').value,payment:$('payFilter').value,station:$('stationFilter').value.trim()});
   if(from&&to){params.set('from',from);params.set('to',to)}
   $('salesCount').textContent='Consultando…';$('prevPage').disabled=$('nextPage').disabled=true;
   try{
     if($('range').value==='custom'&&(!from||!to||from>to))throw Error('Revisa el intervalo de fechas.');
     const r=await storeApi('sales/history?'+params);
     if(current!==revision)return;
     page=r.page;serverDate=r.today;
     $('todayCount').textContent=r.valid;
     $('todayTotal').textContent=money(r.amount);
     $('allCount').textContent=r.cancelled;
     $('salesRows').innerHTML=r.rows.map(row).join('')||'<tr><td class="empty" colspan="6">Sin ventas con estos filtros. Prueba otro periodo.</td></tr>';
     $('salesCount').textContent=r.total+' '+(r.total===1?'resultado':'resultados');
     const format=d=>d.split('-').reverse().join('/');
     $('salesHint').textContent=(r.from===r.to?format(r.from):format(r.from)+' – '+format(r.to))+
       (['cash','card','Yape','Plin','wallet'].includes(params.get('payment'))?' · Incluye ventas mixtas con ese medio. El total refleja el importe vigente de cada venta.':'');
     $('pageLabel').textContent='Página '+r.page+' de '+r.pages;
     $('prevPage').disabled=r.page<=1;$('nextPage').disabled=r.page>=r.pages;
     for(const item of r.rows){
       const box=item.number.split('-')[1];
       if(box&&item.number.split('-').length>=3&&![...$('boxes').options].some(o=>o.value===box))$('boxes').append(new Option(box,box));
     }
   }catch(e){
     if(current!==revision)return;
     $('salesCount').textContent='Sin actualizar';$('salesHint').textContent=e.message;
     $('salesRows').replaceChildren();$('pageLabel').textContent='';
     for(const k of ['todayCount','todayTotal','allCount'])$(k).textContent='—';
   }
 }
 function schedule(){
   revision++;clearTimeout(timer);timer=setTimeout(()=>load(),260);
 }
 async function receipt(id){
   try{
     const original=await storeApi('sales/'+id+'?original=true');
     showReceipt(original);
     if(original.returnedCents)$('receiptTitle').textContent='Recibo original · Devoluciones '+money(original.returnedCents/100);
   }
   catch(e){$('salesHint').textContent=e.message||'No se encontró el recibo.'}
 }
 $('filters').onsubmit=e=>{e.preventDefault();load()};
 $('filters').onreset=()=>{setTimeout(()=>{$('search').value='';setupRange();load()},0)};
 $('filters').onchange=()=>{setupRange();load()};
 $('stationFilter').oninput=$('search').oninput=schedule;
 $('search').onkeydown=e=>{
   if(e.key!=='Enter')return;
   e.preventDefault();
   const match=e.target.value.trim().match(/^V-(\d+)$/i);
   load();if(match)receipt(Number(match[1]));
 };
 $('prevPage').onclick=()=>load(page-1);
 $('nextPage').onclick=()=>load(page+1);
 $('salesRows').onclick=async e=>{
   const b=e.target.closest('button');if(!b||b.disabled)return;
   if(b.dataset.receipt)return receipt(b.dataset.receipt);
   if(b.dataset.return&&!session.cashier)return showRefund(b.dataset.return,()=>load(page));
   if(!b.dataset.cancelSale||session.cashier)return;
   const number=code(b.dataset.cancelSale);
   const reason=prompt('Motivo de anulación de '+number+'. Se devolverá el stock.');
   const refund=Number(b.dataset.refund);
   const detail=refund>0?' Se descontarán '+money(refund)+' de la caja '+b.dataset.station+' por devolución de efectivo.':'';
   if(!reason?.trim()||!confirm('¿Anular el saldo vigente de '+number+' y devolver sus productos al inventario?'+detail))return;
   b.disabled=true;
   try{await storeApi('sales/'+b.dataset.cancelSale+'/cancel',{reason,requireOpenShift:true});await load(page)}
   catch(err){alert(err.message)}finally{b.disabled=false}
 };
 setupRange();await load();
})();
