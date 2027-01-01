(() => {
  const {$, money, esc, date, line, edit, start, refresh}=fin;
  let station='', current, user;
  const diff=n=> n===0?'S/ 0.00 · Cuadra':money(Math.abs(n))+(n>0?' de sobrante':' de faltante');
  const table=(headers,rows,numeric)=>rows.length ?
    '<div class="scroll"><table><thead><tr>'+headers.map((h,i)=>'<th class="'+(i>=numeric?'numeric':'')+'">'+esc(h)+'</th>').join('')+
    '</tr></thead><tbody>'+rows.map(r=>'<tr>'+r.map((v,i)=>'<td class="'+(i>=numeric?'numeric':'')+'">'+esc(v)+'</td>').join('')+'</tr>').join('')+
    '</tbody></table></div>':'<p>Aún no hay registros en esta caja.</p>';
  $('switch').onchange=()=>{
    station=$('switch').value;
    history.replaceState(null,'','/register.html?station='+encodeURIComponent(station));
    $('shiftBody').hidden=true;
    refresh();
  };
  function show(data) {
    current=data;
    const {shift, cash, expected, methods:m, movements, history, boxes}=data;
    const local=data.station===user.station;
    $('period').textContent='Caja '+data.station+' · '+(shift?'Turno abierto':'Sin turno abierto');
    $('switchRow').hidden=boxes.length<2;
    $('switch').replaceChildren(...boxes.map(b=>new Option('Caja '+b,b,false,b===data.station)));
    $('state').textContent=shift?'Efectivo esperado':'Turno cerrado';
    $('expected').textContent=shift?money(expected):'Caja cerrada';
    $('operator').textContent=shift?'Abrió '+shift.cashier+' · '+date(shift.openedUtc):
      local?'Indica cuánto efectivo hay en el cajón para comenzar.':'El turno se abre desde la caja correspondiente.';
    $('shiftAction').hidden=!local;
    $('shiftAction').textContent=shift?'Cerrar turno':'Abrir turno';
    $('breakdown').hidden=!shift;
    $('income').hidden=$('withdrawal').hidden=user.cashier || !shift;
    $('expensesLink').hidden=user.cashier;
    $('expensesLink').href='/expenses.html?station='+encodeURIComponent(data.station);
    if(shift) {
      $('cashRows').innerHTML=line('Fondo inicial',money(cash.opening/100))+
        line('Ventas en efectivo',money(cash.cashSales/100))+
        line('Abonos de fiados',money(cash.collections/100))+
        line('Otros ingresos',money(cash.income/100))+
        line('Gastos en efectivo',money(-cash.cashExpenses/100))+
        line('Retiros',money(-cash.withdrawals/100))+
        line('Devoluciones en efectivo',money(-cash.refunds/100))+
        line('Efectivo esperado',money(expected),true);
      $('methods').innerHTML=line('Yape',money(m.yape))+line('Plin',money(m.plin))+
        line('Tarjeta',money(m.card))+line('Ventas al fiado',money(m.credit))+
        (m.legacy?line('Billetera sin identificar',money(m.legacy)):'');
    }
    $('movements').innerHTML=table(['Fecha y hora','Turno','Movimiento','Usuario','Motivo','Importe'],
      movements.map(m=>[date(m.createdUtc),'#'+m.shiftId,m.kind==='income'?'Ingreso':'Retiro',m.cashier,m.reason,
        money(m.amountCents/100*(m.kind==='income'?1:-1))]),5);
    $('history').innerHTML=table(['Cierre','Turno','Abrió','Cerró','Fondo','Esperado','Contado','Diferencia'],
      history.map(h=>[date(h.closedUtc),'#'+h.id,h.cashier,h.closedBy||'—',money(h.opening),money(h.expected),money(h.counted),diff(h.difference)]),4);
    $('shiftBody').hidden=false;
  }
  $('shiftAction').onclick=()=>{
    const {shift,expected,station}=current;
    const close=!!shift, action=close?'Cerrar turno':'Abrir turno';
    const difference=n=>diff((Math.round(n*100)-Math.round(expected*100))/100);
    edit({
      title:action+' · '+station, action,
      info:close?'Efectivo esperado '+money(expected)+'. Cuenta solo el dinero del cajón, incluido el fondo.':'Ingresa el efectivo con el que comienzas a atender.',
      label:close?'Efectivo contado (S/)':'Fondo inicial (S/)',
      preview:close ? n=>'Diferencia '+difference(n):null,
      confirmText:close ? n=>'¿Cerrar el turno de '+station+' con '+money(n)+'? Diferencia '+difference(n)+'.':null,
      save:async amount=>{
        const result=await storeApi('shifts/'+(close?'close':'open'),close?{amount,shiftId:shift.id,expected}:{amount});
        return close?'Turno cerrado. Diferencia '+diff(result.difference)+'.':'Turno abierto con '+money(result.opening)+'.';
      }
    });
  };
  function movement(kind){
    const {shift,station,expected}=current;
    const out=kind==='withdrawal', action=out?'Registrar retiro':'Registrar ingreso';
    const requestId=crypto.randomUUID();
    edit({title:action+' · '+station,action,movement:true,label:'Importe en efectivo (S/)',
      info:out?'Este retiro reduce el efectivo del cajón. Para un gasto del negocio, utiliza Gastos.':
        'Para dinero adicional que entra al cajón, por ejemplo sencillo para dar vuelto.',
      preview:n=>'Efectivo después del movimiento '+money((Math.round(expected*100)+(out?-1:1)*Math.round(n*100))/100),
      confirmText:(n,reason)=>'¿'+action.toLowerCase()+' de '+money(n)+' en '+station+' por «'+reason+'»?',
      save:async (amount,reason)=>{
        await storeApi('shifts/movements',{amount,reason,shiftId:shift.id,kind,requestId});
        return (out?'Retiro':'Ingreso')+' registrado por '+money(amount)+'.';
      }
    });
  }
  $('income').onclick=()=>movement('income');
  $('withdrawal').onclick=()=>movement('withdrawal');
  start(async session=>{
    if(!user)station=session.owner?new URLSearchParams(location.search).get('station')||session.station:session.station;
    user=session;
    $('switch').disabled=true;
    try { show(await storeApi('shifts?station='+encodeURIComponent(station))); }
    finally { $('switch').disabled=false; }
  });
})();
