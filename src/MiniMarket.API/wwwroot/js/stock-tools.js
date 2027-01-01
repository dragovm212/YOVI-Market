const stockTools=(()=>{
  const {escapeHtml:esc,money}=marketFormat;
  const $=id=>document.getElementById(id);
  const number=n=>Number(n).toLocaleString('es-PE',{maximumFractionDigits:3});
  const day=d=>d ? d.split('-').reverse().join('/') : 'Sin fecha';
  const date=d=>new Date(d.endsWith('Z')?d:d+'Z').toLocaleString('es-PE',{
    day:'2-digit',month:'short',year:'numeric',hour:'2-digit',minute:'2-digit',timeZone:window.marketTimeZone});
  const table=(head,rows,empty='Sin registros para estos filtros.')=>'<div class="stock-table"><table><thead><tr>'+
    head.map(h=>'<th>'+esc(h)+'</th>').join('')+'</tr></thead><tbody>'+
    (rows.map(r=>'<tr>'+r.map(c=>'<td>'+c+'</td>').join('')+'</tr>').join('')||
      '<tr><td colspan="'+head.length+'">'+esc(empty)+'</td></tr>')+'</tbody></table></div>';
  const normalize=text=>String(text??'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').trim().toLowerCase();
  const title=p=>p.name+' · '+(p.code||'#'+p.id)+' · '+(p.byWeight?'kg':'und.');
  function productLookup(products, list, input) {
    const items=products.map(p=>({p,name:normalize(p.name),label:title(p),codes:[p.code,...(p.presentations||[]).map(v=>v.code)].filter(Boolean).map(normalize)}));
    function update() {
      const term=normalize(input.value);
      list.replaceChildren(...items.filter(x=>!term || x.name.includes(term)||x.codes.some(c=>c.includes(term))).slice(0,80).map(x=>new Option(x.label,x.label)));
    }
    input.addEventListener('input',update);input.addEventListener('focus',()=>{input.select();update()});update();
    return ()=>{
      const value=normalize(input.value);
      if(!value)return;
      const code=items.find(x=>x.codes.includes(value)||normalize(x.label)===value);
      if(code)return code.p;
      let matches=items.filter(x=>x.name===value);
      if(!matches.length)matches=items.filter(x=>x.name.includes(value));
      return matches.length===1?matches[0].p:null;
    };
  }
  const problem=e=>e instanceof TypeError?'No se pudo conectar con la caja principal. Vuelve a intentarlo.':e.message;
  return {$,esc,money,day,date,number,table,title,productLookup,problem};
})();
