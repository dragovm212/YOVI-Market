// Shared with checkout.js. Only the active draft, unconfirmed request and old local pauses live here.
let savedHolds = [];
let holdGeneration = 0;
const holdPicker = document.getElementById('holdPicker');
const holdList = document.getElementById('holdList');
const holdStatus = document.getElementById('holdStatus');
const holdReference = h => ({id:h.id, revision:h.revision});

function removeSavedHold(id) {
  holdGeneration++;
  savedHolds = savedHolds.filter(h => h.id !== id);
}
function updateHoldControls() {
  const count = savedHolds.filter(h => h.id !== activeHold?.id).length + held.length;
  $('resume').textContent = 'En espera (' + count + ')';
  $('resume').disabled = cartLocked();
  $('hold').disabled = sending || !!pending || !cart.size || !storageKey;
  $('hold').textContent = holdAttempt ? (sending ? 'Guardando…' : 'Reintentar · F4') : 'Pausar · F4';
  if (holdAttempt && !sending) message('Falta confirmar la pausa. Pulsa F4 para reintentar sin duplicarla.');
}
async function refreshHoldList() {
  const generation = ++holdGeneration;
  const result = await storeApi('holds',undefined,AbortSignal.timeout(10000));
  if (!Array.isArray(result)) throw Error('Actualiza el programa de la PC principal.');
  if (generation !== holdGeneration) return;
  savedHolds = result;
  updateHoldControls();
}
async function saveHold() {
  if (!storageKey || sending || pending || !cart.size) return;
  if (!online) return message('Revisa la conexión con la caja principal. El carrito sigue aquí.');
  if (!holdAttempt) {
    if (!$('discount').validity.valid || totalCents()<0)
      return message('Revisa el descuento antes de poner la venta en espera.');
    if (lines().some(status)) return message('Ajusta las líneas marcadas antes de guardar.');
    if (['amountReceived','wallet','card'].some(id=>amount(id)>0) || $('customer').value.trim()) {
      if (!confirm('Se guardarán los productos y el descuento. Al retomar tendrás que ingresar de nuevo los datos del pago o fiado. ¿Continuar?')) return;
    }
    holdAttempt = {...cartRequest(), previous:activeHold};
    try { saveCart(); }
    catch (error) { holdAttempt=null; message(error.message); return; }
  }
  sending = true;
  renderCart();
  message('Guardando venta en espera…');
  try {
    const response = await fetch('/api/holds',{method:'POST',headers:{'Content-Type':'application/json'},
      body:JSON.stringify(holdAttempt),signal:AbortSignal.timeout(15000)});
    if (response.status===401) { requestLogin(); return; }
    const result = await response.json().catch(()=>null);
    if ([400,403,404,409,413].includes(response.status)) {
      holdAttempt = null;
      saveCart();
      message(result?.message || 'No se guardó la pausa. Revisa el carrito y la versión de la PC principal.');
      refreshHoldList().catch(()=>{});
      await refresh();
      return;
    }
    if (!response.ok || !result?.id || result.revision !== holdAttempt.requestId)
      throw Error('No se pudo confirmar la pausa.');
    // Clear the draft only after confirmation. An interrupted POST reuses the same operation.
    saveLocal('cart',{rows:[],discount:'',held});
    removeSavedHold(result.id);
    savedHolds.unshift(result);
    holdAttempt=null;
    resetCart();
    resetSearch();
    message('Venta en espera · '+money(result.totalCents/100),true);
    search.focus();
  } catch {
    message('Falta confirmar la pausa. Pulsa F4 para reintentar sin duplicarla.');
  } finally {
    sending=false;
    renderCart();
  }
}
function fromHeldLine(line) {
  const product = {id:line.productId,name:line.name,code:line.code,byWeight:line.byWeight,
    salePrice:line.priceCents/100,presentationId:line.presentationId,unitsPerPresentation:line.unitsPerPresentation};
  return {quantity:line.quantity,product};
}
function holdEntries() {
  return [
    ...savedHolds.map(h=>({ref:holdReference(h),rows:h.lines.map(fromHeldLine),
      discount:h.discountCents ? (h.discountCents/100).toFixed(2) : '', total:h.totalCents/100,
      time:new Date(h.savedUtc).toLocaleString('es-PE',{day:'2-digit',month:'short',hour:'2-digit',minute:'2-digit',timeZone:window.marketTimeZone})})),
    ...held.map((h,index)=>({...h,localIndex:index,time:'En esta PC · '+h.time}))
  ];
}
function resumeHold(entry) {
  if (cartLocked() || cart.size) return;
  const remaining = held.filter((_,i)=>i!==entry.localIndex);
  const draft = {rows:entry.rows,discount:entry.discount || '',activeHold:entry.ref || null,held:remaining};
  try { saveLocal('cart',draft); }
  catch (error) { holdStatus.textContent=error.message;return; }
  held = remaining;
  resetCart();
  activeHold=draft.activeHold;
  for (const row of draft.rows) cart.set(cartKey(row.product),row);
  $('discount').value=draft.discount;
  holdPicker.close();
  resetSearch();
  renderCart();
  if (lines().some(status)) message('Revisa los cambios de precio o stock antes de cobrar.');
  else message('Venta retomada. Revisa el total antes de cobrar.',true);
  search.focus();
}
async function discardHold(entry) {
  if (cartLocked() || !confirm('¿Descartar esta venta en espera? No se registrará ningún cobro.')) return;
  sending=true;
  renderCart();
  holdList.inert=true;
  try {
    if (entry.ref) {
      await storeApi('holds/discard',entry.ref,AbortSignal.timeout(10000));
      removeSavedHold(entry.ref.id);
    } else {
      const remaining=held.filter((_,i)=>i!==entry.localIndex);
      saveLocal('cart',{rows:lines(),discount:$('discount').value,held:remaining});
      held=remaining;
    }
    drawHolds();
    message('Venta en espera descartada. No se registró ningún cobro.',true);
  } catch {
    holdStatus.textContent='No se confirmó el descarte. Vuelve a abrir la lista para comprobarlo.';
  } finally {
    sending=false;
    holdList.inert=false;
    renderCart();
  }
}
function drawHolds() {
  const entries=holdEntries();
  holdList.replaceChildren();
  holdStatus.textContent=entries.length ? '' : 'No tienes ventas en espera en esta caja.';
  for (const entry of entries) {
    const card=document.createElement('article');
    const preview=entry.rows.slice(0,3).map(row=>row.quantity+(row.product.byWeight?' kg':'')+' × '+row.product.name);
    if (entry.rows.length>3) preview.push('y '+(entry.rows.length-3)+' más');
    const total = entry.total ?? (entry.rows.reduce((sum,r)=>sum+lineCents(r),0)-cents(entry.discount||0))/100;
    card.innerHTML='<div class="held-info"><time>'+escapeHtml(entry.time)+'</time><strong>'+money(total)+'</strong></div>'+
      '<p>'+escapeHtml(preview.join(' · '))+'</p>'+
      (Number(entry.discount)>0 ? '<small>Descuento incluido de '+money(entry.discount)+'</small>' : '')+
      (entry.rows.some(status)?'<small class="held-changed">Revisa el precio o el stock al retomar.</small>':'')+
      '<footer><button type="button" class="discard-hold">Descartar</button><button type="button" class="primary">Retomar</button></footer>';
    card.querySelector('.primary').onclick=()=>resumeHold(entry);
    card.querySelector('.discard-hold').onclick=()=>discardHold(entry);
    holdList.append(card);
  }
  holdList.querySelector('.primary')?.focus({preventScroll:true});
}
async function openHolds() {
  if (cartLocked() || holdPicker.open) return;
  if (cart.size) return message('Pulsa F4 para guardar la venta actual antes de retomar otra.');
  hidePicks();
  holdList.replaceChildren();
  holdStatus.textContent='Buscando tus ventas…';
  holdPicker.showModal();
  try {
    await Promise.all([refreshHoldList(),refresh()]);
    if (holdPicker.open) drawHolds();
  } catch {
    if (holdPicker.open) {
      holdStatus.textContent='No se pudo consultar la caja principal. Cierra y pulsa F4 para volver a intentar.';
    }
  }
}
document.getElementById('closeHolds').onclick=()=>holdPicker.close();
holdPicker.onclose=()=>search.focus();
holdPicker.onkeydown=e=>{
  if (!['ArrowDown','ArrowUp'].includes(e.key)) return;
  const buttons=Array.from(holdList.querySelectorAll('.primary'));
  if (!buttons.length) return;
  e.preventDefault();
  const n=buttons.indexOf(document.activeElement);
  buttons[(n+(e.key==='ArrowDown'?1:-1)+buttons.length)%buttons.length].focus();
};
