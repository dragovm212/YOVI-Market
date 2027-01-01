const $ = id => document.getElementById(id);
const { escapeHtml, money } = marketFormat;
const dialog = $('posDialog');
const cart = new Map();
let catalog = [];
let online = false;
let sending = false;
let refreshRequest;
let currentOperator = null;
let held = []; // Legacy, local-only pauses. Keep them until the operator resumes or discards them.
let activeHold = null;
let holdAttempt = null;
const cartLocked = () => !storageKey || sending || !!pending || !!holdAttempt;
let pending = null;
let recovery = null;
let checkingSale = false;
let counts = {};
let storageKey;
const price = product => product.effectivePrice ?? product.salePrice;
const cents = n => Math.round(Number(n) * 100);
const lineCents = row => Math.round(cents(price(row.product)) * Math.round(row.quantity * 1000) / 1000);
const amount = id => cents($(id).value || 0);
const message = (text,success=false) => {
  $('saleError').dataset.success=String(success);
  $('saleError').textContent=text;
};
const lines = () => Array.from(cart.values());
const method = () => Number($('paymentMethod').value);
function loadLocal(key, fallback) {
  try { return JSON.parse(marketPreferences.get(storageKey + key, 'null')) ?? fallback; }
  catch { return fallback; }
}
function saveLocal(key, value) {
  if (!marketPreferences.set(storageKey + key, JSON.stringify(value))) throw Error('No hay espacio para guardar la operación en esta caja.');
}
function saveCart() {
  if (!storageKey) return;
  saveLocal('cart', { rows: lines(), discount: $('discount').value, held, activeHold, holdAttempt });
}
const simplify=s=>s.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase();
const cartKey = p => p.presentationId ? p.id + ':' + p.presentationId : String(p.id);
const factor = p => p.unitsPerPresentation ?? 1;
const codes = p => [p.code, ...(p.presentations || []).map(v => v.code)].filter(Boolean);
function unitsInCart(id, exceptKey) {
  let total = 0;
  for (const [key,row] of cart) {
    if (key === exceptKey) continue;
    if (row.product.id === id) total += row.quantity * factor(row.product);
    if (row.product.id < 0 && id > 0) {
      const parts = catalog.find(p=>p.id===row.product.id)?.parts || row.product.parts || [];
      total += row.quantity * (parts.find(p=>p.productId===id)?.quantity || 0);
    }
  }
  return Number(total.toFixed(3));
}
function remainingFor(p, key) {
  if (!p.parts) return Number((p.stock - unitsInCart(p.id,key)).toFixed(3));
  return Math.max(0,Math.min(...p.parts.map(part=>{
    const stock=catalog.find(x=>x.id===part.productId)?.stock || 0;
    return Math.floor(Math.round((stock-unitsInCart(part.productId,key))*1000)/Math.round(part.quantity*1000));
  })));
}
function asPresentation(base, variant) {
  const {presentations, ...product} = base;
  if (!variant) return product;
  return {...product, name:base.name+' · '+variant.name, code:variant.code || base.code,
    presentationId:variant.id, unitsPerPresentation:variant.units, salePrice:variant.price,
    effectivePrice:variant.effectivePrice};
}
function presentationOptions(product,term) {
  const options = [null,...(product.presentations || [])];
  const exact = term ? options.filter(v => simplify(v?.code || product.code || '') === term) : [];
  return exact.length ? exact : options;
}
function searchPreview(product,term) {
  const options = presentationOptions(product,term);
  if (options.length === 1) return asPresentation(product,options[0]);
  const prices = options.map(v=>v?.effectivePrice ?? price(product));
  return {...product, code:options[0]?.code || product.code, optionCount:options.length,
    firstPrice:Math.min(...prices), samePrice:prices.every(n=>n===prices[0])};
}
function previewPrice(p) {
  if (p.optionCount) return (p.samePrice?'':'Desde ')+money(p.firstPrice);
  return money(price(p))+(p.byWeight?'/kg':'');
}
function latestProduct(row) {
  const p = catalog.find(x => x.id === row.product.id && x.isActive);
  if (!p || !row.product.presentationId) return p;
  const v = p.presentations?.find(x => x.id === row.product.presentationId);
  return v && asPresentation(p, v);
}
const search=$('scanInput'),pickPanel=$('picks'),pickList=$('matches');
let selected=-1;
function queryParts(){
 const raw=simplify(search.value.trim()), m=raw.match(/^(\d+(?:[.,]\d{1,3})?)\s*[*×]\s*(.*)$/);
 const term=m?m[2].trim():raw, qty=m?Number(m[1].replace(',','.')):1;
 return {term,qty,explicit:!!m,invalid:/[*×]/.test(raw)&&!m||qty<=0||qty>999||term.includes('*')||term.includes('×')};
}
function findItems(){
 const {term,invalid}=queryParts();
 if(invalid||!term)return [];
 const words=term.split(/[\s-]+/).filter(Boolean);
 if(!words.length)return [];
 if(/^\d+$/.test(term))return items.filter(it=>codes(it).some(code=>code.startsWith(term)));
 return items.filter(it=>{
  const base=simplify([it.name,it.byWeight?"kg":"unidad",...codes(it),it.category,...(it.presentations||[]).map(v=>v.name)].join(' ')).replace(/-/g,' ');
  return words.every(w=>base.includes(w))
 });
}
function hidePicks(){
 selected=-1;pickPanel.hidden=true;search.setAttribute('aria-expanded','false');search.removeAttribute('aria-activedescendant')
}
function resetSearch(){hidePicks();search.value='';setCat(0)}
function setActive(index){
 let options=Array.from(pickList.children);
 if(!options.length)return;
 selected=(index+options.length)%options.length;
 options.forEach((op,j)=>op.setAttribute('aria-selected',j===selected));
 const chosen=options[selected];search.setAttribute('aria-activedescendant',chosen.id);
 chosen.scrollIntoView({block:'nearest',inline:'nearest'})
}
function showPicks(){
 const {qty,term,invalid}=queryParts(),found=findItems();
 hidePicks();
 if(!search.value.trim())return;
 pickPanel.hidden=false;search.setAttribute('aria-expanded','true');
 $('foundCount').textContent=invalid?'Cantidad de 0,001 a 999 · hasta 3 decimales para kg':!term?'Escribe el nombre o código después de *':!found.length?'Sin coincidencias. Prueba otro nombre o código.':found.length+(found.length===1?' producto':' productos')+(qty!==1?' · Cantidad '+qty:'');
 $('actionsTip').hidden=!found.length;
 pickList.innerHTML=found.map(product=>{
   const a=searchPreview(product,term);
   const unit=a.parts?'Combo':a.optionCount?a.optionCount+' opciones':a.byWeight?'kg':factor(a)>1?factor(a)+' unidades':'Unidad';
   return '<button tabindex="-1" role="option" aria-selected="false" id="opt-'+a.id+'" data-pick="'+a.id+'">'+
     illustrate(a)+'<span><b>'+escapeHtml(a.name)+'</b><small>'+unit+' · Cód. '+escapeHtml(a.code||'—')+
     '</small></span><strong>'+previewPrice(a)+'</strong>'+ic('plus')+'</button>';
 }).join('');
 pickList.scrollTop=0
}
function addMatch(i){
 const product=findItems().find(it=>it.id===i), {qty:q,explicit}=queryParts();
  if(!product||cartLocked())return;
 if(!product.byWeight&&!Number.isInteger(q)){
   $('foundCount').textContent='Este producto se vende por unidad. Escribe una cantidad entera.';
   message('Las cantidades decimales solo se admiten para productos por kilo.');return;
 }
 if(product.byWeight && !explicit){resetSearch();return editWeight(product)}
  const {term}=queryParts();
  resetSearch();
  choosePresentation(product,q,term);
}
search.oninput=()=>{setCat(0);showPicks()};
search.onfocus=()=>{if(search.value.trim())showPicks()};
search.onkeydown=ev=>{
 if(ev.isComposing||ev.ctrlKey||ev.altKey||ev.metaKey)return;
 const k=ev.key;
 if(!['Enter','ArrowUp','ArrowDown','Escape','Tab'].includes(k))return;
 if(k==='Tab'){hidePicks();return}
 ev.preventDefault();
 if(k==='Escape'){resetSearch();search.blur();return}
 if((k==='Enter'&&ev.repeat)||!search.value.trim())return;
 const {term}=queryParts(),match=findItems();
 if(pickPanel.hidden)showPicks();
 if(!match.length)return;
 if(k==='ArrowDown'||k==='ArrowUp'){
  setActive(selected<0?(k==='ArrowDown'?0:match.length-1):selected+(k==='ArrowDown'?1:-1));return
 }
 if(selected>=0&&match[selected])return addMatch(match[selected].id);
  const exactHits=match.filter(a=>codes(a).some(code=>simplify(code)===term));
 if(exactHits.length===1)return addMatch(exactHits[0].id);
 if(/^\d+$/.test(term)){setActive(0);return}
 if(match.length===1)return addMatch(match[0].id);
 setActive(0)
};
pickList.onpointerdown=e=>{if(e.pointerType==='mouse')e.preventDefault()};
pickList.onclick=e=>{const b=e.target.closest('[data-pick]');if(b)addMatch(Number(b.dataset.pick))};
document.addEventListener('pointerdown',ev=>{if(!ev.target.closest('.searchBox'))hidePicks()});
function typeForProduct(ev){
 const k=ev.key;
 if(document.querySelector('dialog[open]')||ev.isComposing||ev.defaultPrevented||ev.ctrlKey||ev.altKey||ev.metaKey)return;
 if(k==='F2'){ev.preventDefault();search.focus();search.select();return}
 if(k==='F4'){
   ev.preventDefault();
   if(ev.repeat || sending || pending || !storageKey)return;
   hidePicks();
   if(cart.size || holdAttempt) saveHold(); else openHolds();
   return;
 }
 if(cartLocked())return;
 if(k==='F8'){ev.preventDefault();if(cart.size&&[1,4].includes(method()))$('exact').click();return}
 if(k==='F6'){ev.preventDefault();hidePicks();if(method()!==4)selectMethod(1);$('amountReceived').focus();$('amountReceived').select();return}
 if(ev.target.closest('input,textarea,select,[contenteditable="true"]'))return;
 if(k.length===1&&/[\p{L}\d]/u.test(k)){
  ev.preventDefault();search.value=k;search.focus();search.oninput()
 }
}
document.addEventListener('keydown',typeForProduct);
let items=[],cat=0,page=0,groups=[],favorites=[];
function setCat(i){cat=i;page=0;renderProducts()}
function renderProducts(){
 items=catalog.filter(p=>p.isActive && p.stock>0);
 const old=groups[cat];
 groups=['Todos','Favoritos',...new Set(items.map(p=>p.category||'Otros'))];
 cat=Math.max(0,groups.indexOf(old));
 const labels=groups.map((label,i)=>'<button data-cat="'+i+'" aria-pressed="'+(i===cat)+'" style="--accent:'+['#138760','#e19b09','#258adb','#d98311','#ad692e','#517ccc','#e25c49','#269f4a','#905ac8'][i%9]+'">'+ic(['grid','star','bottle','basket','bread','milk','cookie','apple','clean'][i%9])+escapeHtml(label)+'</button>').join('');
 if($('cats').innerHTML!==labels)$('cats').innerHTML=labels;
 const arr=search.value.trim()?findItems():cat===0?items:cat===1?items.filter(p=>favorites.includes(p.id)||counts[p.id]).sort((a,b)=>Number(favorites.includes(b.id))-Number(favorites.includes(a.id))||(counts[b.id]||0)-(counts[a.id]||0)):items.filter(p=>(p.category||'Otros')===groups[cat]);
 const max=Math.max(1,Math.ceil(arr.length/16));page=Math.max(0,Math.min(page,max-1));
 $('page').textContent=(page+1)+' / '+max;$('prev').disabled=!page;$('next').disabled=page+1===max;
 const {term}=queryParts();
 $('products').innerHTML=arr.slice(page*16,page*16+16).map(product=>{
  const p=product.presentations?.length?searchPreview(product,term):product;
  const q=unitsInCart(p.id),fav=favorites.includes(p.id);
  return '<button class="tile '+(q?'inCart':'')+'" title="'+escapeHtml(p.name+' · '+(p.parts?p.parts.map(x=>x.quantity+' × '+x.name).join(', '):p.code||'Sin código')+' · Stock '+p.stock)+'" data-id="'+p.id+'"><span title="Marcar favorito" class="star '+(fav?'chosen':'')+'">'+(fav?'★':'☆')+'</span>'+illustrate(p)+'<span class="name">'+escapeHtml(p.name)+'</span><strong>'+(!p.optionCount&&price(p)<p.salePrice?'↓ ':'')+previewPrice(p)+(p.optionCount?' ▾':'')+'</strong>'+(q?'<sup>'+q+'</sup>':'')+'</button>';
 }).join('')||'<p class="noresults">'+(cat===1?'Marca la estrella de un producto o vende para ver tus frecuentes.':'Sin productos disponibles. Revisa el catálogo y el stock.')+'</p>';
}
$('prev').onclick=()=>{page--;renderProducts()};
$('next').onclick=()=>{page++;renderProducts()};
$('cats').onclick=e=>{const b=e.target.closest('[data-cat]');if(b){hidePicks();search.value='';setCat(+b.dataset.cat)}};
$('products').onclick=e=>{
 const b=e.target.closest('[data-id]');if(!b)return;
 const i=+b.dataset.id;
 if(e.target.closest('.star')){
   favorites=favorites.includes(i)?favorites.filter(n=>n!==i):[...favorites,i];
   saveLocal('favorites',favorites);renderProducts();return;
 }
 if(search.value.trim())addMatch(i);else addProduct(items.find(p=>p.id===i));
};
function changeQuantity(product, quantity) {
  if (cartLocked()) return;
  const key = cartKey(product);
  const available = remainingFor(product, key);
  if (quantity < 0 || quantity > 0 && quantity * factor(product) > available)
    return message('Stock insuficiente. Disponible para esta línea: ' + Math.max(0,available) + (product.byWeight?' kg':' und.'));
  if (quantity === 0) {
    if (activeHold && cart.size === 1 && !confirm('¿Dejar la venta original en espera y quitar la última línea del carrito?')) return;
    cart.delete(key);
    if (!cart.size && activeHold) {
      resetCart();
      saveCart();
      message('La venta original sigue en espera.',true);
      search.focus();
      return;
    }
  }
  else cart.set(key, { product: asPresentation(product), quantity });
  message('');
  saveCart();
  renderCart();
  $('scanInput').focus();
}
function editWeight(product) {
  const current = cart.get(cartKey(product))?.quantity;
  dialog.innerHTML = `<form class="store-form"><h2>${escapeHtml(product.name)}</h2>
    <span>${money(price(product))} / kg · Disponible ${product.stock} kg</span>
    <label>Peso total (kg)<input autofocus required type="number" min=".001" max="${product.stock}" step=".001" value="${current ?? ''}" placeholder="0.500"></label>
    <button class="primary">Guardar peso</button><button type="button" class="utility">Cancelar</button></form>`;
  dialog.querySelector('form').onsubmit = event => {
    event.preventDefault();
    dialog.close();
    changeQuantity(product, Number(dialog.querySelector('input').value));
  };
  dialog.querySelector('button[type=button]').onclick = () => dialog.close();
  dialog.showModal();
}
const picker = $('presentationPicker'), choices = $('presentationChoices');
$('closePicker').onclick = () => picker.close();
picker.onclose = () => search.focus();
picker.onkeydown = e => {
  const available = Array.from(choices.querySelectorAll('button:enabled'));
  if (e.key === 'ArrowUp' || e.key === 'ArrowDown') {
    e.preventDefault();
    if (!available.length) return;
    const index = available.indexOf(document.activeElement);
    available[(index + (e.key==='ArrowDown'?1:-1) + available.length) % available.length].focus();
  } else if (/^[1-9]$/.test(e.key) && !e.repeat) {
    e.preventDefault();
    choices.children[Number(e.key)-1]?.click();
  }
};
function choosePresentation(product, qty=1, term='') {
  const add = variant => {
    if (cartLocked()) return;
    const current = catalog.find(p=>p.id===product.id && p.isActive);
    const chosen = asPresentation(product,variant);
    const existing = cart.get(cartKey(chosen));
    const updated = current && latestProduct({product:chosen});
    if (!updated || factor(updated)!==factor(chosen) || price(updated)!==price(chosen) ||
        (existing && (price(existing.product)!==price(updated) || factor(existing.product)!==factor(updated))))
      return message('Cambió la presentación o el precio. Revisa el carrito.');
    changeQuantity(updated, Number(((existing?.quantity||0)+qty).toFixed(3)));
  };
  const list = presentationOptions(product,term);
  if (list.length===1) return add(list[0]);
  const free = Math.max(0, product.stock-unitsInCart(product.id));
  $('pickerName').textContent=product.name;
  $('pickerStock').textContent=free+' de '+product.stock+' unidades disponibles'+(qty>1?' · Cantidad '+qty:'');
  choices.replaceChildren();
  list.forEach((variant,i)=>{
    const units = (variant?.units || 1)*qty;
    const button = document.createElement('button');
    button.type='button';
    button.disabled=units>free;
    button.innerHTML='<kbd>'+(i<9?i+1:'·')+'</kbd><span>'+escapeHtml(variant?.name||'Normal')+
      '<small>'+units+(units===1?' unidad':' unidades')+(button.disabled?' · Stock insuficiente':'')+
      '</small></span><strong>'+money((variant?.effectivePrice ?? price(product))*qty)+'</strong>';
    button.onclick=()=>{picker.close();add(variant)};
    choices.append(button);
  });
  picker.showModal();
  choices.querySelector('button:enabled')?.focus();
}
function addProduct(product) {
  if (cartLocked() || !product) return;
  if (product.byWeight) return editWeight(product);
  choosePresentation(product);
}
function status(row) {
  const latest = latestProduct(row);
  if (!latest) return 'Ya no disponible';
  if (latest.stock <= 0) return 'Agotado';
  if (factor(latest) !== factor(row.product)) return 'Cambió la cantidad por pack';
  if (latest.parts && remainingFor(latest,cartKey(latest))<row.quantity) return 'Faltan productos del combo';
  if (latest.stock < unitsInCart(latest.id)) return 'Solo quedan ' + latest.stock;
  if (price(latest) !== price(row.product)) return 'Precio actual ' + money(price(latest));
  return '';
}
function totalCents() {
  return lines().reduce((sum, row) => sum + lineCents(row), 0) - amount('discount');
}
function renderCart() {
  const items = lines();
  const locked = cartLocked();
  document.body.dataset.checkout = items.length||pending||sending?'busy':'idle';
  $('saleHeading').textContent = activeHold ? 'Retomada' : 'Venta';
  $('cartCount').textContent = items.length + (items.length === 1 ? ' producto' : ' productos');
  $('cartLines').innerHTML = items.map(row => {
    const { product: p, quantity } = row;
    const issue = status(row);
    const contents = latestProduct(row)?.parts?.map(x=>Number((x.quantity*quantity).toFixed(3))+(x.byWeight?' kg de ':' × ')+x.name).join(' · ');
    const buttons = p.byWeight ? '<button data-action="weight">' + quantity + ' kg · Editar</button>' :
      '<button data-action="minus">−</button><span>' + quantity + '</span><button data-action="plus">+</button>';
    return '<div class="line'+(contents?' combo-line':'')+'" data-id="'+cartKey(p)+'"><span class="item">'+illustrate(p)+'<span>'+escapeHtml(p.name)+(issue?'<button class="low" data-action="sync">'+escapeHtml(issue)+' · Ajustar</button>':'')+'</span></span><span class="qty qty-tools">'+buttons+'</span><span>'+money(price(p))+'</span><span class="amount">'+money(lineCents(row)/100)+'</span><button class="remove" data-action="remove" aria-label="Quitar">'+ic('close')+'</button>'+(contents?'<small class="combo-desc">'+escapeHtml(contents)+'</small>':'')+'</div>';
  }).join('') || '<div class="empty">'+ic('cart')+' Escanea un código o elige un producto</div>';
  renderProducts();
  const mixed = method() === 4;
  const cash = method() === 1 || mixed;
  const total = totalCents();
  const due = total - (mixed ? amount('card') + amount('wallet') : 0);
  $('mixed').hidden = !mixed;
  $('credit').hidden = method() !== 5;
  $('due').textContent = due < 0 ? 'El pago supera el total' : 'En efectivo · ' + money(due/100);
  $('total').textContent = money(total/100);
  document.querySelector('.paid').hidden = !cash;
  $('exact').hidden = !cash;
  $('cashless').hidden = cash;
  $('cashless').textContent=({2:'Tarjeta',3:$('walletKind').value,5:'Fiado'})[method()]||'';
  $('amountReceived').hidden = document.querySelector('label[for=amountReceived]').hidden = !cash;
  document.querySelector('.change-row').hidden = !cash;
  $('change').textContent = money(cash && due > 0 ? Math.max(0, amount('amountReceived') - due)/100 : 0);
  updateHoldControls();
  $('clearCart').disabled = locked || !items.length;
  $('chargeButton').disabled = locked || !online || !items.length || items.some(status);
  $('shiftButton').disabled = locked;
  $('retrySale').hidden = !pending || sending;
  $('retrySale').disabled = sending || checkingSale || !online;
  $('retrySale').textContent = checkingSale ? 'Verificando…' :
    recovery === 'confirmed' ? 'Recuperar recibo' :
    ['cancelled','refunded'].includes(recovery) ? 'Revisar cobro' :
    recovery === 'unknown' ? 'Volver a verificar' : 'Confirmar cobro pendiente';
  document.querySelectorAll('.payment input, #walletKind, #numbers button, #exact, [data-payment], #discount, .qty-tools button, #cartLines [data-action]').forEach(el => el.disabled = locked);
  if (pending) {
    const notes = {
      confirmed: 'La venta ya está registrada. Recupera el recibo sin repetir el cobro.',
      cancelled: 'La venta fue anulada. Revisa el historial.',
      refunded: 'Esta venta tiene una devolución. Revisa el historial.',
      missing: 'La principal aún no registra esta venta. Confirma para enviar la misma operación.',
      unknown: 'No se pudo verificar el cobro. Se conserva la operación pendiente.'
    };
    message(sending ? 'Procesando el cobro…' : checkingSale ? 'Verificando el cobro en la principal…' :
      (!online ? 'Esperando conexión con la PC principal.' :
        notes[recovery] || 'Confirma el cobro pendiente con la misma operación.') + ' No vuelvas a cobrar al cliente.');
  }
}
function resetCart() {
  activeHold = null;
  cart.clear();
  $('discount').value = $('customer').value = $('card').value = $('wallet').value = '';
  $('amountReceived').value = '0.00';
  field=$('amountReceived');replaceValue=true;
  selectMethod(1);
  message('');
}
function selectMethod(id,kind) {
  if(kind)$('walletKind').value=kind;
  $('paymentMethod').value = id;
  document.querySelectorAll('[data-payment]').forEach(el => el.setAttribute('aria-pressed', String(+el.dataset.payment === id && (id!==3 || el.dataset.wallet===$("walletKind").value))));
  renderCart();
}
function refresh() {
  if (!refreshRequest) refreshRequest = storeApi('products?includeCombos=true', undefined, AbortSignal.timeout?.(9000)).then(rows => {
    catalog = rows;
    online = true;
    renderProducts();
    if (pending && !sending && !checkingSale && canCheckSale() && recovery !== 'confirmed' &&
        recovery !== 'cancelled' && recovery !== 'refunded') checkPendingSale();
  }).catch(() => { online = false; }).finally(() => {
    refreshRequest = null;
    $('connectionIndicator').dataset.state = online ? 'ready' : 'error';
    $('connectionIndicator').querySelector('span:last-child').textContent = online ? 'Conectada' : 'Sin conexión';
    renderCart();
  });
  return refreshRequest;
}
$('cartLines').onclick = event => {
  if (cartLocked()) return;
  const action = event.target.closest('[data-action]')?.dataset.action;
  const id = event.target.closest('[data-id]')?.dataset.id;
  const row = cart.get(id);
  if (!row || !action) return;
  if(action==='remove' && row.quantity>1 && !confirm('¿Quitar toda la línea?'))return;
  const p = latestProduct(row);
  if (action === 'remove') return changeQuantity(row.product, 0);
  if (!p) {
    if (action === 'sync' && confirm('Esta opción ya no está disponible. ¿Quitar la línea?')) changeQuantity(row.product,0);
    return;
  }
  if (action === 'weight') return editWeight(p);
  if (action === 'sync') {
    const remaining = Math.max(0,remainingFor(p,id));
    const quantity = Math.min(row.quantity,p.byWeight?remaining:Math.floor(remaining/factor(p)));
    if (!quantity && !confirm('No queda stock para esta línea. ¿Quitarla?')) return;
    return changeQuantity(p,quantity);
  }
  if (factor(p)!==factor(row.product) || price(p)!==price(row.product))
    return message('Revisa el cambio de precio o presentación y pulsa Ajustar.');
  changeQuantity(p, row.quantity + (action === 'plus' ? 1 : -1));
};
$('clearCart').onclick = () => {
  if (cartLocked() || !confirm(activeHold ? '¿Vaciar el carrito? La venta original seguirá en espera.' : '¿Vaciar esta venta?')) return;
  resetCart();
  saveCart();
};
document.querySelectorAll('[data-payment]').forEach(button => button.onclick = () => {
  if (cartLocked()) return;
  $('amountReceived').value = '0.00';
  field=$('amountReceived');replaceValue=true;
  selectMethod(Number(button.dataset.payment),button.dataset.wallet);
});
for (const id of ['discount','amountReceived','card','wallet']) {
  $(id).oninput = () => { renderCart(); if (id === 'discount') saveCart(); };
}
$('hold').onclick = saveHold;
$('resume').onclick = openHolds;
function cartRequest() {
  return {
    requestId: crypto.randomUUID(), discount: amount('discount')/100, expectedTotal: totalCents()/100,
    items: lines().map(({product,quantity}) => ({ productId:product.id, quantity, price:price(product),
      presentationId:product.presentationId, unitsPerPresentation:product.unitsPerPresentation }))
  };
}
const canCheckSale = () => currentOperator?.registerApi >= 1 && !!pending?.requestId;
async function checkPendingSale() {
  checkingSale = true;
  renderCart();
  try {
    const result = await storeApi('v1/sales/requests/' + encodeURIComponent(pending.requestId), undefined, AbortSignal.timeout?.(9000));
    if (!['missing','confirmed','cancelled','refunded'].includes(result.status) ||
        (result.status === 'confirmed' && !result.receipt?.id)) throw Error();
    recovery = result.status;
    return result;
  } catch {
    recovery = 'unknown';
    return null;
  } finally {
    checkingSale = false;
    renderCart();
  }
}

function clearPendingSale() {
  if (pending.held) removeSavedHold(pending.held.id);
  resetCart();
  saveCart();
  saveLocal('pending', null);
  pending = recovery = null;
}

async function sendSale(retry = false) {
  if (sending || checkingSale || !pending || !online) return;
  window.dispatchEvent(new Event('yovi:checkout'));
  sending = true;
  $('chargeButton').textContent = 'Guardando…';
  renderCart();
  try {
    let sale;
    if (retry && canCheckSale()) {
      const previous = recovery;
      const result = await checkPendingSale();
      if (!result) return;
      if (result.status === 'confirmed') sale = result.receipt;
      else if (result.status !== 'missing') {
        const reason = result.status === 'cancelled' ? 'fue anulada' : 'tiene una devolución';
        if (confirm('La venta V-' + String(result.id).padStart(6,'0') + ' ' + reason +
            '. ¿Cerrar este pendiente sin cobrar ni imprimir? Puedes revisarla en Ventas.')) {
          clearPendingSale();
          message('Pendiente cerrado. Revisa la venta en el historial.');
        }
        return;
      } else if (previous !== 'missing') {
        // A click labelled "Recuperar recibo" or "Verificar" must never issue a sale.
        return;
      }
    }
    if (!sale) {
      recovery = null;
      const response = await fetch('/api/sales', { method: 'POST', headers: { 'Content-Type': 'application/json' }, signal: AbortSignal.timeout?.(25000), body: JSON.stringify(pending) });
      sale = await response.json();
      if (!response.ok) {
        if (response.status === 400 || response.status === 409) {
          saveLocal('pending', null);
          pending = null;
        }
        if (response.status === 401) requestLogin();
        throw Error(sale.message || 'No se pudo confirmar la venta.');
      }
    }
    for (const row of lines()) counts[row.product.id] = (counts[row.product.id] || 0) + 1;
    clearPendingSale();
    try {
      message('');
      $('chargeButton').textContent = 'Venta guardada…';
      if(await finishReceipt(sale)){
        const ref='V-'+String(sale.id).padStart(6,'0');
        message(ref+' guardada · '+money(sale.total)+(sale.change>0?' · Vuelto '+money(sale.change):'')+' · Recibo enviado',true);
      }
    } catch (e) {
      message('Venta guardada. '+e.message+' Para reimprimir, entra en Ventas. No vuelvas a cobrar.');
    }
    window.dispatchEvent(new Event('yovi:sold'));
    try { saveLocal('counts', counts); } catch { /* El conteo local de favoritos es opcional. */ }
  } catch (error) {
    message(error.message);
  } finally {
    sending = false;
    $('chargeButton').textContent = 'Cobrar';
    renderCart();
    await refresh();
  }
}
$('retrySale').onclick = () => sendSale(true);
$('chargeButton').onclick = () => {
  if (cartLocked() || !cart.size || !online || lines().some(status)) return;
  const paymentMethod = method();
  const total = totalCents();
  const card = paymentMethod === 4 ? amount('card') : 0;
  const wallet = paymentMethod === 4 ? amount('wallet') : 0;
  const paid = [1,4].includes(paymentMethod) ? amount('amountReceived') : 0;
  if (paymentMethod === 4 && card + wallet > total)
    return message('El pago digital supera el total. Revisa la tarjeta y la billetera.');
  if (paymentMethod === 4 && card + wallet === total && paid > 0)
    return message('El pago digital cubre el total. Coloca cero en efectivo.');
  const fields = paymentMethod===4 ? ['discount','amountReceived','wallet','card'] :
    paymentMethod===1 ? ['discount','amountReceived'] : ['discount'];
  if (fields.some(id => !$(id).validity.valid) || total < 0)
    return message('Verifica los importes y el descuento.');
  if ([1,4].includes(paymentMethod) && paid + card + wallet < total) return message('Falta cubrir el total.');
  if (paymentMethod === 5 && !$('customer').value.trim()) return message('Ingresa el nombre del cliente.');
  const walletKind = paymentMethod===3 || wallet>0 ? $('walletKind').value : null;
  if(walletKind && !confirm('Verifica en '+walletKind+' que recibiste '+money((paymentMethod===3?total:wallet)/100)+'. ¿Confirmas el abono?'))return;
  const payload = { ...cartRequest(), requireOpenShift:true, walletKind, held: activeHold ?? undefined,
    paymentMethod, amountReceived: paid/100, card: card/100, wallet: wallet/100,
    customer: paymentMethod === 5 ? $('customer').value.trim() : null
  };
  try { saveLocal('pending', payload); } catch (error) { return message(error.message); }
  pending = payload;
  recovery = null;
  sendSale();
};

$('shiftButton').onclick = () => {
  if (cartLocked()) return;
  try {
    saveCart();
    location.href='/register.html';
  } catch (error) { message(error.message); }
};
async function startRegister() {
  currentOperator = await storeSession;
  if (currentOperator && !currentOperator.name) return;
  if (!currentOperator) {
    message('Revisa la red y el emparejamiento. Intentando reconectar…');
    setTimeout(async () => {
      try { await storeApi('session'); location.reload(); }
      catch { startRegister(); }
    }, 5000);
    return;
  }
  storageKey = 'pos.' + currentOperator.station + '.' + (currentOperator.name ? 'user-' + currentOperator.name : 'local') + '.';
  document.querySelector('.pos-local').textContent = 'Caja ' + currentOperator.station;
  const draft = loadLocal('cart', {});
  held = draft.held || [];
  activeHold = draft.activeHold ?? null;
  holdAttempt = draft.holdAttempt ?? null;
  favorites = loadLocal('favorites',[]);
  counts = loadLocal('counts', {});
  pending = loadLocal('pending', null);
  (draft.rows || []).forEach(row => cart.set(cartKey(row.product), row));
  $('discount').value = draft.discount ?? '';
  if (pending) {
    $('customer').value = pending.customer || '';
    $('amountReceived').value = pending.amountReceived;
    $('card').value = pending.card;
    $('wallet').value = pending.wallet;
    selectMethod(pending.paymentMethod,pending.walletKind);
  }
  await refresh();
  storeApi('shifts?active').then(data => {
    if (!data.open?.some(s=>s.station===data.local)) {
      $('shiftButton').textContent='Abrir turno';
      if (!pending && !holdAttempt) message('Abre el turno en Caja antes de cobrar.');
    }
  }).catch(()=>{});
  refreshHoldList().catch(() => updateHoldControls());
  setInterval(refresh, 4000);
  if (matchMedia('(pointer: fine)').matches) $('scanInput').focus();
}
startRegister();

document.querySelectorAll('[data-wallet]').forEach(b=>b.innerHTML=mark(b.dataset.wallet==='Yape'?1:2));
let field=$('amountReceived'),replaceValue=true,buffer='';
for(const id of ['amountReceived','wallet','card','discount']){
 $(id).onfocus=()=>{field=$(id);replaceValue=true;field.select()};
 $(id).addEventListener('input',()=>{buffer=$(id).value;replaceValue=false});
}
$('exact').onclick=()=>{
 if(cartLocked())return;
 field=$('amountReceived');
 $('amountReceived').value=(Math.max(0,totalCents()-(method()===4?amount('card')+amount('wallet'):0))/100).toFixed(2);
 replaceValue=true;renderCart();
};
for(const k of '7 8 9 4 5 6 1 2 3 . 0 back'.split(' ')){
 const key=document.createElement('button');
 key.innerHTML=k==='back'?ic('back'):k;
 key.onclick=()=>{
  if(field.closest('[hidden]')||field.disabled)field=$('amountReceived');
  if(field===$('amountReceived')&&![1,4].includes(method()))selectMethod(1);
  if(replaceValue){buffer='';replaceValue=false}
  const next=k==='back'?buffer.slice(0,-1):buffer+k;
  if(!/^\d{0,8}(\.\d{0,2})?$/.test(next))return;
  buffer=next==='.'?'0.':next;
  field.value=buffer.replace(/\.$/,'');
  field.oninput();
 };
 $('numbers').append(key);
}

$('changeKey').onclick=()=>{
 $('keyForm').reset();$('keyForm').querySelector('.error').textContent='';
 $('keyDialog').showModal();
};
$('cancelKey').onclick=()=>$('keyDialog').close();
$('keyForm').onsubmit=async event=>{
 event.preventDefault();
 const {current,replacement,again}=Object.fromEntries(new FormData(event.target));
 try{
   if(replacement!==again)throw Error('Las claves no coinciden.');
   await storeApi('session/password',{current,replacement});
   event.target.reset();$('keyDialog').close();message('Tu clave fue actualizada.');
 }catch(e){event.target.querySelector('.error').textContent=e.message}
};
