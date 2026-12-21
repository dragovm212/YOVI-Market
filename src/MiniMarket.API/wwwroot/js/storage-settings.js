(() => {
  const endpoint = '/api/settings/storage';
  const backupList = document.querySelector('#backupList');
  const restore = document.querySelector('#restoreBackup');
  const status = document.querySelector('#storageStatus');
  const verify = document.querySelector('#verifyBackup');
  const date = new Intl.DateTimeFormat('es-PE', { dateStyle: 'short', timeStyle: 'medium' });
  function size(bytes) {
    if (bytes == null) return 'Sin datos';
    let unit = 0;
    while (bytes >= 1024 && unit < 4) { bytes /= 1024; unit++; }
    return bytes.toLocaleString('es-PE', { maximumFractionDigits: 1 }) + ' ' + ['B','KB','MB','GB','TB'][unit];
  }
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
    document.querySelector('#databaseSize').textContent = size(state.databaseBytes);
    document.querySelector('#backupSize').textContent = size(state.backupBytes) + ' · ' + state.backups.length + ' copias';
    document.querySelector('#freeSpace').textContent = size(state.dbFree);
    document.querySelector('#lastBackup').textContent = state.lastBackup ? date.format(new Date(state.lastBackup)) : 'Sin respaldo';
    const warnings = [];
    if (state.lowSpace) warnings.push('Poco espacio para guardar datos o respaldos. Revisa las unidades antes de continuar.');
    if (state.overdue) warnings.push('Falta una copia reciente. Usa «Hacer respaldo ahora».');
    if (state.secondaryMissing) warnings.push('El último respaldo no aparece en la segunda carpeta. Comprueba que esté conectada.');
    const health = document.querySelector('#storageHealth');
    health.dataset.warning = String(warnings.length > 0);
    health.textContent = warnings.join(' ') || 'Respaldo automático cada ' + state.intervalHours + ' h con YOVI abierto. Se conservan las últimas ' + state.keepLast + ' copias automáticas y manuales en la carpeta principal.';
    backupList.replaceChildren(new Option('Selecciona un respaldo', ''));
    for (const backup of state.backups) {
      backupList.add(new Option(date.format(new Date(backup.createdAt)) + ' · ' + size(backup.bytes), backup.name));
    }
    verify.disabled = restore.disabled = true;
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
        button.disabled = button === restore && (!backupList.value || restore.dataset.pending === 'true') || button === verify && !backupList.value;
      }
    });
  }

  backupList.addEventListener('change', () => {
    status.textContent = '';
    verify.disabled = !backupList.value;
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
    status.textContent = 'Guardando y verificando la copia…';
    try { await request('/backup', {}); }
    catch (error) { await load().catch(() => {}); throw error; }
    await load();
    return 'Respaldo verificado y guardado.';
  });

  onClick(verify, async () => {
    backupList.disabled = restore.disabled = true;
    status.textContent = 'Revisando el respaldo sin cambiar los datos…';
    try { return (await request('/verify', { name: backupList.value })).message; }
    finally {
      backupList.disabled = false;
      restore.disabled = !backupList.value || restore.dataset.pending === 'true';
    }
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
