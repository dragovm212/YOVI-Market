(() => {
  const bridge = window.chrome?.webview;
  const pending = new Map();

  bridge?.addEventListener('message', event => {
    const callback = pending.get(event.data?.id);
    if (callback) callback(event.data);
  });

  function request(type, data = {}, timeout = 6000) {
    if (!bridge) return Promise.reject(new Error('Disponible en la aplicación de Windows.'));
    return new Promise((resolve, reject) => {
      const id = crypto.randomUUID();
      const timer = setTimeout(() => {
        pending.delete(id);
        reject(new Error('Windows no respondió a tiempo.'));
      }, timeout);
      pending.set(id, result => {
        clearTimeout(timer);
        pending.delete(id);
        if (result.error) reject(new Error(result.error));
        else resolve(result.value);
      });
      bridge.postMessage({ type, id, ...data });
    });
  }

  const unknown = (detail, label = 'No verificado') => ({ state: 'unknown', label, detail });

  function selectedPrinter(result) {
    if (!result.querySucceeded) return unknown(result.message);
    const selection = marketPreferences.get('printer', '');
    const printer = result.printers.find(item => selection ? item.name === selection : item.isDefault);
    if (!printer) {
      return {
        state: selection ? 'error' : 'unknown',
        label: selection ? 'No detectada' : 'Sin predeterminada',
        detail: selection ? 'Windows no encuentra la impresora seleccionada.' : 'Selecciona una impresora en Configuración.'
      };
    }
    return { state: printer.state, label: printer.status, detail: printer.name + ' · ' + printer.status };
  }

  window.marketDevices = {
    desktop: Boolean(bridge),
    request,
    unknown,
    selectedPrinter,
    getPrinters() { return request('devices.printers'); }
  };
})();
