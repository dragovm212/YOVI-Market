(() => {
  const { money } = marketFormat;
  const panel = document.querySelector('#cashClosing');
  const form = document.querySelector('#cashCountForm');
  const status = document.querySelector('#closingStatus');
  async function refresh() {
    const response = await fetch('/api/cash-closing', {cache:'no-store'});
    if (!response.ok) return;
    const value = await response.json();
    panel.hidden = false;
    document.querySelector('#cashExpected').textContent = value.date + ' · Efectivo de ventas y abonos: ' + money(value.expected);
    const report = await storeApi('statistics');
    const labels = ['Efectivo en ventas','Yape','Plin','Tarjeta','Yape / Plin','Fiado'];
    const totals = labels.map((label,i)=> label+' '+money(report.stations.reduce((total,s)=>total+s.payments[i],0)));
    document.querySelector('#cashExpected').textContent += ' · '+totals.join(' · ');
    form.hidden = value.counted !== null;
    status.textContent = value.counted === null ? ''
      : 'Contado: ' + money(value.counted) + ' · Diferencia: ' + money(value.difference);
  }
  panel.addEventListener('toggle', () => { if (panel.open) refresh().catch(() => {}); });
  form.addEventListener('submit', async event => {
    event.preventDefault();
    if (!window.confirm('¿Registrar el cierre de caja de hoy?')) return;
    const button = form.querySelector('button');
    button.disabled = true;
    try {
      const response = await fetch('/api/cash-closing', {
        method: 'POST',
        headers: {'Content-Type':'application/json'},
        body: JSON.stringify({ counted: Number(new FormData(form).get('counted')) })
      });
      if (!response.ok) throw new Error((await response.json()).message ?? 'No se pudo registrar el cierre.');
      await refresh();
    } catch (error) { status.textContent = error.message; }
    finally { button.disabled = false; }
  });
  refresh().catch(() => {});
})();
