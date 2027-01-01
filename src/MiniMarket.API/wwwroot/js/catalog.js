const unit = document.querySelector('#unit');
const variantRows = document.querySelector('#variantRows');
function addPresentationRow(value = {}) {
  const row = document.createElement('div');
  row.className = 'variant-row';
  if (value.id) row.dataset.id = value.id;
  row.innerHTML = '<label>Nombre<input required data-v="name" maxlength="40" placeholder="Helada o Pack x6"></label>' +
    '<label>Unidades<input required data-v="units" type="number" min="1" max="99999" step="1"></label>' +
    '<label>Precio (S/)<input required data-v="price" type="number" min="0.01" max="9999999.99" step="0.01" placeholder="0.00"></label>' +
    '<label>Código opcional<input data-v="code" maxlength="80" placeholder="Mismo código"></label>' +
    '<button type="button" class="small danger">Quitar</button>';
  for (const input of row.querySelectorAll('input')) {
    input.value = value[input.dataset.v] ?? (input.dataset.v === 'units' ? 1 : '');
    input.onkeydown = e => { if (e.key === 'Enter') e.preventDefault(); };
  }
  row.querySelector('button').onclick = () => {
    if (!value.id || confirm('¿Quitar esta presentación al guardar? Se conservarán las ventas anteriores.')) row.remove();
  };
  variantRows.append(row);
  return row;
}
document.querySelector('#addPresentation').onclick = () => addPresentationRow().querySelector('input').focus();
function resetPresentations(variants) {
  variantRows.replaceChildren();
  variants.forEach(addPresentationRow);
}
function readPresentations() {
  if (unit.value === 'kg') return [];
  return Array.from(variantRows.children, row => {
    const [name, units, price, code] = row.querySelectorAll('input');
    return { id: Number(row.dataset.id) || null, name: name.value.trim(), units: Number(units.value),
      price: Number(price.value), code: code.value.trim() || null };
  });
}
unit.onchange = () => {
  document.querySelector('#presentationEditor').hidden = unit.value === 'kg';
  for (const input of variantRows.querySelectorAll('input')) input.disabled = unit.value === 'kg';
  const step = unit.value === 'kg' ? '0.001' : '1';
  document.querySelector('#stock').step = step;
  document.querySelector('#minimumStock').step = step;
};

function expiryLabel(p) {
  if (!p.expiresOn || !p.stock) return '';
  const today = new Date(Date.now() - 5 * 3600000).toISOString().slice(0, 10);
  const days = (Date.parse(p.expiresOn) - Date.parse(today)) / 86400000;
  if (days > 30) return '';
  const label = days < 0 ? 'Vencido' : days === 0 ? 'Vence hoy' : 'Vence en ' + days + ' d';
  return '<div class="low">' + label + '</div>';
}

function checkDigit(code) {
  const sum = [...code].reduce((total, digit, i) => total + Number(digit) * (i % 2 ? 3 : 1), 0);
  return String((10 - sum % 10) % 10);
}
function validCode(code) {
  return /^\d{13}$/.test(code || '') && checkDigit(code.slice(0, 12)) === code[12];
}
document.querySelector('#makeCode').onclick = () => {
  let code;
  do {
    const digits = crypto.getRandomValues(new Uint8Array(10));
    const prefix = '20' + Array.from(digits, n => n % 10).join('');
    code = prefix + checkDigit(prefix);
  } while (products.some(p => p.code === code || p.presentations?.some(v => v.code === code)));
  document.querySelector('#code').value = code;
};

function showLabel(p) {
  const patterns = ['0001101','0011001','0010011','0111101','0100011','0110001','0101111','0111011','0110111','0001011'];
  const parity = ['LLLLLL','LLGLGG','LLGGLG','LLGGGL','LGLLGG','LGGLLG','LGGGLL','LGLGLG','LGLGGL','LGGLGL'];
  const inverse = bits => [...bits].map(b => b === '1' ? '0' : '1').join('');
  const digits = [...p.code];
  let bars = '101';
  for (let i = 1; i <= 6; i++) {
    const bits = patterns[digits[i]];
    bars += parity[digits[0]][i-1] === 'L' ? bits : [...inverse(bits)].reverse().join('');
  }
  bars += '01010' + digits.slice(7).map(n => inverse(patterns[n])).join('') + '101';
  const dialog = document.createElement('dialog');
  dialog.className = 'store-dialog label-print';
  dialog.innerHTML = '<strong>' + marketFormat.escapeHtml(p.name) + '</strong><canvas width="357" height="120"></canvas>' +
    '<div>' + p.code + '</div><h2>' + marketFormat.money(p.effectivePrice) + (p.byWeight ? ' / kg' : '') +
    '</h2><button class="utility">Imprimir</button> <button class="utility">Cerrar</button>';
  const ctx = dialog.querySelector('canvas').getContext('2d');
  ctx.fillStyle = '#fff';
  ctx.fillRect(0, 0, 357, 120);
  ctx.fillStyle = '#000';
  [...bars].forEach((b, i) => { if (b === '1') ctx.fillRect((12+i)*3, 0, 3, 120); });
  dialog.querySelector('button').onclick = () => window.print();
  dialog.lastElementChild.onclick = () => dialog.close();
  dialog.onclose = () => dialog.remove();
  document.body.append(dialog);
  dialog.showModal();
}
