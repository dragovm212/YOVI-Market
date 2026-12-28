(() => {
  const notice = document.querySelector('#deviceNotice');

  function render(kind, status) {
    const indicator = document.querySelector('#' + kind + 'Indicator');
    const previous = indicator.dataset.lastStatus;
    const current = status.state + ':' + status.label;
    indicator.dataset.state = status.state;
    indicator.dataset.lastStatus = current;
    indicator.title = status.detail;
    indicator.setAttribute('aria-label', indicator.dataset.name + ': ' + status.detail);
    indicator.querySelector('span:last-child').textContent = status.label;

    if (previous && previous !== current) {
      const change = indicator.dataset.name + ': ' + status.label + '.';
      notice.textContent = notice.textContent ? notice.textContent + ' ' + change : change;
    }
  }

  async function poll() {
    const desktopOnly = marketDevices.unknown('El navegador no puede verificar los equipos locales.');
    const unknown = error => marketDevices.unknown(error.message);
    const [printer, scanner] = marketDevices.desktop ? await Promise.all([
      marketDevices.getPrinters().then(marketDevices.selectedPrinter).catch(unknown),
      marketDevices.request('devices.scanner').catch(unknown)
    ]) : [desktopOnly, desktopOnly];

    notice.textContent = '';
    render('printer', printer);
    render('scanner', scanner);
    if (marketDevices.desktop) setTimeout(poll, 5000);
  }

  poll();
})();
