const sections = [
  ['/pos.html', 'Punto de venta', '▤'],
  ['/', 'Productos', '◇'],
  ['/inventory.html', 'Inventario', '▦'],
  ['/sales.html', 'Historial de ventas', '↗'],
  ['/statistics.html', 'Estadísticas', '◷'],
  ['/assistant.html', 'YOVI IA', '✦'],
  ['/store.html', 'Gestión de tienda', '▣'],
  ['/expenses.html', 'Gastos', '−'],
  ['/reports.html', 'Reportes', '▥'],
  ['/settings.html', 'Configuración', '⚙']
];

const currentPath = location.pathname === '/index.html' ? '/' : location.pathname;
const sidebar = document.querySelector('#app-sidebar');
const navigation = document.createElement('nav');
navigation.setAttribute('aria-label', 'Módulos de YOVI Market');
for (const [path, label, icon] of sections) {
  const link = document.createElement('a');
  link.className = 'nav';
  link.href = path;
  if (currentPath === path) {
    link.classList.add('active');
    link.setAttribute('aria-current', 'page');
  }

  const symbol = document.createElement('b');
  symbol.setAttribute('aria-hidden', 'true');
  symbol.textContent = icon;
  link.append(symbol, label);
  navigation.append(link);
}
sidebar.append(navigation);

fetch('/ui/index.html', { method: 'HEAD' }).then(response => {
  if (response.ok && !response.redirected) {
    const preview = document.createElement('a');
    preview.className = 'nav';
    preview.href = '/ui/index.html';
    preview.textContent = 'Vista React';
    navigation.append(preview);
  }
}).catch(() => {});

document.querySelector('#app-header').innerHTML =
  '<a class="brand" href="/" aria-label="YOVI Market, productos"><img class="brand-logo" src="/yovi-logo.png" alt=""> YOVI Market</a>' +
  '<div class="topbar-actions"><label class="appearance-control" for="appearanceMode"><span>Tema</span> ' +
  '<select id="appearanceMode" aria-label="Tema de la interfaz"><option value="system">Automático</option><option value="light">Claro</option><option value="dark">Oscuro</option></select></label>' +
  '<a class="cashier-shortcut" href="/pos.html">Ir a caja <span aria-hidden="true">↗</span></a></div>';

const appearanceMode = document.querySelector('#appearanceMode');
appearanceMode.value = marketAppearance.mode;
appearanceMode.addEventListener('change', () => marketAppearance.setMode(appearanceMode.value));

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

if (window.chrome?.webview) {
  fetch('/api/settings/network').then(response => response.ok ? response.json() : null)
    .then(network => {
      if (network?.role !== 'caja') return;
      const allowed = new Set(['/pos.html', '/sales.html', '/settings.html']);
      for (const link of navigation.querySelectorAll('a')) {
        if (!allowed.has(new URL(link.href).pathname)) link.remove();
      }
      document.querySelector('#app-header .brand').href = '/pos.html';
      document.querySelector('#app-header .brand').setAttribute('aria-label', 'YOVI Market, punto de venta');
    }).catch(() => {});
}

window.storeApi = async function(path, body) {
  const options = body === undefined ? { cache: 'no-store' } : {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body)
  };
  const response = await fetch('/api/' + path, options);
  if (response.status === 401) requestLogin();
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

window.storeSession = storeApi('session').then(session => {
  if (!session.name) { requestLogin(); return session; }
  if (session.name) {
    const logout = document.createElement('button');
    logout.className = 'small utility';
    logout.textContent = 'Salir · ' + session.name;
    logout.onclick = async () => {
      await storeApi('session/logout', {});
      requestLogin();
    };
    document.querySelector('.topbar-actions').prepend(logout);
  }
  if (session.cashier) {
    const allowed = ['/pos.html', '/sales.html'];
    if (session.station !== 'P0001') allowed.push('/settings.html');
    navigation.querySelectorAll('a').forEach(link => {
      if (!allowed.includes(link.getAttribute('href'))) link.remove();
    });
    if (!allowed.includes(currentPath)) location.replace('/pos.html');
    document.querySelector('.brand').href = '/pos.html';
    if (session.station === 'P0001') document.querySelector('.pos-banner-links a')?.remove();
  }
  return session;
}).catch(() => null);
