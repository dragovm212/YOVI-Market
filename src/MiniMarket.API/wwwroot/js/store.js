const { escapeHtml: esc, money } = marketFormat;
const content = document.querySelector('#content');
const statusBox = document.querySelector('#storeStatus');
const dateText = value => new Date(value.endsWith('Z') ? value : value + 'Z').toLocaleString('es-PE');
const table = (headers, rows) => '<div class="table-wrap"><table><thead><tr>' +
  headers.map(h => '<th>' + h + '</th>').join('') + '</tr></thead><tbody>' +
  (rows.map(cells => '<tr>' + cells.map(v => '<td>' + v + '</td>').join('') + '</tr>').join('') ||
    '<tr><td colspan="' + headers.length + '">Todavía no hay registros.</td></tr>') + '</tbody></table></div>';
const options = rows => rows.map(row => '<option value="' + row.id + '">' + esc(row.name) +
  (row.byWeight ? ' (kg)' : '') + '</option>').join('');
let view;
async function show(name) {
  view = name;
  statusBox.textContent = '';
  document.querySelectorAll('[data-view]').forEach(btn => btn.setAttribute('aria-pressed', String(btn.dataset.view === name)));
  content.innerHTML = 'Cargando…';
  try {
    const rows = await storeApi(name);
    if (name !== view) return;
    if (name === 'suppliers') {
      content.innerHTML = `<h2>Proveedores</h2><form class="store-form inline">
        <label>Nombre<input name="name" maxlength="100" required></label>
        <label>Teléfono<input name="phone" type="tel" maxlength="30"></label>
        <button class="primary">Agregar proveedor</button></form>` +
        table(['Proveedor','Teléfono'], rows.map(s => [esc(s.name), esc(s.phone)]));
    }
    if (name === 'purchases') {
      const [suppliers, products] = await Promise.all([storeApi('suppliers'), storeApi('products')]);
      if (view !== name) return;
      content.innerHTML = '<h2>Ingresos de mercancía</h2>' + (suppliers.length && products.length ?
        `<form class="store-form inline">
          <label>Proveedor<select name="supplierId">${options(suppliers)}</select></label>
          <label>Producto<select name="productId">${options(products)}</select></label>
          <label>Cantidad<input type="number" name="quantity" min=".001" step=".001" required></label>
          <label>Costo por unidad o kg (S/)<input type="number" name="cost" min="0" step=".01" required></label>
          <label>Vencimiento del lote<input type="date" name="expiresOn"></label>
          <button class="primary">Ingresar al stock</button>
        </form><p>La compra suma existencias y actualiza el costo unitario al último precio de compra.</p>` :
        '<p>Registra al menos un proveedor y un producto para ingresar una compra.</p>') +
        table(['Fecha','Proveedor','Producto','Cantidad','Costo unitario','Total','Vence'], rows.map(p =>
          [dateText(p.receivedUtc), esc(p.supplier), esc(p.name), p.quantity + (p.byWeight ? ' kg' : ''), money(p.cost), money(p.cost*p.quantity), esc(p.expiresOn)]));
    }
    if (name === 'prices') {
      content.innerHTML = '<h2>Historial de precios de venta</h2>' +
        table(['Fecha','Producto','Anterior','Nuevo'], rows.map(p => [dateText(p.changedUtc), esc(p.name), money(p.oldPrice), money(p.newPrice)]));
    }
    if (name === 'operators') {
      content.innerHTML = '<h2>Usuarios de la tienda</h2>' +
        (rows.length ? '<p>Los cajeros pueden registrar ventas y gestionar sus turnos. Los administradores también acceden a productos, reportes y configuración.</p>' :
          '<p>La primera cuenta será administradora. Al crearla se activará el inicio de sesión en todas las cajas. Guarda tu contraseña.</p>') +
        `<form class="store-form inline"><label>Usuario<input name="name" minlength="2" maxlength="48" required autocomplete="off"></label>
          <label>PIN de 6 dígitos o contraseña de 8 caracteres como mínimo<input type="password" name="password" autocomplete="new-password" minlength="6" maxlength="256" required></label>
          <label>Permisos<select name="role">${rows.length ? '<option value="cashier">Cajero</option>' : ''}<option value="admin">Administrador</option></select></label>
          <button class="primary">Crear usuario</button></form>` +
        table(['Usuario','Permisos'], rows.map(u => [esc(u.name), u.admin ? 'Administrador' : 'Cajero']));
    }
    if (name === 'debts') {
      content.innerHTML = '<h2>Fiados · Por cobrar ' + money(rows.reduce((n,s) => n+s.balance,0)) + '</h2>' +
        table(['Cliente','Fecha de venta','Total','Abonos','Saldo','Cobro en efectivo'], rows.map(s =>
          [esc(s.customer), dateText(s.createdAtUtc), money(s.total),
           s.receipts.map(r => dateText(r.paidUtc) + ' · ' + money(r.amount)).join('<br>') || '—', money(s.balance),
           s.balance > 0 ? `<form data-id="${s.id}" class="store-form inline"><input aria-label="Abono" required type="number" name="amount" min=".01" max="${s.balance}" step=".01" value="${s.balance}"><button class="primary">Abonar</button></form>` : 'Pagado']));
    }
  } catch (error) { content.textContent = error.message; }
}
document.querySelectorAll('[data-view]').forEach(button => button.onclick = () => show(button.dataset.view));
content.onsubmit = async event => {
  event.preventDefault();
  const form = event.target;
  const name = view;
  const data = Object.fromEntries(new FormData(form));
  const button = form.querySelector('button');
  if (button.disabled) return;
  button.disabled = true;
  if (name === 'operators') data.admin = data.role === 'admin';
  if (name === 'purchases') data.expiresOn ||= null;
  for (const key of ['quantity','cost','amount','supplierId','productId']) if (key in data) data[key] = Number(data[key]);
  try {
    const result = await storeApi(name === 'debts' ? 'debts/' + form.dataset.id + '/collect' : name, data);
    if (result.first) { location.replace('/pos.html'); return; }
    if (name === view) { await show(name); statusBox.textContent = 'Registro guardado.'; }
  } catch (error) { statusBox.textContent = error.message; }
  finally { button.disabled = false; }
};
show('purchases');
