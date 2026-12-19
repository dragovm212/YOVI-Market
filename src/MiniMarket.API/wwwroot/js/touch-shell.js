window.marketFormat = {
  money: value => 'S/ ' + Number(value).toFixed(2),
  escapeHtml: value => String(value ?? '').replace(/[&<>"']/g, char =>
    ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'})[char])
};


window.marketPreferences = {
  get(key, fallback) {
    try { return localStorage.getItem('yovi.' + key) ?? fallback; }
    catch { return fallback; }
  },
  set(key, value) {
    try { localStorage.setItem('yovi.' + key, value); return true; }
    catch { return false; }
  }
};

document.documentElement.dataset.paper = marketPreferences.get('paper', '80');

window.storeApi = async function(path, body) {
  const options = body === undefined ? { cache: 'no-store' } : {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body)
  };
  const response = await fetch('/api/' + path, options);
  if (response.status === 401 && location.pathname !== "/login.html") requestLogin();
  const result = await response.json().catch(() => ({}));
  if (!response.ok) throw Error(result.message || 'No se pudo completar la operación.');
  return result;
};

window.paymentSummary = sale => {
  const { money, escapeHtml } = marketFormat;
  const details = [];
  if (sale.subtotal > sale.total) details.push('Descuento ' + money(sale.subtotal - sale.total));
  if (sale.cash > 0) details.push('Efectivo ' + money(sale.cash));
  if (sale.card > 0) details.push('Tarjeta ' + money(sale.card));
  if (sale.wallet > 0) details.push((sale.walletKind || 'Yape / Plin') + ' ' + money(sale.wallet));
  if (sale.customer) details.push('Fiado a ' + escapeHtml(sale.customer) + ' · ' + money(sale.total));
  if (sale.paymentMethod === 1 || sale.cash > 0)
    details.push('Efectivo recibido ' + money((sale.cash ?? sale.total) + sale.change), 'Vuelto ' + money(sale.change));
  if (sale.cashier) details.push('Atendió ' + escapeHtml(sale.cashier));
  return details.join('<br>');
};

function requestLogin() { location.replace('/login.html'); }


if (location.pathname !== '/login.html') {
 window.storeSession = storeApi('session').then(session=>{
   if(!session.name) { requestLogin(); return session; }
   const get=id=>document.getElementById(id);
   const main=!session.cashier;
   if (!main && location.pathname !== '/pos.html') { location.replace('/pos.html'); return session; }
   const pages=[['pos','cart','Caja'],['sales','ticket','Ventas']];
   if(main)pages.push(['statistics','chart','Estadísticas'],['assistant','star','YOVI IA']);
   pages.forEach(([url,icon,title])=>{
     const b=document.createElement('button');
     b.innerHTML=ic(icon)+title;
     if(location.pathname==='/'+url+'.html')b.setAttribute('aria-current','page');
     b.onclick=()=>location.assign('/'+url+'.html');
     get('navigation').append(b);
   });
   get('more').querySelectorAll('a').forEach(a=>{
     if(!main && (session.station==='P0001'||a.pathname!=='/settings.html')) a.remove();
   });
   get('appearanceMode').value=marketAppearance.mode;
   get('appearanceMode').onchange=e=>marketAppearance.setMode(e.target.value);
   get('username').textContent=session.name;
   document.querySelector('.avatar').textContent=session.name.slice(0,2).toUpperCase();
   get('station').textContent='Caja '+session.station;
   const tick=()=>document.querySelector('.clock').textContent=new Date().toLocaleTimeString('es-PE',{hour12:false});
   tick();setInterval(tick,1000);
   return session;
 }).catch(()=>null);
 document.getElementById('lock').onclick=async()=>{
   try { await storeApi('session/logout',{}); } finally { requestLogin(); }
 };
 document.addEventListener('click',e=>{ if(!e.target.closest('#more')) document.getElementById('more').open=false; });
 addEventListener('pageshow',e=>{if(e.persisted)location.reload()});
}
