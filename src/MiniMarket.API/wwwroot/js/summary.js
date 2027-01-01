(() => {
  const { $, money, esc, date, line, edit, start }=fin;
  const paths=[
    'M3 6h18v13H3z M8 12.5a4 4 0 1 0 8 0 4 4 0 0 0-8 0 M5 9h1 M18 16h1',
    'M5 4h14v16H5z M9 7h6 M12 17h.1 M9 11l3 3 4-4',
    'M4 7h16 M16 3l4 4-4 4 M20 17H4 M8 13l-4 4 4 4',
    'M4 4h16v17l-4-2-4 2-4-2-4 2z M8 9h8 M8 13h6',
    'M3 20h18 M5 15l6-6 4 4 6-9 M15 4h6v6'
  ];
  function metric(i,label,amount,hint) {
    const text=money(amount);
    return '<article class="metric'+(i===4?' highlight':'')+'"><div class="caption"><span class="glyph"><svg aria-hidden="true" viewBox="0 0 24 24"><path d="'+paths[i]+'"/></svg></span>'+
      label+'</div><b class="'+(text.length>11?'long':'')+'">'+text+'</b><small>'+esc(hint)+'</small></article>';
  }
  function group(title,count,rows,empty,link=''){
    return '<section class="fin-panel"><div class="fin-row"><h2>'+title+'</h2><span class="count-badge">'+count+'</span></div>'+
      (rows.join('')||'<p>'+empty+'</p>')+(count>rows.length?'<p>Se muestran '+rows.length+' de '+count+'.</p>':'')+link+'</section>';
  }
  const units=p=>p.stock+(p.byWeight?' kg':' und.');
  const percent=n=>n.toLocaleString('es-PE',{maximumFractionDigits:2})+' %';
  const shortDate=d=>new Date(d+'T12:00:00').toLocaleDateString('es-PE',{day:'2-digit',month:'short'});
  function display(data) {
    const {report:r,boxes,day}=data;
    $('period').textContent='Todas las cajas · '+new Date(day+'T12:00:00').toLocaleDateString('es-PE',{weekday:'long',day:'numeric',month:'long',year:'numeric'});
    $('metrics').innerHTML=metric(0,'Efectivo en caja',data.expected,boxes.length===1?'1 turno abierto':boxes.length+' turnos abiertos')+
      metric(1,'Yape',r.yape,'Cobros de hoy')+metric(2,'Plin',r.plin,'Cobros de hoy')+
      metric(3,'Ventas',r.revenue,r.salesCount===1?'1 venta vigente':r.salesCount+' ventas vigentes')+
      metric(4,'Ganancia neta',r.netProfit,r.linesWithoutCost?'Revisa los costos':'Tras gastos y mermas');
    $('profitRows').innerHTML=line('Ventas con fiados incluidos',money(r.revenue))+line('Costo de lo vendido',money(-r.cost))+
      line('Ganancia bruta',money(r.grossProfit),true)+line('Gastos del negocio',money(-r.expensesTotal))+
      line('Mermas registradas',money(-r.waste))+line('Ganancia neta',money(r.netProfit),true);
    $('costNote').textContent=r.linesWithoutCost?'Hay productos vendidos con costo cero. La ganancia puede estar sobreestimada.':'';
    $('costNote').className='short';
    $('rateInfo').textContent=percent(data.percent)+' de '+money(r.revenue)+' en ventas';
    $('estimate').textContent=money(data.estimate);
    $('changeRate').onclick=()=>edit({
      title:'Porcentaje de referencia',label:'Porcentaje de las ventas (%)',value:data.percent,max:100,action:'Guardar porcentaje',
      info:'Usa un valor de 0 a 100. Se guardará para los próximos días.',
      save:async n=>{const result=await storeApi('owner/rate',{percent:n});return 'Estimación actualizada al '+percent(result.percent)+'.';}
    });
    $('boxList').innerHTML=boxes.map(b=>'<a href="/register.html?station='+encodeURIComponent(b.station)+'">'+esc(b.station)+
      ' · '+esc(b.cashier)+'<strong>'+money(b.expected)+'</strong> →</a>').join('')||'<p>No hay turnos abiertos. Los cierres anteriores se conservan en Caja.</p>';
    $('attention').innerHTML=group('Stock bajo',data.lowCount,data.low.map(p=>line(p.name,units(p))),'Todo está por encima del mínimo.',
      '<a href="/inventory.html">Ver inventario →</a>')+
      group('Vencidos y por vencer',data.datedCount,data.dated.map(p=>line(p.name,p.expiresOn<day?'Vencido':p.expiresOn===day?'Hoy':shortDate(p.expiresOn))),
        'Sin vencidos ni vencimientos en los próximos 14 días.','<a href="/assistant.html#reposicion">Revisar fechas →</a>')+
      group('Ventas en espera',data.holdsCount,data.holds.map(h=>line(h.station+' · '+h.cashier+' · '+date(h.savedUtc),money(h.totalCents/100))),
        'Sin pedidos pendientes.',data.holdsCount?'<p>Cada cajero retoma sus ventas con F4 en su caja.</p>':'');
    $('summaryBody').hidden=false;
  }
  start(async session=>{if(session.owner)display(await storeApi('owner/today'));},true);
})();
