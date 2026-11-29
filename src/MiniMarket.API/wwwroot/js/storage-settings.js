(() => {
  const endpoint = '/api/settings/storage';
  const backupList = document.querySelector('#backupList');
  const restore = document.querySelector('#restoreBackup');
  const status = document.querySelector('#storageStatus');
  const desktop = window.chrome?.webview;

  async function request(path = '', data) {
    const response = await fetch(endpoint + path, data === undefined ? {} : {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(data)
    });
    const result = await response.json().catch(() => ({}));
    if (!response.ok) throw Error(result.detail || result.message || 'No se pudo completar la operación desde esta sesión.');
    return result;
  }

  async function load() {
    const state = await request();
    document.querySelector('#databasePath').textContent = state.databasePath;
    document.querySelector('#backupDirectory').textContent = state.backupDirectory;
    document.querySelector('#secondaryDirectory').textContent = state.secondaryDirectory || 'Desactivada';
    document.querySelector('#pendingStorage').hidden = !state.pending;
    document.querySelector('#pendingMessage').textContent = state.pending
      ? (state.startupWarning || (desktop ? 'Pulsa Reiniciar MiniMarket para aplicar el cambio.' : 'Reinicia la API para aplicar el cambio.')) + ' Destino: ' + state.pending.destination
      : '';
    backupList.replaceChildren(new Option('Selecciona un respaldo', ''));
    for (const backup of state.backups) {
      const date = new Intl.DateTimeFormat('es-PE', { dateStyle: 'short', timeStyle: 'medium' });
      backupList.add(new Option(date.format(new Date(backup.createdAt)) + ' · ' + backup.name, backup.name));
    }
    restore.disabled = true;
    restore.dataset.pending = String(Boolean(state.pending));
  }

  function onClick(button, action) {
    button.addEventListener('click', async () => {
      button.disabled = true;
      try {
        status.textContent = await action() || '';
      } catch (error) {
        status.textContent = error.message;
      } finally {
        button.disabled = button === restore && (!backupList.value || restore.dataset.pending === 'true');
      }
    });
  }

  backupList.addEventListener('change', () => {
    restore.disabled = !backupList.value || restore.dataset.pending === 'true';
  });

  document.querySelectorAll('[data-folder]').forEach(button => onClick(button, async () => {
    status.textContent = 'Selecciona una carpeta en la ventana de Windows.';
    const kind = button.dataset.folder;
    const { path } = await request('/pick', { kind });
    if (!path) return 'Selección cancelada.';
    const result = await request('/folder', { kind, path });
    await load();
    return desktop ? result.message.replace(/(?:Detén y vuelve a ejecutar|Reinicia) la API/, 'Reinicia MiniMarket') : result.message;
  }));

  onClick(document.querySelector('#disableSecondary'), async () => {
    const result = await request('/folder', { kind: 'secondary', path: null });
    await load();
    return desktop ? result.message.replace(/(?:Detén y vuelve a ejecutar|Reinicia) la API/, 'Reinicia MiniMarket') : result.message;
  });

  onClick(document.querySelector('#createBackup'), async () => {
    await request('/backup', {});
    await load();
    return 'Respaldo verificado y guardado.';
  });

  onClick(restore, async () => {
    if (!window.confirm('¿Restaurar esta copia? Los datos posteriores al respaldo quedarán en la base anterior.')) return 'Restauración cancelada.';
    const result = await request('/restore', { name: backupList.value, confirmed: true });
    await load();
    return desktop ? result.message.replace(/(?:Detén y vuelve a ejecutar|Reinicia) la API/, 'Reinicia MiniMarket') : result.message;
  });

  onClick(document.querySelector('#cancelStorage'), async () => {
    await request('/cancel', {});
    await load();
    return 'Cambio pendiente cancelado.';
  });

  const restart = document.querySelector('#restartDesktop');
  if (desktop) {
    restart.hidden = false;
    restart.addEventListener('click', () => desktop.postMessage('restart'));
  }

  async function initializeStorage() {
    if (desktop) {
      const response = await fetch('/api/settings/network');
      const network = response.ok ? await response.json() : null;
      if (network?.role === 'caja') {
        status.closest('section').hidden = true;
        return;
      }
    }
    await load();
  }

  initializeStorage().catch(error => { status.textContent = error.message; });
})();
