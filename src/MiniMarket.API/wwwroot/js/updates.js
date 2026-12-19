(async () => {
  if (!marketDevices.desktop) return;
  const panel = document.querySelector('#updatesPanel');
  const status = document.querySelector('#updateStatus');
  const auto = document.querySelector('#autoUpdates');
  const check = document.querySelector('#checkUpdates');
  try {
    const result = await marketDevices.request('updates.status');
    document.querySelector('#currentVersion').textContent = result.versionLabel;
    auto.checked = result.enabled;
    panel.hidden = false;
    auto.onchange = async () => {
      try { await marketDevices.request('updates.configure', { enabled: auto.checked }); }
      catch (error) { auto.checked = !auto.checked; status.textContent = error.message; }
    };
    check.onclick = async () => {
      check.disabled = true;
      status.textContent = 'Consultando GitHub…';
      try { status.textContent = await marketDevices.request('updates.check', {}, 240000); }
      catch (error) { status.textContent = error.message; }
      finally { check.disabled = false; }
    };
  } catch (error) { status.textContent = error.message; }
})();
