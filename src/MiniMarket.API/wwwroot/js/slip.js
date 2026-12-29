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
  return height;
}
let printing=false;
const mode=()=>marketPreferences.get('receiptMode','windows');
const direct=()=>window.marketDevices?.desktop && mode()!=='dialog';
const warning=text=>{ $('printWarning').textContent=text; $('printWarning').hidden=!text; };
function clean(){
  paper.replaceChildren(); scroll.replaceChildren(); page.textContent='';
  delete document.documentElement.dataset.printReceipt;
  $('scanInput')?.focus();
}
// Reuse the measured receipt (including the logo, payment mark and barcode), not the window.
async function rasterize(original,format){
  const dots=format==='58'?384:576;
  const rect=original.getBoundingClientRect(), scale=dots/rect.width;
  const rows=Math.ceil(rect.height*scale)+2;
  if(!Number.isFinite(rows)||rows<1||rows>30000)throw Error('Tamaño no válido para ESC/POS. Revisa el recibo o usa el controlador de Windows.');
  const copy=original.cloneNode(true);
  const logo=original.querySelector('img');
  if(logo){
    const inline=document.createElement('canvas');
    inline.width=240;inline.height=192;
    if(logo.naturalWidth)inline.getContext('2d').drawImage(logo,0,0,240,192);
    copy.querySelector('img').src=inline.toDataURL();
  }
  const rules=Array.from(document.styleSheets).find(sheet=>sheet.href?.endsWith('/css/slip.css'));
  const styles=[...rules.cssRules].filter(r=>r.selectorText && !r.selectorText.includes('#rollView') &&
    (r.selectorText.includes('.slip') || r.selectorText.includes('.walletLogo'))).map(r=>r.cssText).join(' ');
  const clone=new XMLSerializer().serializeToString(copy);
  const xml='<svg xmlns="http://www.w3.org/2000/svg" width="'+dots+'" height="'+rows+'" viewBox="0 0 '+rect.width+' '+rows/scale+'">'+
    '<foreignObject width="100%" height="100%"><html xmlns="http://www.w3.org/1999/xhtml" data-paper="'+format+'"><head><style>'+
    'html,body{margin:0;padding:0;--slip-width:'+format+'mm}'+styles+'</style></head><body>'+clone+'</body></html></foreignObject></svg>';
  const image=new Image();
  image.src='data:image/svg+xml;charset=utf-8,'+encodeURIComponent(xml);
  await image.decode();
  const canvas=document.createElement('canvas');
  canvas.width=dots; canvas.height=rows;
  const ctx=canvas.getContext('2d');
  ctx.fillStyle='white';ctx.fillRect(0,0,dots,rows);
  ctx.drawImage(image,0,0);
  const data=ctx.getImageData(0,0,dots,rows).data, packed=new Uint8Array(dots*rows/8);
  for(let i=0;i<data.length;i+=4){
    if((data[i]*3+data[i+1]*6+data[i+2])<1650){
      packed[i>>5]|=128>>((i>>2)&7);
    }
  }
  // Reject a clipped image before opening a job. A visible logo alone is not enough.
  for(const selector of ['.slipLines','.slipTotal','footer svg','footer div']){
    const region=original.querySelector(selector).getBoundingClientRect();
    const start=Math.max(0,Math.floor((region.top-rect.top)*scale));
    const end=Math.min(rows,Math.ceil((region.bottom-rect.top)*scale));
    if(!packed.subarray(start*dots/8,end*dots/8).some(byte=>byte!==0))
      throw Error('El recibo quedó incompleto. No se envió a la ticketera.');
  }
  let out='';
  for(let i=0;i<packed.length;i+=8192)out+=String.fromCharCode(...packed.subarray(i,i+8192));
  return {raster:btoa(out),rows};
}
async function submit(){
  if(printing)throw Error('Hay otro recibo en impresión.');
  printing=true;
  $('closeReceipt').disabled=$('printReceipt').disabled=true;
  try{
    await document.fonts.ready;
    const logo=paper.querySelector('img');
    if(logo)await logo.decode().catch(()=>{});
    const height=measureSlip();
    if(!direct()){window.print();return}
    if($('printerIndicator')?.dataset.state==='error')throw Error('Revisa la impresora y el papel.');
    const job={printer:marketPreferences.get('printer',''),paper:document.documentElement.dataset.paper,height,mode:mode()};
    // A blank selection follows the current Windows default. The desktop verifies the
    // actual queue before using the bitmap, even if the default changed during checkout.
    const queue=job.printer.toUpperCase();
    // The Epson driver exposes a fixed page. The 576-dot image already contains both margins.
    const automatic=job.mode==='windows' && job.paper==='80' &&
      (!queue || queue==='POS-80-SERIES' || queue==='EPSON TM-T20III RECEIPT');
    if(job.mode==='thermal' && (!job.printer || job.paper==='sheet'))
      throw Error('Selecciona la ticketera por nombre y el ancho del rollo en Configuración.');
    if(job.mode==='thermal' || automatic){
      if(job.paper==='80' && (!queue || queue==='POS-80-SERIES')){
        const margin=marketPreferences.get('pos80MarginMm','');
        if(/^(0|4|8|12|16|20)$/.test(margin))job.pos80MarginMm=Number(margin);
      }
      Object.assign(job,await rasterize(paper.firstElementChild,job.paper));
    }
    document.documentElement.dataset.printReceipt='active';
    await marketDevices.request('receipt.print',job,45000);
  }finally{
    printing=false;
    delete document.documentElement.dataset.printReceipt;
    $('closeReceipt').disabled=$('printReceipt').disabled=false;
  }
}
$('closeReceipt').onclick=()=>slipPreview.close();
$('printReceipt').onclick=async()=>{
  warning('');
  try{await submit();if(direct())slipPreview.close()}
  catch(e){warning(e.message+' Comprueba la cola antes de reimprimir.')}
};
slipPreview.oncancel=e=>{if(printing)e.preventDefault()};
slipPreview.onclose=clean;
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
function render(s,sample=false){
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
  paper.innerHTML=slip;
  warning('');
}
function preview(){
  scroll.replaceChildren(paper.firstElementChild.cloneNode(true));
  slipPreview.showModal();
  scroll.scrollTop=0;
  measureSlip();
}
window.showReceipt=(s,{sample=false}={})=>{
  if(printing || slipPreview.open)return;
  render(s,sample);
  preview();
};
window.finishReceipt=async sale=>{
  if(!direct()||marketPreferences.get('autoReceipt','1')!=='1')return showReceipt(sale);
  render(sale);
  try { await submit(); }
  catch(e){
    preview();
    warning('Venta guardada. '+e.message+' Revisa la cola. También puedes reimprimir desde Ventas.');
    return;
  }
  clean();
  return true;
};

})();
