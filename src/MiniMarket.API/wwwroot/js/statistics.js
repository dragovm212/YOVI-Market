(()=>{
const $=id=>document.getElementById(id),$$=s=>Array.from(document.querySelectorAll(s));
const z=n=>String(n).padStart(2,'0'),money=c=>marketFormat.money(c/100),esc=marketFormat.escapeHtml;
const methods=['Efectivo','Yape','Plin','Tarjeta','Yape / Plin','Fiado'];
const colors=['#008652','#762582','#00afcc','#3466d8','#d99420','#dc5b50'];
let mode='hour',hover=-1,report,busy=false;
const sum=arr=>arr.reduce((a,b)=>a+b,0),addUp=a=>a.map((_,i)=>sum(a.slice(0,i+1)));
function draw(now,before){
 const chart=$('chart'),W=chart.clientWidth,H=chart.clientHeight;
 if(!W||!H)return;
 let a=mode==='sum'?addUp(now):now,b=mode==='sum'?addUp(before):before;
 let spacing=Math.max(1,Math.ceil(a.length*52/(W-85))),L=W<480?46:68,R=W-24,B=H-30,T=18,max=Math.max(...a,...b);
 const step=[1000,2500,5000,7500,10000,12500,15000,20000,25000,30000,40000,50000,60000,75000,100000,150000,200000,250000,300000,500000].find(t=>t*4>=max)||Math.ceil(max/40000)*10000,
 x=i=>L+i*(R-L)/Math.max(1,a.length-1),y=v=>B-(v/(step*4))*(B-T);
 const path=arr=>arr.reduce((d,v,i)=>i?d+' C '+(x(i-1)*.56+x(i)*.44)+' '+y(arr[i-1])+' '+(x(i-1)*.44+x(i)*.56)+' '+y(v)+' '+x(i)+' '+y(v):'M'+x(i)+' '+y(v),'');
 let g='<svg width="100%" height="100%" viewBox="0 0 '+W+' '+H+'" role="img" aria-label="Ventas en soles de hoy y ayer"><defs><linearGradient id="area" x1="0" x2="0" y1="0" y2="1"><stop stop-color="#16be83" stop-opacity=".26"/><stop offset="1" stop-color="#16be83" stop-opacity=".01"/></linearGradient></defs>';
 const label=(xx,yy,v,align)=>'<text x="'+xx+'" y="'+yy+'" text-anchor="'+align+'" fill="#637b86" font-size="'+(W<480?10:12)+'">'+v+'</text>';
 for(let i=0;i<5;i++){
 let v=step*i;
 g+='<path d="M'+L+' '+y(v)+'H'+R+'" stroke="#dce6eb" stroke-dasharray="4 4"/>'+label(L-9,y(v)+4,(W<480?'':'S/ ')+(v/100).toLocaleString('en-US'),'end')
 }
 a.forEach((v,i)=>{if(i%spacing===0||i===a.length-1&&i%spacing>spacing*.7)g+=label(x(i),B+22,z(i)+':00','middle')});
 g+='<path d="'+path(a)+'L'+x(a.length-1)+' '+B+'H'+L+'Z" fill="url(#area)"/><path d="'+path(b)+'" fill="none" stroke="#a7b8c3" stroke-width="2" stroke-linecap="round" stroke-dasharray="5 6"/><path d="'+path(a)+'" fill="none" stroke="#009b67" stroke-width="3.3" stroke-linecap="round"/>';
 let focus=hover>=0?hover:a.length-1;
 g+='<path d="M'+x(focus)+' '+y(a[focus])+'V'+B+'" stroke="#059761" stroke-opacity=".5" stroke-dasharray="4 4"/>';
 a.forEach((v,i)=>{let at=i===focus;g+=(at?'<circle fill="#1fc788" opacity=".22" r="12" cx="'+x(i)+'" cy="'+y(v)+'"/>':'')+'<circle fill="'+(at?'#019b67':'white')+'" stroke="'+(at?'white':'#009b67')+'" stroke-width="2.4" r="'+(at?6:4)+'" cx="'+x(i)+'" cy="'+y(v)+'"><title>'+z(i)+':00 · '+money(v)+'</title></circle>'});
 const here=x(focus),top=y(a[focus]),left=Math.max(0,Math.min(W-136,here>W*.68?here-145:here+14));
 chart.innerHTML=g+'</svg><div class="tip" style="left:'+left+'px;top:'+Math.max(1,Math.min(B-56,top-59))+'px"><span>'+(mode==='sum'?'00:00':z(focus)+':00')+(focus===a.length-1?' – '+report.time.slice(0,5):' – '+z((focus+1)%24)+':00')+'</span><b>'+money(a[focus])+'</b></div>';
 chart.onpointermove=ev=>{let i=Math.min(a.length-1,Math.max(0,Math.round((ev.clientX-chart.getBoundingClientRect().left-L)/(R-L)*(a.length-1))));if(i!==hover){hover=i;draw(now,before)}};
 chart.onpointerleave=()=>{hover=-1;draw(now,before)}
}
function stats(){
 if(!report)return;
 const selected=$$('.filter')[0].value;
 const set=report.stations.filter(s=>!selected||s.station===selected);
 const now=Array(report.hour+1).fill(0),before=now.slice(),byMethod=methods.map(()=>0);
 const list=[];
 let n=0;
 for(const s of set){
   n+=s.count;
   for(const [key,arr] of [['today',now],['yesterday',before],['payments',byMethod]])s[key].forEach((v,i)=>arr[i]+=Math.round(v*100));
   for(const r of s.recent)list.push({...r,station:s.station});
 }
 const value=sum(now);
 let change=sum(before)?(value/sum(before)-1)*100:NaN;

 let cards=[['cash','Ventas de hoy',money(value),'#008652',isNaN(change)?'':(change>=0?'+':'')+change.toFixed(1)+'%'],['ticket','N.º de ventas',n,'#3869cb'],['cart','Ticket promedio',money(n?Math.round(value/n):0),'#9553ca'],['time','Ventas de esta hora',money(now.at(-1)),'#dc830d']];
 $$('.updated')[0].textContent='Actualizado a las '+report.time;
 $('kpis').innerHTML=cards.map(([i,name,v,c,delta])=>'<article class="paper metric" style="--c:'+c+'"><div class="statIcon">'+ic(i)+'</div><div><span>'+name+'</span><strong>'+v+'</strong></div>'+(delta?'<small title="Frente a ayer hasta la misma hora" class="'+(change<0?'negative':'')+'">'+delta+' vs. ayer</small>':'')+'</article>').join('');
 $$('[data-mode]').forEach(b=>b.classList.toggle('chosen',b.dataset.mode===mode));
 const sl=byMethod.map((v,i)=>({i,v})).filter(a=>a.v).sort((a,b)=>b.v-a.v);let from=0;
 $('donut').style.background='conic-gradient('+sl.map(({i,v})=>{let to=from+100*v/value,x=colors[i]+' '+from+'% '+Math.max(from,to-.52)+'%, white '+Math.max(from,to-.52)+'% '+to+'%';from=to;return x}).join(',')+')';
 $('donut').innerHTML='<div><b>'+n+'</b><span>ventas</span></div>';
 $('legend').innerHTML=sl.map(({i,v})=>'<div class="payLegend" style="--color:'+colors[i]+'"><span class="dot"></span><span>'+methods[i]+'</span><b>'+money(v)+'</b><span>'+(v/value*100).toFixed(1)+'%</span></div>').join('');
 if(!sl.length){$('donut').style.background='var(--rule)';$('legend').textContent='Aún no hay cobros.'}
 $('recent').innerHTML='<div class="saleRow sh"><span>Venta</span><span>Hora</span><span>Caja</span><span>Usuario</span><span>Medio de pago</span><span>Importe</span></div>'+
   list.sort((a,b)=>b.id-a.id).slice(0,5).map(s=>{
     const label=({1:'Efectivo',2:'Tarjeta',3:s.walletKind||'Yape / Plin',4:'Mixto',5:'Fiado'})[s.paymentMethod];
     return '<button class="saleRow" data-sale="'+s.id+'"><b>V-'+String(s.id).padStart(6,'0')+'</b><span>'+s.time+'</span><span>'+esc(s.station)+'</span><span>'+esc(s.cashier||'Local')+'</span><span class="payCell">'+esc(label)+'</span><b>'+marketFormat.money(s.total)+'</b></button>';
   }).join('');
 draw(now,before);
}
async function poll(){
 if(busy)return;
 busy=true;
 try{
   report=await storeApi('statistics');
   const filter=$$('.filter')[0];
   for(const key of new Set(['P0001',...report.stations.map(s=>s.station)]))
     if(!Array.from(filter.options).some(o=>o.value===key))filter.add(new Option('Caja '+key,key));
   $('live').textContent='En vivo';$('live').classList.remove('off');
   if(hover>report.hour)hover=-1;
   stats();
 }catch(error){$('live').textContent='Sin conexión · datos sin actualizar';$('live').classList.add('off')}
 finally{busy=false}
}
$('recent').onclick=async e=>{
 const row=e.target.closest('[data-sale]');if(!row)return;
 try{showReceipt(await storeApi('sales/'+row.dataset.sale))}catch(error){alert(error.message)}
};
$('allSales').onclick=()=>location.assign('/sales.html');
$('reload').onclick=poll;$$('.filter')[0].onchange=stats;
$$('[data-mode]').forEach(b=>b.onclick=()=>{mode=b.dataset.mode;stats()});
window.addEventListener('resize',stats);
poll();setInterval(poll,3000);
})();