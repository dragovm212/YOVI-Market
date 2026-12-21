(()=>{
const $=id=>document.getElementById(id);
const {money,escapeHtml:esc}=marketFormat;
// Code 128 B. Cada número de venta usa el mismo identificador al reimprimirse.
function receiptCode(number){
 const patterns=["BaBbBb", "BbBaBb", "BbBbBa", "AbAbBc", "AbAcBb", "AcAbBb", "AbBbAc", "AbBcAb", "AcBbAb", "BbAbAc", "BbAcAb", "BcAbAb", "AaBbCb", "AbBaCb", "AbBbCa", "AaCbBb", "AbCaBb", "AbCbBa", "BbCbAa", "BbAaCb", "BbAbCa", "BaCbAb", "BbCaAb", "CaBaCa", "CaAbBb", "CbAaBb", "CbAbBa", "CaBbAb", "CbBaAb", "CbBbAa", "BaBaBc", "BaBcBa", "BcBaBa", "AaAcBc", "AcAaBc", "AcAcBa", "AaBcAc", "AcBaAc", "AcBcAa", "BaAcAc", "BcAaAc", "BcAcAa", "AaBaCc", "AaBcCa", "AcBaCa", "AaCaBc", "AaCcBa", "AcCaBa", "CaCaBa", "BaAcCa", "BcAaCa", "BaCaAc", "BaCcAa", "BaCaCa", "CaAaBc", "CaAcBa", "CcAaBa", "CaBaAc", "CaBcAa", "CcBaAa", "CaDaAa", "BbAdAa", "DcAaAa", "AaAbBd", "AaAdBb", "AbAaBd", "AbAdBa", "AdAaBb", "AdAbBa", "AaBbAd", "AaBdAb", "AbBaAd", "AbBdAa", "AdBaAb", "AdBbAa", "BdAbAa", "BbAaAd", "DaCaAa", "BdAaAb", "AcDaAa", "AaAbDb", "AbAaDb", "AbAbDa", "AaDbAb", "AbDaAb", "AbDbAa", "DaAbAb", "DbAaAb", "DbAbAa", "BaBaDa", "BaDaBa", "DaBaBa", "AaAaDc", "AaAcDa", "AcAaDa", "AaDaAc", "AaDcAa", "DaAaAc", "DaAcAa", "AaCaDa", "AaDaCa", "CaAaDa", "DaAaCa", "BaAdAb", "BaAbAd", "BaAbCb", "BcCaAaB"];
 const symbols=[104,...Array.from(number,ch=>ch.charCodeAt(0)-32)];
 symbols.push(symbols.reduce((acc,v,i)=>acc+v*(i||1),0)%103,106);
 let x=11,rects='';
 for(let code of symbols)for(const ch of patterns[code]){
  const w=ch.toLowerCase().charCodeAt(0)-96;
  if(ch===ch.toUpperCase())rects+='<rect x="'+x+'" width="'+w+'" height="24"/>';
  x+=w
 }
 return '<svg aria-hidden="true" width="47mm" height="8.7mm" viewBox="0 0 '+(x+11)+' 24" preserveAspectRatio="none">'+rects+'</svg>'
}
function printMark(m){
 const symbol=$(m===1?'yapeMark':'plinMark');
 const paths=symbol.innerHTML.replaceAll('#0bdecd','#000').replaceAll('#ff3c91','#000').replaceAll('stroke="white"','stroke="black"');
 return '<svg viewBox="'+symbol.getAttribute('viewBox')+'" aria-hidden="true">'+paths+'</svg>'
}

const slipPreview=document.createElement('dialog'), paper=document.createElement('div');
slipPreview.id='rollView';
slipPreview.setAttribute('aria-labelledby','receiptTitle');
paper.id='printCopy';
paper.setAttribute('aria-hidden','true');
document.body.append(slipPreview,paper);
const page=document.createElement('style');
document.head.append(page);
slipPreview.innerHTML=`
  <div class="rollTitle flex"><b id="receiptTitle">Recibo de venta</b><span id="rollSize"></span></div>
  <div class="rollScroll"></div>
  <div id="printWarning" hidden></div>
  <div class="rollButtons flex"><button type="button" class="plain" id="closeReceipt">Volver</button>
  <button type="button" class="solid" id="printReceipt">Imprimir</button></div>`;
const scroll=slipPreview.querySelector('.rollScroll');
function measureSlip(){
  if(!paper.firstElementChild)return;
  const height=Math.ceil(paper.firstElementChild.getBoundingClientRect().height*25.4/96)+1;
  const width=document.documentElement.dataset.paper;
  const roll=width==='58'?58:80;
  page.textContent=width==='sheet'?'@page { size:auto; margin:10mm }':
    '@page { size: '+roll+'mm '+height+'mm; margin:0 }';
  $('rollSize').textContent=width==='sheet'?'Hoja':roll+' × '+height+' mm';
}
$('closeReceipt').onclick=()=>slipPreview.close();
$('printReceipt').onclick=async()=>{
  const logo=paper.querySelector('img');
  if(logo)await logo.decode().catch(()=>{});
  if(!slipPreview.open)return;
  measureSlip();
  window.print();
};
slipPreview.onclose=()=>{
  paper.replaceChildren();
  scroll.replaceChildren();
  page.textContent='';
  $('scanInput')?.focus();
};
window.addEventListener('beforeprint',()=>{if(slipPreview.open)measureSlip()});
const pair=(a,b)=>'<div class="slipPair"><span>'+a+'</span><b>'+b+'</b></div>';
function paymentBlock(s){
  let html=s.paymentMethod===4?'<b>Pago mixto</b>':'';
  if(s.cash>0||s.paymentMethod===1){
    html+=s.paymentMethod===1?'<b>Pago en efectivo</b>':pair('Efectivo',money(s.cash));
    html+=pair('Recibido',money(s.cash+s.change))+pair('Vuelto',money(s.change));
  }
  if(s.card>0)html+=pair('Tarjeta',money(s.card));
  if(s.wallet>0){
    const kind=s.walletKind;
    html+=kind?'<div class="slipWallet"><div class="walletLogo">'+printMark(kind==='Yape'?1:2)+
      '</div><div><b>Pago con '+esc(kind)+'</b>'+pair('Importe',money(s.wallet))+'</div></div>':
      pair('Yape / Plin',money(s.wallet));
  }
  if(s.paymentMethod===5)html+=pair('Fiado · '+esc(s.customer),money(s.total))+'Saldo al emitir el recibo';
  return html;
}
window.showReceipt=(s,{sample=false}={})=>{
  const code=(sample?'P-':'V-')+String(s.id).padStart(6,'0');
  const parts=s.number.split('-');
  const station=parts.length>=3?parts[1]:'LOCAL';
  const lines=s.items.map(p=>`<div class="slipGrid"><span>${p.quantity}${p.byWeight?' kg':''}</span>
    <span>${esc(p.productName)}</span><span>${money(p.unitPrice).slice(3)}</span>
    <b>${money(p.lineTotal+(p.discount||0)).slice(3)}</b></div>`).join('');
  const discount=s.subtotal>s.total?pair('Subtotal',money(s.subtotal))+pair('Descuento','− '+money(s.subtotal-s.total)):'';
  const date=new Date(s.createdAtUtc);
  const stamp=date.toLocaleDateString('es-PE',{timeZone:window.marketTimeZone,day:'2-digit',month:'2-digit',year:'numeric'})+
    ' &nbsp; '+date.toLocaleTimeString('es-PE',{timeZone:window.marketTimeZone,hour:'2-digit',minute:'2-digit',hourCycle:'h23'});
  const slip=`<article class="slip">
    <img width="120" height="96" alt="YOVI Market" src="/yovi-logo.png">
    <h3>${s.cancelledAtUtc?'VENTA ANULADA':'RECIBO INTERNO DE VENTA'}</h3>
    <div class="slipNumber">${code}</div>
    <section class="slipMeta">${pair(stamp,'CAJA '+esc(station))}${pair('Atendió',esc(s.cashier||'Local'))}</section>
    <div class="slipGrid slipTitles"><b>CANT.</b><b>PRODUCTO</b><b>P.UNIT</b><b>IMP.</b></div>
    <div class="slipLines">${lines}${discount}</div>
    <div class="slipTotal">${pair('TOTAL',money(s.total))}</div>
    <section class="slipPay">${paymentBlock(s)}</section>
    <footer><h3>¡Gracias por tu compra!</h3>${receiptCode(code)}<div>${code}</div></footer>
  </article>`;
  $('receiptTitle').textContent=sample?'Prueba de impresión':'Recibo de venta';
  $('printReceipt').textContent=sample?'Imprimir prueba':'Imprimir';
  scroll.innerHTML=slip;
  paper.replaceChildren(scroll.firstElementChild.cloneNode(true));
  slipPreview.showModal();
  scroll.scrollTop=0;
  measureSlip();
};
})();
