document.querySelector('#importProducts').addEventListener('submit', async event => {
  event.preventDefault();
  const form = event.currentTarget;
  const button = form.querySelector('button');
  const status = document.querySelector('#importStatus');
  button.disabled = true;
  try {
    const response = await fetch('/api/products/import', { method: 'POST', body: new FormData(form) });
    const result = await response.json();
    if (!response.ok) throw new Error(result.message ?? 'No se pudo importar.');
    form.reset();
    status.textContent = 'Productos importados: ' + result.imported;
    await loadProducts();
  } catch (error) { status.textContent = error.message; }
  finally { button.disabled = false; }
});
