(async()=>{
 const session=await storeSession;
 if(!session)return;
 const $=id=>document.getElementById(id),bell=$('alertBell'),badge=bell.querySelector('b');
 const esc=marketFormat.escapeHtml, pos=document.body.dataset.module==='pos';
 const account=session.station+'.'+session.name, summary='summary.'+session.name;
 const optedIn=()=>marketPreferences.get(summary,'1')==='1';
 const canSend=()=>!session.cashier && cloudPreference(session).read()==='always' &&
   marketPreferences.get('alerts.gemini.'+account,'0')==='1';
 const panel=document.createElement('aside');
 panel.id='storeAlerts';panel.hidden=true;panel.setAttribute('aria-label','Avisos de tienda');
 panel.innerHTML='<div class="noticeTop"><div><strong>Tu turno en YOVI</strong><small id="lastCheck">Revisando tu tienda…</small></div>'+
   '<button id="closeAlerts" aria-label="Cerrar avisos">×</button></div>'+
   '<div id="welcomeData"></div><div id="alertList"></div><div id="openingTip" hidden></div>'+
   '<div class="noticeActions">'+(!session.cashier?'<a href="/assistant.html#reposicion">Ver reposición →</a>':'')+
   '<button id="refreshAlerts">Actualizar</button></div>';
 $('app-header').append(panel);
 const toast=document.createElement('div');
 toast.id='stockToast';toast.hidden=true;toast.setAttribute('role','status');$('app-header').append(toast);
 let busy=false,last,queued,hideTimer,toastTimer,first=true;
 const quantity=(n,p)=>Number(n).toLocaleString('es-PE',{maximumFractionDigits:3})+(p.byWeight?' kg':' und.');
 const stamp=value=>new Date(value).toLocaleTimeString('es-PE',{hour:'2-digit',minute:'2-digit',hourCycle:'h23',timeZone:window.marketTimeZone});
 const reason=p=>p.stock<=0?'Agotado':p.expiresIn!==null&&p.expiresIn<=0?'Fecha límite':p.stock<=p.minimumStock?'Mínimo':'Fecha próxima';
 function show(open,temporary=false){
   clearTimeout(hideTimer);toast.hidden=true;
   panel.hidden=!open;bell.setAttribute('aria-expanded',String(open));
   if(temporary)hideTimer=setTimeout(()=>show(false),18000);
 }
 function showTip(text){
   $('openingTip').hidden=!text;
   $('openingTip').textContent=text||'';
 }
 let tipRequest;
 async function openingTip(data){
   if(!pos||panel.hidden||!canSend()||document.body.dataset.checkout==='busy')return;
   const key='alerts.daily.'+account;
   let saved;
   try {saved=JSON.parse(marketPreferences.get(key,'null'))} catch {}
   if(saved?.date===data.date){
     if(saved.tip)showTip('Gemini · '+saved.at+' · '+saved.tip);
     return;
   }
   if(!data.items.length&&!data.fast)return;
   const at=stamp(data.updatedAt);
   if(!marketPreferences.set(key,JSON.stringify({date:data.date})))return;
   try{
     tipRequest=new AbortController();
     const timer=setTimeout(()=>tipRequest?.abort(),20000);
     const result=await storeApi('alerts/advice',{consent:true},tipRequest.signal).finally(()=>{clearTimeout(timer);tipRequest=null});
     if(!canSend()||!result.advice)return;
     const tip=result.advice.replace(/[*#\x60]/g,'').trim().slice(0,320);
     marketPreferences.set(key,JSON.stringify({date:data.date,tip,at}));
     showTip('Gemini · '+at+' · '+tip);
   }catch{showTip('Sugerencia de Gemini no disponible. Los avisos locales siguen activos.')}
 }
 function line(p){
   const info=[];
   if(p.stock<=0)info.push('Agotado');
   else if(p.stock<=p.minimumStock)info.push('Quedan '+quantity(p.stock,p));
   if(p.stock<p.minimumStock)info.push('Faltan '+quantity(Math.round((p.minimumStock-p.stock)*1000)/1000,p)+' para el mínimo');
   if(p.stock>0&&p.stock===p.minimumStock)info.push('En el mínimo');
   if(p.expiresIn!=null)info.push(p.expiresIn<0?'Vencido · separar':p.expiresIn===0?'Vence hoy':p.expiresIn===1?'Vence mañana':'Vence en '+p.expiresIn+' días');
   return '<div class="noticeLine"><b>'+esc(p.name)+'</b><span>'+esc(info.join(' · '))+'</span></div>';
 }
 function drawWelcome(w){
   if(!w)return;
   const block=$('welcomeData');
   const opened=new Set(Array.from(block.querySelectorAll('details[open]'),d=>d.dataset.key));
   const detail=(key,label,content)=>'<details data-key="'+key+'" '+(opened.has(key)?'open':'')+'><summary>'+label+'</summary>'+content+'</details>';
   const prior=w.previous?w.previous.split('-').reverse().join('/')+' · '+w.tickets+(w.tickets===1?' venta':' ventas')+
     (w.amount!=null?' · '+marketFormat.money(w.amount):''):'Aún no hay ventas de días anteriores.';
   block.innerHTML='<div class="welcome-last"><small>Último día con ventas</small><b>'+esc(prior)+'</b></div>'+
     '<div class="welcome-holds"><span>Mis ventas en espera · <b>'+w.waiting+'</b></span>'+
     (w.waiting?(pos?'<button type="button" id="seeWaiting">Ver · F4</button>':'<a href="/pos.html">Ir a Vender</a>'):'')+'</div>'+
     detail('top','Más vendidos por tickets · 28 días',w.top.map((p,i)=>'<div class="noticeLine"><b>'+(i+1)+'. '+esc(p.name)+'</b><span>'+quantity(p.quantity,p)+' · '+p.tickets+(p.tickets===1?' ticket':' tickets')+'</span></div>').join('')||'<p>Sin ventas registradas.</p>')+
     detail('idle','Sin ventas en 28 días · '+w.slowCount,w.idle.map(p=>'<div class="noticeLine"><b>'+esc(p.name)+'</b><span>Stock '+quantity(p.stock,p)+'</span></div>').join('')+
       (w.slowCount>12?'<p>Se muestran los primeros 12.</p>':'')+
       '<small>Incluye productos nuevos con stock.</small>');
   if($('seeWaiting'))$('seeWaiting').onclick=()=>{show(false);$('resume').click()};
 }
 function draw(data){
   drawWelcome(data.welcome);
   const all=data.items, f=data.fast, count=all.length;
   const empty=all.filter(p=>p.stock<=0).length, low=all.filter(p=>p.stock>0&&p.stock<=p.minimumStock).length;
   const dates=all.filter(p=>p.expiresIn!=null).length;
   badge.hidden=!count;badge.textContent=count>99?'99+':count;
   bell.setAttribute('aria-label','Avisos de tienda · '+count+' productos para revisar');
   $('lastCheck').textContent='Actualizado a las '+stamp(data.updatedAt);
   const list=$('alertList'), expanded=list.querySelector('details')?.open, top=list.scrollTop;
   list.innerHTML='<div class="noticeStats"><span><b>'+empty+'</b>Agotados</span><span><b>'+low+'</b>Stock bajo</span><span><b>'+dates+'</b>Fechas</span></div>'+
     (f?'<div class="noticeLeader"><small>Más frecuente · '+esc(f.period)+'</small><b>'+esc(f.name)+'</b><span>'+f.tickets+(f.tickets===1?' venta':' ventas')+' · '+quantity(f.quantity,f)+'</span></div>':
     '<p>Aún no hay ventas de hoy ni de ayer para comparar.</p>')+
     (count?all.slice(0,3).map(line).join(''):'<p>Sin faltantes ni vencimientos en los próximos 14 días.</p>')+
     (count>3?'<details '+(expanded?'open':'')+'><summary>Ver otros '+(count-3)+' productos</summary>'+all.slice(3).map(line).join('')+'</details>':'');
   list.scrollTop=top;
   const state=new Map(all.map(p=>[p.id,reason(p)]));
   if(last && pos && panel.hidden && optedIn() && !document.querySelector('dialog[open]')){
     const changed=all.filter(p=>last.get(p.id)!==state.get(p.id));
     if(changed.length){
       toast.textContent=reason(changed[0])+' · '+changed[0].name+(changed.length>1?' y '+(changed.length-1)+' más':'');
       toast.hidden=false;clearTimeout(toastTimer);toastTimer=setTimeout(()=>toast.hidden=true,6200);
     }
   }
   last=state;
   if(first||data.date!==panel.dataset.date){
     first=false;panel.dataset.date=data.date;showTip('');openingTip(data);
   }
 }
 async function refresh(){
   if(busy)return;
   busy=true;$('refreshAlerts').disabled=true;
   const detailed=!panel.hidden;
   try{draw(await storeApi(detailed?'alerts?welcome=true':'alerts',undefined,AbortSignal.timeout?.(10000)))} 
   catch{
     $('lastCheck').textContent=last?'Sin actualizar · revisa la conexión':'Sin conexión con la tienda';
     if(!last)$('alertList').textContent='Reintenta cuando la caja esté conectada.';
   }finally{busy=false;$('refreshAlerts').disabled=false;if(!detailed&&!panel.hidden)refresh()}
 }
 bell.onclick=()=>{show(panel.hidden);if(!panel.hidden)refresh()};
 $('refreshAlerts').onclick=refresh;
 $('closeAlerts').onclick=()=>show(false);
 panel.onpointerenter=panel.onfocusin=()=>clearTimeout(hideTimer);
 document.addEventListener('pointerdown',e=>{if(!panel.contains(e.target)&&!bell.contains(e.target))show(false)});
 document.addEventListener('keydown',e=>{if(e.key==='Escape'||!panel.contains(e.target)&&e.key.length===1)show(false)});
 addEventListener('yovi:menu',()=>show(false));
 addEventListener('yovi:checkout',()=>{tipRequest?.abort();show(false)});
 addEventListener('yovi:sold',()=>{clearTimeout(queued);queued=setTimeout(refresh,1500)});
 addEventListener('storage',()=>{if(!canSend())showTip('')});
 if(pos){
   let opening=true;
   try{opening=sessionStorage.getItem('yovi.shown')!==account;sessionStorage.setItem('yovi.shown',account)}catch{}
   if(opening&&optedIn()&&$('retrySale')?.hidden&&!document.querySelector('dialog[open]')&&!$('scanInput')?.value)show(true,true);
 }
 refresh();
 setInterval(()=>{if(!document.hidden)refresh()},60000);
})();
