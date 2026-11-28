const sections = [
  ['/pos.html', 'Punto de venta', '▤'],
  ['/', 'Productos', '◇'],
  ['/inventory.html', 'Inventario', '▦'],
  ['/sales.html', 'Historial de ventas', '↗'],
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
