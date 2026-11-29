import { StrictMode, useEffect, useState, type FormEvent } from 'react';
import { createRoot } from 'react-dom/client';
import { motion, MotionConfig } from 'framer-motion';
import { Bar, BarChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { api, type Expense, type Movement, type Product, type Sale } from './api';
import { Button } from './components/ui/button';
import { Modal } from './components/ui/modal';
import { Field, Notice, Panel, Table } from './components/shared';
import { Pos, Receipt } from './pos';
import { date, money, today } from './utils';
import { useResource } from './use-resource';
import './theme.css';

const navigation = [
  ['inicio', 'Inicio'], ['caja', 'Punto de venta'], ['productos', 'Productos'],
  ['inventario', 'Inventario'], ['ventas', 'Historial de ventas'], ['gastos', 'Gastos'],
  ['reportes', 'Reportes'], ['ajustes', 'Configuración'],
] as const;
type Page = typeof navigation[number][0];
const legacy = { ajustes: '/settings.html' };
const files = { sales: 'Ventas', inventory: 'Inventario', expenses: 'Gastos' };
const getPage = () => navigation.find(([key]) => location.hash === '#' + key)?.[0] ?? 'caja';
const paymentOptions = <><option value={1}>Efectivo</option><option value={2}>Tarjeta</option><option value={3}>Billetera digital</option></>;

function Dashboard() {
  const timestamp = today();
  const sales = useResource<Sale[]>('sales/period?from=' + timestamp + '&to=' + timestamp, [], 10000);
  const products = useResource<Product[]>('products', [], 10000);
  const low = products.data.filter(product => product.stock <= product.minimumStock);
  const totals = new Map<string, number>();
  for (const sale of sales.data)
    for (const item of sale.items) totals.set(item.productName, (totals.get(item.productName) ?? 0) + item.quantity);
  const ranking = [...totals].sort((a, b) => b[1] - a[1]).slice(0, 6).map(([name, units]) => ({ name, units }));
  return <>
    <Notice message={sales.error || products.error} />
    <div className="grid gap-3 sm:grid-cols-3">
      <Panel title="Ventas de hoy"><strong className="text-3xl">{sales.loading || sales.error ? '—' : money(sales.data.reduce((sum, sale) => sum + sale.total, 0))}</strong></Panel>
      <Panel title="Operaciones"><strong className="text-3xl">{sales.loading || sales.error ? '—' : sales.data.length}</strong></Panel>
      <Panel title="Stock bajo"><strong className="text-3xl">{products.loading || products.error ? '—' : low.length}</strong></Panel>
    </div>
    <div className="mt-4 grid gap-4 lg:grid-cols-2">
      <Panel title="Productos más vendidos hoy">
        {ranking.length ? <div className="h-64"><ResponsiveContainer width="100%" height="100%"><BarChart data={ranking} layout="vertical" margin={{ left: 12, right: 15 }}>
          <XAxis type="number" allowDecimals={false} stroke="var(--muted-foreground)" /><YAxis type="category" dataKey="name" width={110} stroke="var(--muted-foreground)" /><Tooltip contentStyle={{background:'var(--card)', color:'var(--foreground)'}} /><Bar dataKey="units" name="Unidades" fill="var(--primary)" isAnimationActive={false} />
        </BarChart></ResponsiveContainer></div> : <p className="text-sm text-muted-foreground">Sin ventas para este día.</p>}
      </Panel>
      <Panel title="Productos por reponer"><Table headings={['Producto','Disponible','Mínimo']} rows={low.map(p => ({id:p.id,cells:[p.name,p.stock,p.minimumStock]}))} /></Panel>
    </div>
  </>;
}

function Products() {
  const catalog = useResource<Product[]>('products', []);
  const [editing, setEditing] = useState<Partial<Product>>();
  const [search, setSearch] = useState('');
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true); setNote('');
    const data = new FormData(event.currentTarget);
    const request = {name:String(data.get('name')).trim(),code:String(data.get('code')).trim() || null,salePrice:Number(data.get('salePrice')),purchaseCost:Number(data.get('purchaseCost')),stock:Number(data.get('stock')),minimumStock:Number(data.get('minimumStock'))};
    try {
      await api('products' + (editing?.id ? '/' + editing.id : ''), editing?.id ? 'PUT' : 'POST', request);
      setEditing(undefined); catalog.reload();
    } catch (error) { setNote(String(error instanceof Error ? error.message : error)); }
    finally { setBusy(false); }
  }
  async function importExcel(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    setBusy(true); setNote('');
    try {
      const response = await fetch('/api/products/import', { method: 'POST', body: new FormData(form) });
      const result = await response.json();
      if (!response.ok) throw new Error(result.message ?? 'No se pudo importar.');
      setNote('Productos importados: ' + result.imported);
      form.reset(); catalog.reload();
    } catch (error) { setNote(error instanceof Error ? error.message : 'No se pudo importar.'); }
    finally { setBusy(false); }
  }
  async function deactivate(product: Product) {
    if (!window.confirm('¿Desactivar ' + product.name + '?')) return;
    try { await api('products/' + product.id, 'DELETE'); catalog.reload(); }
    catch (error) { setNote(error instanceof Error ? error.message : 'No se pudo desactivar.'); }
  }
  return <Panel title="Catálogo">
    <Notice message={catalog.error || (editing ? '' : note)} />
    <div className="mb-4 flex flex-wrap gap-3"><input aria-label="Buscar en catálogo" placeholder="Buscar por nombre o código" value={search} onChange={e => setSearch(e.target.value)} /><Button onClick={() => {setEditing({});setNote('');}}>Nuevo producto</Button></div>
    <form onSubmit={importExcel} className="mb-4 flex flex-wrap items-end gap-3">
      <a href="/api/products/import-template.xlsx" className="text-sm underline" download>Descargar plantilla</a>
      <Field label="Importar productos"><input type="file" name="file" accept=".xlsx" required /></Field>
      <Button type="submit" disabled={busy}>Importar Excel</Button>
    </form>
    <Table headings={['Producto','Código','Precio','Stock','Acciones']} rows={catalog.data.filter(p => (p.name + ' ' + (p.code ?? '')).toLowerCase().includes(search.toLowerCase())).map(p => ({id:p.id,cells:[p.name,p.code ?? '—',money(p.salePrice),p.stock,<div className="flex flex-wrap gap-2"><Button variant="outline" onClick={() => {setEditing(p);setNote('');}}>Editar</Button><Button variant="outline" onClick={() => void deactivate(p)}>Desactivar</Button></div>]}))} />
    {editing && <Modal title={editing.id ? 'Editar producto' : 'Nuevo producto'} onClose={() => {if (!busy) setEditing(undefined);}}>
      <Notice message={note} /><form onSubmit={save} className="grid gap-3">
        <Field label="Nombre"><input name="name" required maxLength={160} defaultValue={editing.name} /></Field><Field label="Código de barras"><input name="code" maxLength={80} defaultValue={editing.code ?? ''} /></Field>
        <div className="grid grid-cols-2 gap-3">
          <Field label="Precio"><input name="salePrice" type="number" required min="0" step=".01" defaultValue={editing.salePrice ?? 0} /></Field><Field label="Costo"><input name="purchaseCost" type="number" required min="0" step=".01" defaultValue={editing.purchaseCost ?? 0} /></Field>
          <Field label="Stock"><input name="stock" type="number" required min="0" defaultValue={editing.stock ?? 0} /></Field><Field label="Stock mínimo"><input name="minimumStock" type="number" required min="0" defaultValue={editing.minimumStock ?? 0} /></Field>
        </div><Button type="submit" disabled={busy}>Guardar producto</Button>
      </form>
    </Modal>}
  </Panel>;
}

function Inventory() {
  const catalog = useResource<Product[]>('products', []);
  const movements = useResource<Movement[]>('inventory/movements', []);
  const [note,setNote] = useState('');
  const [busy,setBusy] = useState(false);
  async function adjust(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const data = new FormData(form);
    setBusy(true); setNote('');
    try {
      await api('inventory/products/' + data.get('product') + '/adjustments', 'POST', {quantityChange:Number(data.get('quantity')), reason:data.get('reason')});
      form.reset(); movements.reload(); catalog.reload();
    } catch (error) { setNote(error instanceof Error ? error.message : 'No se pudo ajustar el stock.'); }
    finally { setBusy(false); }
  }
  return <div className="grid gap-4">
    <Panel title="Ajustar existencias"><Notice message={note || catalog.error} /><form className="flex flex-wrap items-end gap-3" onSubmit={adjust}>
      <Field label="Producto"><select required name="product"><option value="">Selecciona</option>{catalog.data.map(p => <option key={p.id} value={p.id}>{p.name} ({p.stock})</option>)}</select></Field>
      <Field label="Variación de unidades"><input required name="quantity" type="number" step="1" placeholder="Ej. 5 o −2" /></Field><Field label="Motivo"><input required name="reason" maxLength={240} /></Field><Button type="submit" disabled={busy}>Guardar ajuste</Button>
    </form></Panel>
    <Panel title="Movimientos"><Notice message={movements.error} /><Table headings={['Fecha','Producto','Unidades','Motivo']} rows={movements.data.map(m => ({id:m.id,cells:[date(m.createdAtUtc),m.productName,m.quantityChange,m.reason]}))} /></Panel>
  </div>;
}

interface Closing { date: string; expected: number; counted: number | null; difference: number | null }
function CashClose() {
  const closing = useResource<Closing | null>('cash-closing', null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const counted = Number(new FormData(event.currentTarget).get('counted'));
    if (!window.confirm('¿Registrar el cierre de caja de hoy?')) return;
    setBusy(true); setError('');
    try { await api('cash-closing', 'POST', { counted }); closing.reload(); }
    catch (failure) { setError(failure instanceof Error ? failure.message : 'No se pudo registrar el cierre.'); }
    finally { setBusy(false); }
  }
  return <Panel title="Cierre de caja"><Notice message={error || closing.error} />
    {closing.data && <div className="grid gap-3">
      <p>Fecha en Lima: {closing.data.date}</p><p>Efectivo de ventas: <strong>{money(closing.data.expected)}</strong></p>
      {closing.data.counted !== null ? <p>Contado: {money(closing.data.counted)} · Diferencia: {money(closing.data.difference ?? 0)}</p> :
        <form onSubmit={save} className="flex flex-wrap items-end gap-3"><Field label="Efectivo contado"><input name="counted" type="number" min="0" max="1000000" step=".01" required /></Field><Button type="submit" disabled={busy}>Registrar cierre</Button></form>}
      <p className="text-sm text-muted-foreground">Compara el efectivo contado con las ventas del día. Registra el cierre al terminar de vender.</p>
    </div>}
  </Panel>;
}
function Sales() {
  const history = useResource<Sale[]>('sales', [], 5000);
  const [receipt, setReceipt] = useState<Sale>();
  const [failure, setFailure] = useState('');
  const [busy, setBusy] = useState(false);
  async function cancel(sale: Sale) {
    const reason = window.prompt('Motivo de anulación. Se devolverá todo el stock de la venta.');
    if (!reason?.trim() || !window.confirm('¿Confirmas la anulación completa?')) return;
    setBusy(true); setFailure('');
    try { await api('sales/' + sale.id + '/cancel', 'POST', { reason }); history.reload(); }
    catch (error) { setFailure(error instanceof Error ? error.message : 'No se pudo anular la venta.'); }
    finally { setBusy(false); }
  }
  return <div className="grid gap-4"><CashClose /><Panel title="Ventas recientes"><Notice message={history.error || failure} />
    <Table headings={['Número','Fecha','Importe','Estado','Acciones']} rows={history.data.map(sale => ({id:sale.id,cells:[sale.number,date(sale.createdAtUtc),money(sale.total),sale.cancelledAtUtc ? 'Anulada' : 'Registrada',<div className="flex gap-2"><Button variant="outline" onClick={() => setReceipt(sale)}>Ver recibo</Button>{!sale.cancelledAtUtc && <Button variant="outline" disabled={busy} onClick={() => void cancel(sale)}>Anular</Button>}</div>]}))} />
    {receipt && <Receipt sale={receipt} close={() => setReceipt(undefined)} />}
  </Panel></div>;
}

function Expenses() {
  const expenses = useResource<Expense[]>('expenses/period', []);
  const [note,setNote] = useState('');
  const [busy,setBusy] = useState(false);
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const data = new FormData(form);
    setBusy(true); setNote('');
    try {
      await api('expenses', 'POST', {description:data.get('description'),category:data.get('category'),amount:Number(data.get('amount')),paymentMethod:Number(data.get('payment')),note:null});
      form.reset(); expenses.reload();
    } catch (error) {setNote(error instanceof Error ? error.message : 'No se pudo guardar el gasto.');}
    finally {setBusy(false);}
  }
  return <div className="grid gap-4">
    <Panel title="Registrar gasto"><Notice message={note} /><form className="flex flex-wrap items-end gap-3" onSubmit={save}>
      <Field label="Descripción"><input name="description" required maxLength={160} /></Field><Field label="Categoría"><input name="category" required maxLength={80} /></Field>
      <Field label="Monto"><input name="amount" required type="number" min=".01" step=".01" /></Field><Field label="Pago"><select name="payment">{paymentOptions}</select></Field><Button type="submit" disabled={busy}>Guardar gasto</Button>
    </form></Panel>
    <Panel title="Gastos registrados"><Notice message={expenses.error} /><Table headings={['Fecha','Descripción','Categoría','Monto']} rows={expenses.data.map(e => ({id:e.id,cells:[date(e.createdAtUtc),e.description,e.category,money(e.amount)]}))} /></Panel>
  </div>;
}

function Reports() {
  const [from, setFrom] = useState(today);
  const [to, setTo] = useState(today);
  const period = new URLSearchParams({ from, to }).toString();
  const summary = useResource<{salesCount:number;revenue:number;expensesTotal:number;netProfit:number}>('reports/summary?' + period, {salesCount:0,revenue:0,expensesTotal:0,netProfit:0});
  return <Panel title="Reportes del periodo">
    <div className="mb-4 flex flex-wrap gap-3"><Field label="Desde"><input type="date" value={from} onChange={event => setFrom(event.target.value)} /></Field><Field label="Hasta"><input type="date" value={to} onChange={event => setTo(event.target.value)} /></Field></div>
    <Notice message={summary.error} />
    {!summary.loading && !summary.error && <div className="mb-5 grid gap-3 sm:grid-cols-3"><Panel title="Ingresos">{money(summary.data.revenue)}</Panel><Panel title="Gastos">{money(summary.data.expensesTotal)}</Panel><Panel title="Utilidad estimada">{money(summary.data.netProfit)}</Panel></div>}
    <div className="flex flex-wrap gap-3">{Object.entries(files).map(([name,label]) => <a key={name} className="rounded-lg border border-border px-3 py-2 text-sm font-medium" href={'/api/reports/' + name + '.xlsx' + (name === 'inventory' ? '' : '?' + period)} download>{label} en Excel</a>)}</div>
  </Panel>;
}

function App() {
  const [page, setPage] = useState<Page>(getPage);
  const [mode,setMode] = useState(() => localStorage.getItem('yovi.appearance') || 'system');
  useEffect(() => {
    const changed = () => setPage(getPage());
    window.addEventListener('hashchange',changed);
    return () => window.removeEventListener('hashchange',changed);
  },[]);
  useEffect(() => {
    const system = matchMedia('(prefers-color-scheme: dark)');
    const apply = () => { document.documentElement.dataset.theme = mode === 'dark' || (mode === 'system' && system.matches) ? 'dark' : 'light'; };
    localStorage.setItem('yovi.appearance',mode);
    apply(); system.addEventListener('change',apply);
    return () => system.removeEventListener('change',apply);
  },[mode]);
  const title = navigation.find(([key]) => key === page)?.[1];
  const pages = {inicio:Dashboard,caja:Pos,productos:Products,inventario:Inventory,ventas:Sales,gastos:Expenses,reportes:Reports,ajustes:() => <Panel title="Ajustes del sistema"><a className="underline" href={legacy.ajustes}>Abrir configuración de escritorio</a></Panel>};
  const Screen = pages[page];
  return <MotionConfig reducedMotion="user">
    <div className="min-h-screen md:grid md:grid-cols-[210px_1fr]">
      <aside className="bg-[#101725] px-3 py-4 text-white">
        <a href="#caja" className="mb-6 flex items-center gap-2"><img src={'/yovi-logo.png'} alt="" className="h-12 w-14 object-contain" /><span className="font-semibold">YOVI Market</span></a>
        <nav aria-label="Módulos" className="flex gap-1 overflow-auto md:grid">{navigation.map(([key,label]) => <a key={key} href={'#'+key} aria-current={page === key ? 'page' : undefined} className={'whitespace-nowrap rounded-lg px-3 py-2 text-sm ' + (page === key ? 'bg-white font-semibold text-[#101725]' : 'hover:bg-white/15')}>{label}</a>)}</nav>
      </aside>
      <main className="min-w-0">
        <header className="flex flex-wrap items-center justify-between gap-3 border-b border-border bg-card px-5 py-4"><h1 className="text-2xl font-semibold tracking-tight">{title}</h1><div className="flex items-center gap-3"><a className="text-sm underline" href="/pos.html">Caja clásica</a><select aria-label="Tema de interfaz" value={mode} onChange={event => setMode(event.target.value)}><option value="system">Automático</option><option value="light">Claro</option><option value="dark">Oscuro</option></select></div></header>
        <motion.div key={page} initial={{opacity:0}} animate={{opacity:1}} transition={{duration:.17}} className="mx-auto max-w-[1500px] p-4 sm:p-6"><Screen /></motion.div>
      </main>
    </div>
  </MotionConfig>;
}

createRoot(document.getElementById('root')!).render(<StrictMode><App /></StrictMode>);
