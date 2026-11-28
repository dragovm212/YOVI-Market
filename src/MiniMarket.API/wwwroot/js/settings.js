(() => {
  const printerSelect = document.querySelector('#printerSelect');
  const printerStatus = document.querySelector('#printerStatus');
  const paperSelect = document.querySelector('#paperSelect');
  let printers = [];
  let printerMessage = '';

  const savePreference = (key, value) => {
    const saved = marketPreferences.set(key, value);
    document.querySelector('#preferenceResult').textContent = saved
      ? 'Preferencias guardadas en este navegador.'
      : 'El navegador no pudo guardar la preferencia.';
  };

  document.querySelector('#scannerTest').addEventListener('submit', event => {
    event.preventDefault();
    const input = document.querySelector('#scanTestInput');
    const code = input.value.trim();
    document.querySelector('#scanResult').textContent = code
      ? 'Lectura recibida: ' + code
      : 'Ingresa un código para verificar.';
    input.select();
  });

  function showPrinterStatus() {
    const name = printerSelect.value;
    const printer = name ? printers.find(item => item.name === name) : printers.find(item => item.isDefault);
    printerStatus.textContent = printer ? printer.name + ' · ' + printer.status : printerMessage;
  }

  async function loadPrinters() {
    const refresh = document.querySelector('#refreshPrinters');
    refresh.disabled = true;
    printerSelect.disabled = true;
    printerStatus.textContent = 'Consultando Windows…';
    try {
      const result = await marketDevices.getPrinters();
      printers = result.printers;
      printerMessage = result.message;
      const selected = marketPreferences.get('printer', '');
      printerSelect.replaceChildren(new Option('Predeterminada de Windows', ''));
      for (const printer of printers) printerSelect.add(new Option(printer.name, printer.name));
      if (selected && !printers.some(printer => printer.name === selected)) {
        printerSelect.add(new Option(selected + ' (sin detectar)', selected));
        printerMessage = 'La impresora elegida no aparece en la consulta de Windows.';
      }
      printerSelect.value = selected;
      showPrinterStatus();
    } catch (error) {
      printerStatus.textContent = error.message;
    } finally {
      refresh.disabled = false;
      printerSelect.disabled = false;
    }
  }

  printerSelect.addEventListener('change', () => {
    savePreference('printer', printerSelect.value);
    showPrinterStatus();
  });
  paperSelect.value = document.documentElement.dataset.paper;
  paperSelect.addEventListener('change', () => {
    document.documentElement.dataset.paper = paperSelect.value;
    savePreference('paper', paperSelect.value);
  });

  document.querySelector('#refreshPrinters').addEventListener('click', loadPrinters);
  document.querySelector('#testPrint').addEventListener('click', () => {
    const receipt = document.querySelector('#receiptOverlay');
    const printer = printerSelect.selectedOptions[0].textContent;
    document.querySelector('#printDetails').textContent = printer + ' · ' + paperSelect.selectedOptions[0].textContent;
    receipt.classList.add('open');
    try { window.print(); }
    finally { receipt.classList.remove('open'); }
  });

  loadPrinters();

})();
