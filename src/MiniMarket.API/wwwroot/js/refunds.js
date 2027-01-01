const showRefund=(()=>{
  const $=id=>document.getElementById(id), {money,escapeHtml:esc}=marketFormat;
  const dialog=$('returnDialog'), select=$('returnItem'), qty=$('returnQty'), reason=$('returnReason');
  const submit=$('applyRefund'), close=$('closeRefund'), fields=$('returnFields'), result=$('refundResult');
  let busy=false, pending=null, sale, path, reload;
  function error(text=''){$('refundError').textContent=text}
  function reset(){
    pending=null;result.hidden=true;submit.textContent='Revisar importe';error();
  }
  function choose(){
    reset();
    const i=sale.items[select.selectedIndex];
    $('returnUnit').textContent=(i.byWeight?'Kilos':i.unitsPerPresentation>1?'Packs completos':'Unidades')+' · máximo '+i.quantity;
    qty.min=qty.step=i.byWeight?'0.001':'1';qty.max=i.quantity;qty.value=Math.min(i.quantity,1);
  }
  function lock(value){
    busy=value;fields.disabled=value;submit.disabled=close.disabled=value;
  }
  function describe(plan){
    const amounts=[['Efectivo · caja '+plan.station,plan.cashCents],[plan.walletKind||'Billetera',plan.walletCents],
      ['Tarjeta',plan.cardCents],['Reducir deuda',plan.creditCents]].filter(([,v])=>v>0);
    result.innerHTML='<strong>Devolución '+money(plan.amountCents/100)+'</strong>'+
      amounts.map(([k,v])=>'<p>'+esc(k)+' · '+money(v/100)+'</p>').join('')+
      '<p>Entrada al inventario · '+plan.stockUnits+(sale.items[select.selectedIndex].byWeight?' kg':' und.')+
      ' · Venta restante '+money(plan.remainingCents/100)+'</p>'+
      (plan.cardCents||plan.walletCents?'<p>El reembolso digital se hace por separado. YOVI solo registra el movimiento.</p>':'');
    result.hidden=false;
  }
  select.onchange=choose;qty.oninput=reason.oninput=reset;
  close.onclick=()=>dialog.close();dialog.oncancel=e=>{if(busy)e.preventDefault()};
  $('returnForm').onsubmit=async event=>{
    event.preventDefault();if(busy||!sale||sale.cancelledAtUtc)return;
    if(!reason.value.trim())return error('Escribe el motivo de la devolución.');
    lock(true);error();
    try{
      if(!pending){
        const input={lineId:sale.items[select.selectedIndex].lineId,quantity:qty.valueAsNumber,reason:reason.value.trim()};
        const expected=await storeApi(path+'/refund-preview',input,AbortSignal.timeout(12000));
        pending={...input,requestId:crypto.randomUUID(),expected,confirmed:true};
        describe(expected);submit.textContent='Confirmar devolución';return;
      }
      const out=await storeApi(path+'/refund',pending,AbortSignal.timeout(15000));
      dialog.close();await reload();
      $('salesHint').textContent='Devolución registrada por '+money(out.amountCents/100)+'. Se actualizó el inventario.';
    }catch(e){
      if(e instanceof TypeError||e.name==='TimeoutError'){
        if(pending)submit.textContent='Comprobar devolución';
        error(pending?'No se confirmó la operación. Compruébala antes de repetir el reembolso.':'Revisa la conexión e intenta de nuevo.');
      }else{reset();error(e.message)}
    }finally{lock(false)}
  };
  return async(id,refresh)=>{
    if(busy||dialog.open)return;
    path='sales/'+id;reload=refresh;sale=null;reset();reason.value='';select.replaceChildren();
    $('returnTitle').textContent='Devolución · V-'+id.padStart(6,'0');
    $('receiptInfo').textContent='Consultando recibo…';
    const history=$('refundHistory');history.hidden=true;history.open=false;
    $('refundList').replaceChildren();
    submit.hidden=fields.hidden=true;dialog.showModal();lock(true);
    try{
      const [receipt,rows]=await Promise.all([storeApi(path,undefined,AbortSignal.timeout(10000)),storeApi(path+'/refunds',undefined,AbortSignal.timeout(10000))]);
      sale=receipt;
      $('receiptInfo').textContent=sale.cancelledAtUtc?'Venta anulada.':'Total vigente '+money(sale.total)+' · Para devolver todo, usa Anular.';
      history.hidden=!rows.length;history.open=!!sale.cancelledAtUtc;
      $('refundList').innerHTML=rows.map(x=>'<p><b>'+esc(x.product)+' × '+x.quantityMilli/1000+' · '+money(x.amountCents/100)+'</b><br>'+
        esc(x.reason)+' · '+esc(x.operator)+' · '+new Date(x.createdUtc).toLocaleString('es-PE',{timeZone:window.marketTimeZone})+'</p>').join('');
      if(sale.cancelledAtUtc)return;
      for(const item of sale.items)select.add(new Option(item.productName+' · '+money(item.lineTotal),item.lineId));
      submit.hidden=fields.hidden=false;choose();
    }catch(e){$('receiptInfo').textContent='';error(e.message)}
    finally{lock(false);if(!fields.hidden)select.focus()}
  };
})();
