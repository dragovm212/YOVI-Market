(() => {
  const printerSelect = document.querySelector('#printerSelect');
  const printerStatus = document.querySelector('#printerStatus');
  const paperSelect = document.querySelector('#paperSelect');
  const auto = document.querySelector('#autoReceipt'), mode = document.querySelector('#receiptMode');
  const margin = document.querySelector('#pos80MarginMm');
  margin.value = marketPreferences.get('pos80MarginMm','auto');
  if (!margin.value) margin.value = 'auto';
  margin.onchange = () => savePreference('pos80MarginMm',margin.value);
  const thermal = mode.querySelector('[value=thermal]');
  function describe() {
    thermal.disabled = paperSelect.value === 'sheet' || !printerSelect.value;
    if (thermal.disabled && mode.value === 'thermal') {
      mode.value = 'windows';
      savePreference('receiptMode','windows');
    }
    auto.disabled = !marketDevices.desktop || mode.value === 'dialog';
    auto.checked = !auto.disabled && marketPreferences.get('autoReceipt','1') === '1';
    const selected = printerSelect.value || printers.find(item => item.isDefault)?.name;
    const roll80 = (mode.value === 'windows' || mode.value === 'thermal') && paperSelect.value === '80';
    const direct80 = roll80 && selected?.toUpperCase() === 'POS-80-SERIES';
    const epson = roll80 && selected?.toUpperCase() === 'EPSON TM-T20III RECEIPT';
    document.querySelector('#pos80MarginOptions').hidden = !marketDevices.desktop || !direct80;
    document.querySelector('#printHelp').textContent = !marketDevices.desktop ?
      'Para imprimir sin diálogos abre la aplicación de Windows.' : mode.value === 'dialog' ?
      'La vista previa y el selector aparecerán antes de imprimir.' :
      epson ? 'Epson TM-T20III · Impresión directa en rollo de 80 mm. Se centra el recibo en 72 mm útiles y se corta después del número.' :
      mode.value === 'thermal' ?
      'Solo para equipos ESC/POS. La ticketera recibe la imagen del recibo y la orden de corte. Haz una prueba antes de vender.' :
      direct80 ? 'POS-80-Series · Envío directo a 80 mm. Se imprime hasta el código de barras y luego se solicita el corte. Prueba antes de vender.' :
      mode.value === 'windows' && paperSelect.value === '80' ? 'En POS-80-Series y EPSON TM-T20III Receipt se usa ESC/POS directo. Las demás impresoras usan su controlador de Windows.' :
      'Se usará el controlador de Windows. Revisa el tamaño del papel si sobra espacio o se recorta el recibo.';
  }
  auto.onchange=()=>savePreference('autoReceipt',auto.checked?'1':'0');
  mode.onchange=()=>{savePreference('receiptMode',mode.value);describe()};
  mode.value=marketPreferences.get('receiptMode','windows');
  mode.disabled=!marketDevices.desktop;
  let printers = [];
  let printerMessage = '';

  const savePreference = (key, value) => {
    const saved = marketPreferences.set(key, value);
    document.querySelector('#preferenceResult').textContent = saved
      ? 'Preferencias guardadas para esta caja.'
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
      describe();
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
    describe();
    showPrinterStatus();
  });
  paperSelect.value = document.documentElement.dataset.paper;
  paperSelect.addEventListener('change', () => {
    document.documentElement.dataset.paper = paperSelect.value;
    savePreference('paper', paperSelect.value);
    describe();
  });

  document.querySelector('#refreshPrinters').addEventListener('click', loadPrinters);
  document.querySelector('#testPrint').addEventListener('click', () => {
    // Preview only. No sale, number allocation or inventory change is sent to the server.
    const method = document.querySelector('#samplePayment').value;
    const cash = method === 'cash';
    const sample = cash
      ? [['Coca-Cola 500 ml',2,3.50], ['Leche Gloria 390 g',1,4.50], ['Pan francés',10,0.30], ['Arroz Costeño 1 kg',1,5.50]]
      : [['Inca Kola 500 ml',2,3.50], ['Huevos x 6',1,4.80], ['Papas Lay’s 40 g',1,2.50], ['Galletas Oreo',2,1.80]];
    const items = sample.map(([productName,quantity,unitPrice]) =>
      ({ productName, quantity, unitPrice, discount:0, lineTotal:Math.round(unitPrice*quantity*100)/100 }));
    const total = Math.round(items.reduce((sum,item) => sum + item.lineTotal, 0)*100)/100;
    const box = cash ? '01' : '02';
    showReceipt({
      id:cash?151:152, number:'P-'+box+'-TEST', cashier:'Cajero '+box, createdAtUtc:new Date().toISOString(),
      paymentMethod:cash?1:3, cash:cash?total:0, wallet:cash?0:total, walletKind:cash?null:method,
      change:cash?50-total:0, card:0, items, subtotal:total, total
    }, {sample:true});
  });

  if (!marketDevices.desktop) describe();
  else auto.checked=marketPreferences.get('autoReceipt','1')==='1';
  loadPrinters();

})();
