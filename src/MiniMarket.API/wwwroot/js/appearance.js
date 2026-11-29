(() => {
  const key = 'yovi.appearance';
  const validModes = ['light', 'dark', 'system'];
  const system = matchMedia('(prefers-color-scheme: dark)');

  function readMode() {
    try {
      const saved = localStorage.getItem(key);
      return validModes.includes(saved) ? saved : 'system';
    } catch {
      return 'system';
    }
  }

  let mode = readMode();

  function apply() {
    const dark = mode === 'dark' || (mode === 'system' && system.matches);
    document.documentElement.dataset.appearance = dark ? 'dark' : 'light';
    const selector = document.querySelector('#appearanceMode');
    if (selector) selector.value = mode;
  }

  window.marketAppearance = {
    get mode() { return mode; },
    setMode(value) {
      if (!validModes.includes(value)) return;
      mode = value;
      try { localStorage.setItem(key, value); } catch { /* Apply for this page if storage is unavailable. */ }
      apply();
    }
  };

  system.addEventListener('change', apply);
  window.addEventListener('storage', event => {
    if (event.key === key || event.key === null) {
      mode = readMode();
      apply();
    }
  });
  apply();
})();
