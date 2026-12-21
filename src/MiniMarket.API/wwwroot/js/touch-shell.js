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

window.storeApi = async function(path, body, signal) {
  const options = body === undefined ? { cache: 'no-store' } : {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body)
  };
  if (signal) options.signal = signal;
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

window.cloudPreference=session=>{
 const key='gemini.policy.v1.'+session.station+'.'+session.name;
 const valid=['ask','always','local'];
 return {
   read(){const mode=marketPreferences.get(key,'ask');return valid.includes(mode)?mode:'ask'},
   write(mode){return valid.includes(mode)&&marketPreferences.set(key,mode)}
 };
};
