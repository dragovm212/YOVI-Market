async function purchasing(host,statusBox) {
  const {$,esc,money,day,date,number,table,productLookup,problem}=stockTools;
  const [suppliers,products,session]=await Promise.all([storeApi('suppliers'),storeApi('products'),storeSession]);
  host.className='ledger-page';
  const key='yovi.order.'+session.station+'.'+session.name;
  const productMap=new Map(products.map(p=>[p.id,p]));
  const options=suppliers.map(s=>'<option value="'+s.id+'">'+esc(s.name)+'</option>').join('');
  host.innerHTML=`
    <section class="stock-panel" id="purchaseForm">
      <div class="stock-row"><h2>Recibir mercadería</h2>
        <div class="stock-actions"><a href="/store.html?view=suppliers">Proveedores</a><a href="/kardex.html">Kardex</a></div>
      </div>
      <p id="purchaseHint">Registra el costo de cada unidad o kilo. Una compra actualiza el stock y el último costo, sin descontar efectivo de caja.</p>
      <fieldset id="draftFields">
        <div class="purchase-meta">
          <label>Proveedor<select id="vendor"><option value="">Selecciona un proveedor</option>${options}</select></label>
          <label>Documento del proveedor<input id="documentNo" placeholder="Ej. F001-231 · opcional" maxlength="60" autocomplete="off"></label>
        </div>
        <form class="purchase-entry" id="addProduct">
          <label>Producto<input id="buyerSearch" type="search" placeholder="Nombre o código" list="buyerOptions" autocomplete="off" required></label>
          <datalist id="buyerOptions"></datalist>
          <label id="qtyLabel"><span id="unit">Cantidad</span><input id="buyQty" inputmode="decimal" type="number" step="1" min="1" max="2147483647" value="1" required></label>
          <label><span id="priceLabel">Costo (S/)</span><input id="buyCost" type="number" min="0" max="999999999" step=".01" inputmode="decimal" required></label>
          <label>Lote<input id="lotCode" maxlength="50" placeholder="Opcional" autocomplete="off"></label>
          <label>Vencimiento<input id="lotDate" type="date"></label>
          <button class="stock-go">+ Agregar</button>
        </form>
        <p id="productHint"></p>
        <div id="lineList"></div>
      </fieldset>
      <div class="stock-row buy-footer">
        <span id="lineCount"></span><div class="stock-actions"><strong id="buyTotal"></strong>
        <button id="saveReceipt" class="stock-go" type="button">Registrar compra</button></div>
      </div>
      <div id="feedback" role="status"></div>
    </section>
    <section class="stock-panel">
      <div class="stock-row"><h2>Historial de compras</h2>
        <form id="historyQuery" class="stock-actions">
          <select id="vendorFilter" aria-label="Filtrar por proveedor"><option value="">Todos los proveedores</option>${options}</select>
          <input id="docFilter" type="search" maxlength="60" placeholder="N.º de documento" aria-label="Filtrar por documento"><button>Filtrar</button>
        </form>
      </div>
      <div id="historyList"></div>
      <div class="stock-pager"><button id="backPage">Anterior</button><span id="pageLabel"></span><button id="nextPage">Siguiente</button></div>
    </section>`;
  const empty=()=>({requestId:crypto.randomUUID(),lines:[],supplierId:0,document:'',confirmed:false});
  let draft=empty(), page=1, sending=false, selected=null, version=0;
  const search=$('buyerSearch'),qty=$('buyQty'),cost=$('buyCost');
  const lookup=productLookup(products,$('buyerOptions'),search);
  const cents=l=>Math.round(Math.round(l.quantity*1000)*Math.round(l.cost*100)/1000);
  const unit=p=>p?.byWeight?' kg':' und.';
  const feedback=(text,bad=false)=>{$('feedback').textContent=text;$('feedback').classList.toggle('stock-error',bad)};
  function persist(){
    try{sessionStorage.setItem(key,JSON.stringify(draft));return true}
    catch{feedback('No se pudo guardar el borrador local. Revisa el espacio disponible.',true);return false}
  }
  try {
    const saved=JSON.parse(sessionStorage.getItem(key));
    if(saved && Array.isArray(saved.lines))draft=saved;
  }catch{}
  if(!suppliers.length || !products.length) {
    $('purchaseHint').innerHTML='Para comenzar, registra '+(!suppliers.length?'<a href="/store.html?view=suppliers">un proveedor</a>':'')+
      (!suppliers.length&&!products.length?' y ':'')+(!products.length?'<a href="/">un producto</a>':'')+'.';
  }
  $('vendor').value=draft.supplierId||'';
  $('documentNo').value=draft.document;
  function draw(){
    const lines=draft.lines;
    $('draftFields').disabled=sending||draft.confirmed||!suppliers.length||!products.length;
    $('saveReceipt').disabled=sending||!lines.length;
    $('saveReceipt').textContent=sending?'Registrando…':draft.confirmed?'Reintentar compra':'Registrar compra';
    $('lineList').innerHTML=table(['Producto','Cantidad','Costo unit.','Lote','Vence','Subtotal',''],lines.map((l,i)=>{
      const p=productMap.get(l.productId);
      return ['<strong>'+esc(p?.name||'Producto no disponible')+'</strong>',number(l.quantity)+unit(p),money(l.cost),esc(l.lot||'—'),day(l.expiresOn),money(cents(l)/100),
        '<button type="button" data-remove="'+i+'" aria-label="Quitar línea '+(i+1)+'">Quitar</button>'];
    }),'Agrega los productos de la compra para revisarlos aquí.');
    $('lineCount').textContent=lines.length+' de 100 líneas';
    $('buyTotal').textContent='Total '+money(lines.reduce((s,l)=>s+cents(l),0)/100);
  }
  function fill(){
    const p=lookup();
    if(p?.id===selected?.id)return;
    selected=p;
    $('unit').textContent=p?.byWeight?'Kilos':'Unidades';
    $('priceLabel').textContent=p?.byWeight?'Costo / kg (S/)':'Costo / und. (S/)';
    qty.min=qty.step=p?.byWeight?'0.001':'1';
    cost.value=p?p.purchaseCost.toFixed(2):'';
    $('productHint').textContent=p?p.name+' · Stock actual '+number(p.stock)+unit(p)+' · Precio de venta '+money(p.salePrice):'';
  }
  $('vendor').onchange=()=>{draft.supplierId=Number($('vendor').value);persist()};
  $('documentNo').oninput=()=>{draft.document=$('documentNo').value;persist()};
  search.oninput=fill;search.onchange=fill;
  search.onkeydown=e=>{if(e.key==='Enter'){
    e.preventDefault();fill();if(!selected)return feedback('Elige un producto de la lista.',true);
    qty.focus();qty.select();
  }};
  $('addProduct').onsubmit=e=>{
    e.preventDefault();fill();
    if(!selected)return feedback('Busca por código o selecciona un producto de la lista.',true);
    if(draft.lines.length>=100)return feedback('La compra admite hasta 100 líneas.',true);
    const row={productId:selected.id,quantity:qty.valueAsNumber,cost:cost.valueAsNumber,
      lot:$('lotCode').value.trim()||null,expiresOn:$('lotDate').value||null};
    if(row.quantity*row.cost>999999999)return feedback('Revisa el importe de esta línea.',true);
    if(row.cost===0&&!confirm('El costo es cero. ¿Agregar esta línea de todas formas?'))return;
    if(row.expiresOn && row.expiresOn < new Date().toLocaleDateString('sv-SE',{timeZone:window.marketTimeZone}) &&
      !confirm('El vencimiento ya pasó. ¿Deseas registrar este lote vencido?'))return;
    draft.lines.push(row);feedback('');persist();draw();$('addProduct').reset();fill();search.focus();
  };
  $('lineList').onclick=e=>{
    const remove=e.target.closest('[data-remove]');if(!remove||sending||draft.confirmed)return;
    draft.lines.splice(Number(remove.dataset.remove),1);persist();draw();
  };
  async function history(n){
    const token=++version;
    const params=new URLSearchParams({page:n,paged:true});
    if($('vendorFilter').value)params.set('supplierId',$('vendorFilter').value);
    if($('docFilter').value)params.set('document',$('docFilter').value.trim());
    try{
      const result=await storeApi('purchases?'+params);
      if(token!==version)return;
      page=n;
      $('historyList').innerHTML=table(['Fecha','Proveedor / documento','Producto','Cantidad','Costo unit.','Subtotal','Lote / vence','Usuario'],result.rows.map(l=>[
        esc(date(l.receivedUtc)),esc(l.supplier)+'<small>'+esc(l.document||(l.receiptId?'C-'+l.receiptId.replaceAll('-','').slice(0,10).toUpperCase():'Registro anterior'))+'</small>',
        '<a href="/kardex.html?productId='+l.productId+'">'+esc(l.name)+'</a>',number(l.quantity)+unit(l),
        money(l.cost),money((l.lineCents??cents(l))/100),esc(l.lotCode||'—')+'<small>'+day(l.expiresOn)+'</small>',esc(l.recordedBy||'—')]));
      $('backPage').disabled=n===1;$('nextPage').disabled=!result.more;$('pageLabel').textContent='Página '+n;
    }catch(e){$('historyList').textContent=problem(e)}
  }
  $('historyQuery').onsubmit=e=>{e.preventDefault();history(1)};
  $('backPage').onclick=()=>history(page-1);$('nextPage').onclick=()=>history(page+1);
  $('saveReceipt').onclick=async()=>{
    if(sending||!draft.lines.length)return;
    if(!draft.confirmed){
      if(!$('vendor').value)return feedback('Selecciona el proveedor.',true);
      if(search.value.trim())return feedback('Hay un producto sin agregar. Agrégalo o borra la búsqueda.',true);
      const vendor=$('vendor').selectedOptions[0].text;
      if(!confirm('¿Registrar '+draft.lines.length+' líneas de '+vendor+'? '+$('buyTotal').textContent+'. Se actualizarán las existencias y los costos.'))return;
      draft.confirmed=true;
      if(!persist()){draft.confirmed=false;return}
    }
    sending=true;draw();feedback('');
    try{
      const res=await fetch('/api/purchases/receive',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(draft),signal:AbortSignal.timeout(20000)});
      if(res.status===401)return requestLogin();
      const result=await res.json();
      if([400,403,409].includes(res.status)){
        draft.confirmed=false;persist();feedback(result.message||'Revisa la compra antes de continuar.',true);return;
      }
      if(!res.ok||result.id!==draft.requestId)throw Error();
      draft=empty();persist();$('vendor').value='';$('documentNo').value='';$('historyQuery').reset();
      feedback('Compra registrada por '+money(result.totalCents/100)+'. El inventario ya está actualizado.');
      await history(1);
      try {
        for(const p of await storeApi('products'))if(productMap.has(p.id))Object.assign(productMap.get(p.id),p);
      }catch{}
    }catch{feedback('No se confirmó la compra. Pulsa Reintentar compra para comprobarla sin duplicar el ingreso.',true)}
    finally{sending=false;draw()}
  };
  draw();
  if(draft.confirmed)feedback('Tienes una compra pendiente de confirmación. Reintenta para verificarla sin duplicarla.',true);
  await history(1);
}
