// Shared by the till, management pages and the assistant. StoreAccess enforces permissions on the API.
(() => {
  const host = document.getElementById('app-header');
  const modules = [
    ['pos','Caja'], ['sales','Ventas'], ['index','Productos'], ['inventory','Inventario'],
    ['count','Conteo'], ['purchases','Compras'], ['suppliers','Proveedores'], ['expenses','Gastos'],
    ['debts','Fiados'], ['prices','Precios'], ['statistics','Estadísticas'], ['reports','Reportes'],
    ['operators','Usuarios'], ['assistant','YOVI IA']
  ];
  const storeViews = ['purchases','suppliers','debts','prices','operators'];
  const path = location.pathname.split('/').pop().replace(/\.html$/,'') || 'index';
  const view = new URLSearchParams(location.search).get('view');
  const active = path === 'store' ? (storeViews.includes(view) ? view : 'purchases') : path;
  document.body.dataset.module = active;
  if (path === 'store') {
    const label = modules.find(([key]) => key === active)[1];
    document.getElementById('moduleTitle').textContent = label;
    document.title = 'YOVI Market · ' + label;
  }
  const icon = d => '<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="' + d + '"/></svg>';
  const symbols = {
    pos:icon('M2 3h3l3 13h11l3-10H6 M9 20a1 1 0 1 1-2 0 1 1 0 1 1 2 0 M20 20a1 1 0 1 1-2 0 1 1 0 1 1 2 0'),
    sales:icon('M5 2l3 2 4-2 4 2 3-2v20l-3-2-4 2-4-2-3 2z M9 9h6 M9 13h5'),
    statistics:icon('M3 3v17h18 M7 14l4-5 3 2 6-7 M16 4h4v4'),
    assistant:icon('M12 2c1 6 4 9 10 10-6 1-9 4-10 10-1-6-4-9-10-10 6-1 9-4 10-10z')
  };
  const gear = icon('M10 2h4l.55 2.7 1.8 1 2.6-.8 2 3.4-2 1.9v3.6l2 1.9-2 3.4-2.6-.8-1.8 1L14 22h-4l-.55-2.7-1.8-1-2.6.8-2-3.4 2-1.9v-3.6l-2-1.9 2-3.4 2.6.8 1.8-1z M15.4 12a3.4 3.4 0 1 1-6.8 0 3.4 3.4 0 1 1 6.8 0');
  const key = icon('M10 14a5.5 5.5 0 1 0-1.4-1.4L2 19v3h4v-3h3v-3z M15 8h.01');
  const lock = icon('M5 10h14v11H5z M8 10V7a4 4 0 0 1 8 0v3 M12 15v2');
  const arrow = icon('M9 5l7 7-7 7');
  host.innerHTML =
    '<a class="marketHome" href="/pos.html" aria-label="Ir a caja"><img alt="YOVI Market" src="/yovi-logo.png"></a>' +
    '<div class="moduleRail"><button class="railBack" aria-label="Pestañas anteriores">'+arrow+'</button>' +
    '<nav id="navigation" aria-label="Secciones de YOVI Market"></nav>' +
    '<button class="railNext" aria-label="Pestañas siguientes">'+arrow+'</button></div>' +
    '<div class="marketTools"><span class="marketIdentity"><b id="username"></b><span class="pos-local" id="station"></span></span>' +
    '<time class="clock"></time>' +
    (active === 'pos' ? '<button id="changeKey" title="Cambiar mi clave" aria-label="Cambiar mi clave">'+key+'</button>' : '') +
    '<a href="/settings.html" title="Configuración" aria-label="Configuración" id="settingsGear" hidden>'+gear+'</a>' +
    '<button id="lock" title="Bloquear caja" aria-label="Bloquear caja">'+lock+'</button></div>';
  const nav = host.querySelector('nav');
  const rail = nav.parentElement;
  const prev = rail.querySelector('.railBack'), next = rail.querySelector('.railNext');
  function arrows() {
    prev.disabled = nav.scrollLeft < 2;
    next.disabled = nav.scrollWidth - nav.scrollLeft - nav.clientWidth < 2;
  }
  function fit() {
    rail.classList.toggle('overflowing',nav.scrollWidth > rail.clientWidth + 1);
    const here = nav.querySelector('[aria-current]');
    if (here) {
      const a = here.getBoundingClientRect(), r = nav.getBoundingClientRect();
      if (a.left < r.left || a.right > r.right) nav.scrollLeft += a.left-r.left - (r.width-a.width)/2;
    }
    arrows();
  }
  prev.onclick = () => nav.scrollBy({left:-nav.clientWidth*.8, behavior:'smooth'});
  next.onclick = () => nav.scrollBy({left:nav.clientWidth*.8, behavior:'smooth'});
  nav.addEventListener('scroll',arrows);
  nav.addEventListener('wheel',e => {
    if (!rail.classList.contains('overflowing') || Math.abs(e.deltaX) > Math.abs(e.deltaY) || e.ctrlKey) return;
    const before=nav.scrollLeft;
    nav.scrollLeft+=e.deltaY;
    if (before!==nav.scrollLeft) e.preventDefault();
  },{passive:false});
  host.querySelector('#lock').onclick=async()=>{
    try { await storeApi('session/logout',{}); } finally { requestLogin(); }
  };
  window.storeSession = storeApi('session').then(session => {
    if (!session.name) { requestLogin(); return null; }
    // The PC that records the sale also determines the business day on paired registers.
    if (session.timeZone) {
      try { window.marketTimeZone = new Intl.DateTimeFormat('es-PE', {timeZone:session.timeZone}).resolvedOptions().timeZone; }
      catch { /* A custom Windows time zone may be unknown to this WebView. */ }
    }
    const settings = !session.cashier || session.station !== 'P0001';
    const allowed = modules.filter(([k])=> !session.cashier || k==='pos' || k==='sales');
    if (!allowed.some(([k])=>k===active) && !(settings && active==='settings')) {
      location.replace('/pos.html'); return null;
    }
    for (const [k,label] of allowed) {
      const a = document.createElement('a');
      a.href = storeViews.includes(k) ? '/store.html?view='+k : k==='index' ? '/' : '/'+k+'.html';
      a.dataset.module=k;
      if(symbols[k])a.innerHTML=symbols[k];
      a.append(label);
      if (k===active) a.setAttribute('aria-current','page');
      nav.append(a);
    }
    const config=host.querySelector('#settingsGear');
    config.hidden=!settings;
    if (active==='settings') config.setAttribute('aria-current','page');
    host.querySelector('#username').textContent=session.name;
    host.querySelector('#station').textContent='Caja '+session.station;
    host.querySelector('#lock').title='Bloquear · '+session.name+' · '+session.station;
    const clock=host.querySelector('time');
    const tick=()=>clock.textContent=new Date().toLocaleTimeString('es-PE',{hourCycle:'h23',timeZone:window.marketTimeZone});
    tick(); setInterval(tick,1000);
    new ResizeObserver(fit).observe(rail);
    document.fonts.ready.then(fit);
    fit();
    return session;
  }).catch(()=>{ host.querySelector('#station').textContent='Sin conexión'; return null; });
  addEventListener('pageshow',e=>{ if(e.persisted) location.reload(); });
})();
