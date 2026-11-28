import { useEffect, useState, type FormEvent } from 'react';
import { api, ApiError, type Product, type Sale } from './api';
import { useResource } from './use-resource';
import { Button } from './components/ui/button';
import { Modal } from './components/ui/modal';
import { Notice, Panel, Field } from './components/shared';
import { money, date } from './utils';

type Cart = Record<number, { product: Product; quantity: number }>;
export function Receipt({ sale, close }: { sale: Sale; close: () => void }) {
  return <Modal title="Recibo de venta" onClose={close}>
    <article data-receipt className="grid gap-2 text-sm">
      <h3 className="text-lg font-bold">YOVI Market</h3>{sale.cancelledAtUtc && <p>VENTA ANULADA · {sale.cancellationReason}</p>}<p>{sale.number} · {date(sale.createdAtUtc)}</p>
      {sale.items.map((line, index) => <div key={index} className="flex justify-between gap-2"><span>{line.quantity} × {line.productName}</span><span>{money(line.lineTotal)}</span></div>)}
      <strong>Total {money(sale.total)}</strong><p>Vuelto {money(sale.change)}</p><p>Recibo interno</p>
    </article>
    <Button className="mt-4" data-no-print onClick={() => window.print()}>Imprimir</Button>
  </Modal>;
}

export function Pos() {
  const catalog = useResource<Product[]>('products', [], 3000);
  const [cart, setCart] = useState<Cart>({});
  const [query, setQuery] = useState('');
  const [payment, setPayment] = useState(1);
  const [cash, setCash] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [receipt, setReceipt] = useState<Sale>();
  const lines = Object.values(cart);
  const total = lines.reduce((sum, line) => sum + Math.round(line.product.salePrice * 100) * line.quantity, 0) / 100;
  const changed = lines.some(({ product, quantity }) => !catalog.data.some(item => item.id === product.id && item.stock >= quantity && item.salePrice === product.salePrice));
  const filtered = catalog.data.filter(product => product.stock > 0 && (product.name.toLowerCase().includes(query.toLowerCase()) || product.code?.includes(query)));

  function change(product: Product, step: number) {
    setCart(current => {
      const quantity = (current[product.id]?.quantity ?? 0) + step;
      if (quantity > product.stock) return current;
      const next = { ...current };
      if (quantity <= 0) delete next[product.id];
      else next[product.id] = { product, quantity };
      return next;
    });
  }

  function scan(event: FormEvent) {
    event.preventDefault();
    const exact = filtered.find(product => product.code === query.trim()) ?? (filtered.length === 1 ? filtered[0] : undefined);
    if (exact) { change(exact, 1); setQuery(''); }
  }

  async function charge(event: FormEvent) {
    event.preventDefault();
    if (busy || uncertain || changed || catalog.error || !lines.length) return;
    setBusy(true); setError('');
    try {
      const sale = await api<Sale>('sales', 'POST', { items: lines.map(({ product, quantity }) => ({ productId: product.id, quantity })), paymentMethod: payment, amountReceived: payment === 1 ? Number(cash) : total });
      setReceipt(sale); setCart({}); setCash(''); catalog.reload();
    } catch (failure) {
      const unconfirmed = !(failure instanceof ApiError) || failure.status >= 500;
      setUncertain(unconfirmed);
      setError((failure instanceof Error ? failure.message : 'Cobro sin confirmar.') +
        (unconfirmed ? ' Revisa el historial antes de reintentar.' : ''));
      catalog.reload();
    } finally { setBusy(false); }
  }

  useEffect(() => { document.getElementById('scan')?.focus(); }, []);
  return <>
    <Notice message={catalog.error || error || (changed ? 'Cambió el stock o el precio. Revisa el carrito.' : '')} />
    <div className="grid items-start gap-4 xl:grid-cols-[1fr_360px]">
      <Panel title="Productos disponibles">
        <form onSubmit={scan} className="mb-4 flex gap-2"><input id="scan" aria-label="Buscar producto o escanear código" placeholder="Nombre o código de barras" value={query} onChange={event => setQuery(event.target.value)} className="flex-1" /><Button type="submit">Buscar</Button></form>
        <div className="grid gap-3 sm:grid-cols-2 2xl:grid-cols-3">{filtered.map(product => <button key={product.id} type="button" onClick={() => change(product, 1)} className="rounded-lg border border-border p-3 text-left hover:bg-background">
          <span className="block font-medium">{product.name}</span><span className="block text-xs text-muted-foreground">{product.stock} disponibles</span><strong className="mt-2 block">{money(product.salePrice)}</strong>
        </button>)}</div>
        {!filtered.length && <p className="text-sm text-muted-foreground">{catalog.loading ? 'Cargando catálogo…' : 'Sin productos disponibles.'}</p>}
      </Panel>
      <Panel title="Venta actual">
        {lines.length ? lines.map(({ product, quantity }) => <div key={product.id} className="flex items-center justify-between gap-3 border-b border-border py-2 text-sm">
          <span>{product.name}<br />{money(product.salePrice * quantity)}</span>
          <div className="flex items-center gap-2"><Button variant="outline" aria-label={'Reducir ' + product.name} onClick={() => change(product, -1)}>−</Button>{quantity}<Button variant="outline" aria-label={'Aumentar ' + product.name} onClick={() => change(product, 1)}>+</Button></div>
        </div>) : <p className="text-sm text-muted-foreground">Agrega productos para empezar.</p>}
        <form onSubmit={charge} className="mt-4 grid gap-3"><div className="flex justify-between border-y border-border py-3"><span>Total</span><strong className="text-xl">{money(total)}</strong></div>
          <Field label="Método de pago"><select value={payment} onChange={event => setPayment(Number(event.target.value))}><option value={1}>Efectivo</option><option value={2}>Tarjeta</option><option value={3}>Billetera digital</option></select></Field>
          {payment === 1 && <Field label="Monto recibido"><input type="number" min={total} step="0.01" required value={cash} onChange={event => setCash(event.target.value)} /></Field>}
          {payment === 1 && <p className="text-sm">Vuelto {money(Math.max(0, Number(cash) - total))}</p>}
          <Button type="submit" disabled={busy || uncertain || changed || catalog.loading || Boolean(catalog.error) || !lines.length}>{busy ? 'Guardando…' : 'Cobrar y guardar venta'}</Button>
          <Button variant="outline" disabled={busy} onClick={() => { if (!uncertain || window.confirm('¿Ya verificaste la venta en el historial?')) { setCart({}); setUncertain(false); setError(''); } }}>Vaciar carrito</Button>
        </form>
      </Panel>
    </div>
    {receipt && <Receipt sale={receipt} close={() => setReceipt(undefined)} />}
  </>;
}
