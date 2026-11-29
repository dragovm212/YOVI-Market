(async () => {
  const desktop = window.chrome?.webview;
  if (!desktop) return;

  const section = document.querySelector('#networkSettings');
  const status = document.querySelector('#networkStatus');
  const role = document.querySelector('#networkRole');
  const address = document.querySelector('#primaryAddress');
  const code = document.querySelector('#primaryCode');
  async function request(path = '', data) {
    const response = await fetch('/api/settings/network' + path, data === undefined ? {} : {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(data)
    });
    const result = await response.json().catch(() => ({}));
    if (!response.ok) throw new Error(result.message || 'No se pudo configurar la red.');
    return result;
  }

  try {
    const settings = await request();
    section.hidden = false;
    role.value = settings.role;
    document.querySelector('#networkPrimary').hidden = settings.role !== 'principal';
    document.querySelector('#networkRegister').hidden = settings.role !== 'caja';
    if (settings.role === 'principal') {
      document.querySelector('#networkAddress').textContent = settings.addresses.length
        ? 'Dirección para las cajas: ' + settings.addresses.join(', ')
        : 'Conecta esta PC a una red local para obtener una dirección IPv4.';
    }
    if (settings.role === 'caja') {
      address.value = settings.address ?? '';
      status.textContent = settings.station ? 'Caja asignada: ' + settings.station : 'Caja sin emparejar.';
    }

    async function run(button, operation) {
      button.disabled = true;
      try { await operation(); }
      catch (error) { status.textContent = error.message; }
      finally { button.disabled = false; }
    }
    const save = document.querySelector('#saveNetworkRole');
    save.addEventListener('click', () => run(save, async () => {
      if (role.value === settings.role) return;
      await request('/role', { role: role.value });
      desktop.postMessage('restart');
    }));
    const generator = document.querySelector('#pairingCodeButton');
    generator.addEventListener('click', () => run(generator, async () => {
      const result = await request('/code', {});
      const field = document.querySelector('#pairingCode');
      field.value = result.code;
      field.hidden = false;
      document.querySelector('#pairingCodeLabel').hidden = false;
      field.select();
    }));
    const form = document.querySelector('#networkRegister');
    form.addEventListener('submit', event => {
      event.preventDefault();
      run(form.querySelector('button'), async () => {
        await request('/connect', { address: address.value, code: code.value });
        code.value = '';
        desktop.postMessage('restart');
      });
    });
  } catch (error) {
    section.hidden = false;
    status.textContent = error.message;
  }
})();
