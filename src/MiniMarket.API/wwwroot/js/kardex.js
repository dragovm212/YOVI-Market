(async()=>{
  const {$,esc,money,day,date,number,table,title,productLookup,problem}=stockTools;
  const session=await storeSession;
  if(!session || session.cashier)return;
  let data, filters, productId, seq=0, busy=false;
  const status=(text,error=false)=>{$('ledgerStatus').textContent=text;$('ledgerStatus').classList.toggle('stock-error',error)};
  const qty=n=>number(n)+(data.byWeight?' kg':' und.');
  const amount=n=>n==null?'—':money(n);
  function render(){
    const d=data, low=d.stock<=d.minimum;
    $('name').textContent=d.name+(d.code?' · '+d.code:'');
    $('stock').textContent='Stock actual '+qty(d.stock)+' · Mínimo '+qty(d.minimum);
    $('availability').className=low?'stock-tag warn':'stock-tag';
    $('availability').textContent=d.stock===0?'Agotado':low?'Por reponer':'Disponible';
    const values=[['Saldo inicial',d.opening],['Entradas',d.inbound],['Salidas',d.outbound],['Saldo final',d.closing]];
    $('stats').innerHTML=values.map(([k,n])=>'<div><span>'+k+'</span><strong>'+qty(n)+'</strong></div>').join('');
    const soon=new Date(d.today+'T00:00:00Z');soon.setUTCDate(soon.getUTCDate()+14);
    const through=soon.toISOString().slice(0,10);
    const alerts=d.lots.filter(l=>l.expiresOn && l.expiresOn<=through);
    $('batchCaption').textContent='Lotes actuales ('+d.lots.length+')'+(alerts.length?' · Revisar '+alerts.length+' por fecha':'');
    $('batchDetail').hidden=!d.lots.length;
    if(alerts.length)$('batchDetail').open=true;
    $('batches').innerHTML=table(['Lote','Vencimiento','Disponible','Acciones'],d.lots.map((l,i)=>{
      const alert=l.expiresOn && l.expiresOn<=through;
      return [esc(l.code||'Sin código'),esc(day(l.expiresOn))+(alert?' <span class="stock-tag warn">'+
        (l.expiresOn<d.today?'Vencido':l.expiresOn===d.today?'Vence hoy':'Por vencer')+'</span>':''),qty(l.quantity),
        '<div class="stock-actions"><button type="button" data-date="'+i+'">Editar fecha</button><button type="button" data-waste="'+i+'">Merma</button></div>'];
    }));
    $('scope').textContent='Los saldos incluyen todos los movimientos del periodo. El filtro de tipo se aplica a la tabla y al Excel.';
    $('rowsCount').textContent=d.count+' registro'+(d.count===1?'':'s');
    $('rows').innerHTML=table(['Fecha','Movimiento','Anterior','Entrada','Salida','Saldo','Costo unit.','Importe al costo','Registro'],d.rows.map(m=>[
      esc(date(m.createdAtUtc)), '<strong>'+esc(m.kind)+'</strong><small>'+esc([m.reference,m.lot&&'Lote '+m.lot,m.reason!==m.kind?m.reason:null].filter(Boolean).join(' · '))+'</small>',
      m.previous==null?'—':number(m.previous),
      m.change>0?'<b class="stock-in">+'+number(m.change)+'</b>':'—',
      m.change<0?'<b class="stock-out">−'+number(-m.change)+'</b>':'—',
      '<strong>'+(m.balance==null?'—':number(m.balance))+'</strong>',amount(m.unitCost),amount(m.amount),
      esc(m.operator||'—')+'<small>'+esc(m.station||'')+'</small>'
    ]));
    $('prev').disabled=d.page<=1;$('next').disabled=d.page>=d.pages;
    $('page').textContent='Página '+d.page+' de '+d.pages;
    $('book').hidden=false;
    $('excel').disabled=!d.count;
  }
  async function load(page=1,feedback='') {
    const revision=++seq;
    $('book').hidden=true;$('excel').disabled=true;status('Consultando movimientos…');
    try {
      const result=await storeApi('inventory/kardex?'+filters+'&page='+page);
      if(revision!==seq)return;
      data=result;render();status(feedback);
    }catch(e){if(revision===seq)status(problem(e),true)}
  }
  $('prev').onclick=()=>load(data.page-1);$('next').onclick=()=>load(data.page+1);
  $('excel').onclick=async()=>{
    const revision=seq,name='kardex-'+productId+'-'+data.today+'.xlsx';
    $('excel').disabled=true;
    try{
      const res=await fetch('/api/inventory/kardex?'+filters+'&excel=true');
      if(res.status===401)return requestLogin();
      if(!res.ok)throw Error((await res.json()).message||'No se pudo exportar el kardex.');
      const blob=URL.createObjectURL(await res.blob());
      const a=document.createElement('a');a.href=blob;a.download=name;a.click();
      setTimeout(()=>URL.revokeObjectURL(blob),30000);
    }catch(e){if(revision===seq)status(problem(e),true)}
    finally{if(revision===seq)$('excel').disabled=!data.count}
  };
  const modal=$('lotDialog');
  $('cancelLot').onclick=()=>modal.close();
  modal.oncancel=e=>{if(busy)e.preventDefault()};
  $('batches').onclick=e=>{
    const b=e.target.closest('button');if(!b)return;
    const waste=b.dataset.waste!=null;
    const lot=data.lots[Number(waste?b.dataset.waste:b.dataset.date)];
    $('lotForm').reset();$('lotError').textContent='';
    $('lotTitle').textContent=waste?'Registrar merma':'Corregir vencimiento';
    $('lotInfo').textContent=data.name+' · '+(lot.code||'Sin código')+' · '+qty(lot.quantity)+' · '+day(lot.expiresOn);
    $('dateLabel').hidden=waste;$('expiry').value=lot.expiresOn||'';
    $('wasteFields').hidden=!waste;
    $('qty').required=$('reason').required=waste;
    $('qty').step=$('qty').min=data.byWeight?0.001:1;$('qty').max=lot.quantity;
    $('lotForm').onsubmit=async event=>{
      event.preventDefault();if(busy)return;
      const path='inventory/products/'+productId+'/';
      const value=$('qty').valueAsNumber, expiry=$('expiry').value||null;
      if(!waste && expiry===lot.expiresOn){modal.close();return}
      if(!confirm(waste?'¿Descontar '+qty(value)+' de este lote por merma? Su costo se restará de la ganancia.':
        '¿Cambiar el vencimiento de este lote a '+day(expiry)+'?'))return;
      busy=$('applyLot').disabled=$('cancelLot').disabled=true;
      try{
        if(waste)await storeApi(path+'adjustments',{waste:true,lotId:lot.id,expectedLotQuantity:lot.quantity,quantityChange:-value,reason:$('reason').value.trim()});
        else await storeApi(path+'expiry',{id:lot.id,previous:lot.expiresOn,expiresOn:expiry,confirmed:true});
        modal.close();await load(1,waste?'Merma registrada.':'Fecha actualizada.');
      }catch(err){$('lotError').textContent=err instanceof TypeError?'No se confirmó el cambio. Revisa el kardex antes de repetirlo.':err.message}
      finally{busy=$('applyLot').disabled=$('cancelLot').disabled=false}
    };
    modal.showModal();$(waste?'qty':'expiry').focus();
  };
  try{
    const products=await storeApi('products');
    if(!products.length){status('Registra un producto para consultar su kardex.');return}
    const lookup=productLookup(products,$('catalog'),$('lookup'));
    const first=products.find(p=>p.id===Number(new URLSearchParams(location.search).get('productId')))||products[0];
    $('lookup').value=title(first);
    $('filterForm').oninput=()=>{seq++;$('book').hidden=true;$('excel').disabled=true;status('Pulsa Consultar para ver los movimientos.')};
    $('filterForm').onsubmit=e=>{
      e.preventDefault();
      const p=lookup();
      if(!p){status('Elige un solo producto por nombre o código.',true);return}
      const q=new URLSearchParams({productId:p.id,kind:$('kind').value});
      for(const key of ['from','to'])if($(key).value)q.set(key,$(key).value);
      filters=q;productId=p.id;$('lookup').value=title(p);
      history.replaceState(null,'','/kardex.html?productId='+p.id);
      load();
    };
    $('filterForm').requestSubmit();
  }catch(e){status(problem(e),true)}
})();
