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
      document.querySelector('#verifyAddress').hidden = !settings.paired;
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
      const warning = settings.role === 'caja' ? 'Al cambiar el modo, esta PC dejará de usar la base de la principal y perderá el enlace guardado.' :
        settings.role === 'principal' ? 'Las cajas adicionales perderán la conexión con esta PC.' : 'YOVI se reiniciará con el modo elegido.';
      if (!confirm(warning + ' Verifica que no haya cobros pendientes. ¿Continuar?')) return;
      await request('/role', { role: role.value });
      desktop.postMessage('restart');
    }));
    const generator = document.querySelector('#pairingCodeButton');
    const field = document.querySelector('#pairingCode');
    const label = document.querySelector('#pairingCodeLabel');
    const copy = document.querySelector('#copyNetworkCode');
    copy.onclick = async () => {
      field.select();
      try {
        await navigator.clipboard.writeText(field.value);
        status.textContent = 'Código copiado. Pégalo únicamente en el equipo que vas a enlazar.';
      } catch {
        status.textContent = 'El código está seleccionado. Pulsa Ctrl + C para copiarlo.';
      }
    };
    const list = document.querySelector('#stationList');
    const reload = document.querySelector('#refreshStations');
    let expiry;
    function hideCode() {
      clearTimeout(expiry);
      field.value = '';
      copy.hidden = field.hidden = label.hidden = true;
    }
    async function issueCode(station, mobile = false) {
      const result = await request('/code', { station, mobile });
      hideCode();
      label.textContent = (station ? 'Renovar ' + station : mobile ? 'Celular del dueño' : 'Nueva caja') + ' · Un solo uso · Vence en 5 minutos';
      field.value = result.code;
      copy.hidden = field.hidden = label.hidden = false;
      field.select();
      expiry = setTimeout(hideCode, 300000);
      status.textContent = 'El nuevo código sustituye al anterior. Úsalo solo en el equipo indicado.';
    }
    generator.addEventListener('click', () => run(generator, () => issueCode()));
    const phone = document.querySelector('#linkMobile');
    if (settings.canLinkMobile) {
      phone.hidden = false;
      phone.onclick = () => run(phone, () => issueCode(undefined, true));
    }
    function action(text, callback) {
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'button secondary';
      button.textContent = text;
      button.onclick = () => run(button, callback);
      return button;
    }
    function renderStations(stations) {
      list.replaceChildren();
      if (!stations.length) list.textContent = 'Aún no hay equipos vinculados.';
      for (const item of stations) {
        const row = document.createElement('div');
        row.className = 'stationRow';
        const title = document.createElement('strong');
        title.textContent = item.mobile ? 'Celular del dueño · '+item.station : item.station;
        const state = document.createElement('span');
        state.textContent = item.revoked ? 'Acceso retirado' : item.recent ? 'Contacto reciente' :
          item.lastSeen ? 'Último contacto · ' + new Date(item.lastSeen).toLocaleString('es-PE') : 'Sin contacto reciente';
        row.append(title, state, action('Volver a enlazar', async () => {
          if (!confirm('¿Generar un código para ' + item.station + '? Al usarlo se reemplazará su enlace anterior.')) return;
          await issueCode(item.station, !!item.mobile);
        }));
        if (!item.revoked) row.append(action('Retirar acceso', async () => {
          if (!confirm('¿Desconectar ' + item.station + '?' + (item.mobile ? ' El celular perderá acceso al resumen.' : ' Verifica primero los cobros pendientes. El turno quedará como está.'))) return;
          await request('/revoke', { station: item.station, confirmed: true });
          hideCode();
          status.textContent = 'Acceso retirado de ' + item.station + '.';
          renderStations((await request()).stations);
        }));
        list.append(row);
      }
    }
    if (settings.role === 'principal') {
      renderStations(settings.stations);
      reload.onclick = () => run(reload, async () => renderStations((await request()).stations));
    }
    const verify = document.querySelector('#verifyAddress');
    verify.onclick = () => run(verify, async () => {
      status.textContent = 'Verificando la conexión…';
      const result = await request('/test', { address: address.value.trim() });
      address.value = result.address;
      status.textContent = result.station + ' conectada a ' + result.address + ' · ' + result.milliseconds + ' ms';
    });
    const form = document.querySelector('#networkRegister');
    form.addEventListener('submit', event => {
      event.preventDefault();
      if (settings.paired && !confirm('¿Renovar el enlace de ' + settings.station + ' y reiniciar YOVI?')) return;
      run(form.querySelector('button[type="submit"]'), async () => {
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
