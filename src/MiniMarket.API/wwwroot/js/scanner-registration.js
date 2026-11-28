(async () => {
  if (!marketDevices.desktop) return;
  const controls = document.querySelector('#scannerRegistrationControls');
  const status = document.querySelector('#scannerRegistrationStatus');
  const input = document.querySelector('#scanTestInput');
  const ports = document.querySelector('#scannerPort');
  const buttons = controls.querySelectorAll('button');
  controls.hidden = false;

  const show = result => { status.textContent = result.detail; };
  const failure = error => { status.textContent = error.message; };

  function action(button, handle) {
    button.addEventListener('click', async () => {
      buttons.forEach(item => { item.disabled = true; });
      try { show(await handle()); }
      catch (error) { failure(error); }
      finally { buttons.forEach(item => { item.disabled = false; }); }
    });
  }

  action(document.querySelector('#registerScanner'), () => {
    status.textContent = 'Escanea un código en los próximos 25 segundos. El lector debe enviar Enter al final.';
    input.value = '';
    input.focus();
    return marketDevices.request('devices.register', {}, 28000);
  });
  action(document.querySelector('#registerPort'), () => {
    if (!ports.value) throw new Error('Selecciona un puerto COM.');
    return marketDevices.request('devices.serial', { port: ports.value });
  });
  action(document.querySelector('#clearScanner'), () => marketDevices.request('devices.clear'));

  marketDevices.request('devices.ports').then(items => {
    for (const port of items) ports.add(new Option(port, port));
  }).catch(failure);
  marketDevices.request('devices.scanner').then(show).catch(failure);
})();
