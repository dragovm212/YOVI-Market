(async()=>{
  const {$,esc,money,number,table,productLookup,problem}=stockTools;
  const session=await storeSession;
  if(!session || session.cashier)return;
  let parts=[], regular=0, busy=false;
  const note=(t,bad=false)=>{$('feedback').textContent=t;$('feedback').classList.toggle('stock-error',bad)};
  const units=x=>number(x.quantity)+(x.byWeight?' kg':' und.');
  const cents=x=>Math.round(Math.round(x.price*100)*Math.round(x.quantity*1000)/1000);
  const totals=()=>{
    const price=$('price').valueAsNumber;
    const diff=regular-Math.round(price*100);
    $('saving').textContent=!price?'':diff<0?'Supera el precio por separado':'Ahorro '+money(diff/100);
    $('createDeal').disabled=busy||parts.length<2||!price||!$('price').validity.valid||diff<0;
  };
  const draw=()=>{
    $('basket').innerHTML=table(['Producto','Cantidad','Importe',''],parts.map((p,i)=>[esc(p.name),units(p),money(cents(p)/100),
      '<button data-remove="'+i+'" aria-label="Quitar '+esc(p.name)+'">Quitar</button>']),'Agrega al menos dos productos distintos.');
    regular=parts.reduce((a,x)=>a+cents(x),0);
    $('regular').textContent=money(regular/100);totals();
  };
  async function load(){
    const offers=await storeApi('combos');
    $('count').textContent=offers.length;
    $('offers').innerHTML=offers.map(d=>'<article><div class="stock-row"><strong>'+esc(d.name)+'</strong><b>'+money(d.salePrice)+'</b></div>'+
      '<p>'+d.parts.map(p=>units(p)+' de '+esc(p.name)).join(' · ')+'</p><div class="stock-row"><span class="stock-tag '+(!d.stock?'warn':'')+'">'+
      (d.issue?'Revisar precio o productos':d.stock?d.stock+' disponibles':'Sin stock')+'</span><button data-disable="'+d.comboId+'">Desactivar</button></div>'+
      (d.issue?'<p class="stock-error">'+esc(d.issue)+'</p>':'')+'</article>').join('')||'<p class="deal-empty">Todavía no has creado combos.</p>';
  }
  try{
    const products=await storeApi('products');
    const find=productLookup(products,$('partList'),$('part'));
    $('part').oninput=()=>{
      const p=find();
      $('unit').textContent=p?.byWeight?'Kilos':'Unidades';$('units').min=$('units').step=p?.byWeight?'0.001':'1';
      $('partInfo').textContent=p?p.name+' · '+money(p.effectivePrice)+(p.byWeight?' por kg':' por unidad'):'';
    };
    $('addPart').onsubmit=e=>{
      e.preventDefault();if(busy)return;
      const p=find();
      if(!p)return note('Elige un producto del catálogo.',true);
      if(parts.some(x=>x.productId===p.id))return note('Este producto ya está en el combo. Quítalo para cambiar su cantidad.',true);
      if(parts.length>=20)return note('Puedes agregar hasta 20 productos.',true);
      parts.push({productId:p.id,quantity:$('units').valueAsNumber,price:p.effectivePrice,name:p.name,byWeight:p.byWeight});
      $('addPart').reset();$('part').oninput();$('part').focus();note('');draw();
    };
    $('basket').onclick=e=>{if(!busy&&e.target.dataset.remove!=null){parts.splice(+e.target.dataset.remove,1);draw()}};
    $('price').oninput=totals;
    $('createDeal').onclick=async()=>{
      const name=$('dealName').value.trim(), price=$('price').valueAsNumber;
      if(!name){$('dealName').focus();return note('Escribe el nombre del combo.',true)}
      if(busy||!confirm('¿Crear '+name+' por '+money(price)+'? Se podrá vender en todas las cajas.'))return;
      busy=true;totals();
      try{
        await storeApi('combos',{name,price,parts:parts.map(({productId,quantity})=>({productId,quantity})),confirmed:true});
        $('dealName').value=$('price').value='';parts=[];draw();note('Combo creado.');await load();
      }catch(e){note(problem(e),true)}finally{busy=false;totals()}
    };
    $('offers').onclick=async e=>{
      const id=e.target.dataset.disable;
      if(!id||busy||!confirm('¿Desactivar este combo? Los carritos en espera tendrán que quitarlo antes de cobrar.'))return;
      busy=true;
      try{await storeApi('combos/'+id+'/disable',{confirmed:true});await load();note('Combo desactivado.')}
      catch(err){note(problem(err),true)}finally{busy=false;totals()}
    };
    draw();await load();
  }catch(e){note(problem(e),true)}
})();
