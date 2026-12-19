(async()=>{
 const $=id=>document.getElementById(id),esc=marketFormat.escapeHtml;
 const session=await storeSession;
 if(!session||session.cashier)return;
 let catalog=[],draft=[],image=null,enabled=false,busy=false,approved=null,ready=false;
 const norm=s=>String(s||'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').trim().toLowerCase().replace(/\s+/g,' ');
 const delivery=()=>$('mode').value==='delivery';
 const product=row=>catalog.find(p=>String(p.id)===row.id);
 const status=(s,warn=false)=>{$('status').textContent=s;$('status').classList.toggle('warn',warn)};
 const qty=n=>Number(n.toFixed(3));
 function controls(){
   $('save').disabled=!ready||busy||!draft.length;
   $('read').disabled=busy||!enabled||!$('send').checked||(!image&&!$('note').value.trim());
   $('local').disabled=!!image||busy||!$('note').value.trim();
   $('send').disabled=!enabled||busy;
   $('draft').inert=$('mode').disabled=$('upload').disabled=$('reload').disabled=$('add').disabled=busy;
   $('note').disabled=busy;
   $('crop').inert=busy;
 }
 function clearConsent(){$('send').checked=false;controls()}
 $('send').onchange=controls;$('note').oninput=clearConsent;
 function crop(){
   const canvas=$('picture'),top=+$('cutTop').value/100,bottom=+$('cutBottom').value/100;
   if(top+bottom>.94){$('cutBottom').value=Math.floor(94-top*100);return crop()}
   const height=Math.max(1,Math.round(image.height*(1-top-bottom)));
   const scale=Math.min(1,2100/Math.max(image.width,height));
   canvas.width=Math.max(1,Math.round(image.width*scale));canvas.height=Math.max(1,Math.round(height*scale));
   const ctx=canvas.getContext('2d');
   ctx.fillStyle='#fff';ctx.fillRect(0,0,canvas.width,canvas.height);
   ctx.drawImage(image,0,Math.round(image.height*top),image.width,height,0,0,canvas.width,canvas.height);
   clearConsent();
 }
 $('cutTop').oninput=$('cutBottom').oninput=crop;
 function clearPhoto(){
   image?.close();image=null;$('upload').value='';$('picture').width=1;
   $('crop').hidden=$('picture').hidden=true;$('noteLabel').hidden=$('local').hidden=false;
   clearConsent();
 }
 $('clearPhoto').onclick=clearPhoto;
 $('upload').onchange=async()=>{
   const file=$('upload').files[0];if(!file)return clearPhoto();
   busy=true;clearConsent();
   try{
     if(file.size>16*1024*1024||!['image/jpeg','image/png','image/webp'].includes(file.type))throw Error();
     const next=await createImageBitmap(file);
     image?.close();image=next;$('cutTop').value=$('cutBottom').value=0;
     $('crop').hidden=$('picture').hidden=false;$('noteLabel').hidden=$('local').hidden=true;
     crop();status('Revisa el recorte antes de enviar la foto.');
   }catch{clearPhoto();status('Elige una foto JPG, PNG o WebP de hasta 16 MB.',true)}
   finally{busy=false;controls()}
 };
 function suggest(raw={}){
   const name=String(raw.name||'').trim(),code=String(raw.code||'').trim();
   const matches=catalog.filter(p=>norm(name)&&norm(p.name)===norm(name)||p.code&&[code,name].some(c=>norm(c)===norm(p.code)));
   const hit=matches.length===1?matches[0]:null;
   const unit=raw.unit|| (hit?.byWeight?'kg':'und');
   return {name,code,raw:name,unit,reading:raw.unitCost,quantity:raw.quantity??'',id:hit&&hit.byWeight===(unit==='kg')?String(hit.id):'',
      cost:raw.unitCost??'',price:'',minimum:0,category:''};
 }
 function rowHTML(r,i){
   const terms=norm(r.raw).split(' ').filter(w=>w.length>2);
   const near=p=>terms.some(w=>norm(p.name).includes(w));
   const possible=catalog.filter(near),others=catalog.filter(p=>!near(p));
   const options=arr=>arr.map(p=>'<option value="'+p.id+'" '+(r.id===String(p.id)?'selected':'')+'>'+esc(p.name)+(p.code?' · '+esc(p.code):'')+(p.byWeight?' · kg':'')+'</option>').join('');
   const field=(key,label,type='text',max=160)=>'<label>'+label+'<input data-field="'+key+'" type="'+type+'" maxlength="'+max+'" '+(type==='number'?'min="0" step="any"':'')+' value="'+esc(r[key])+'"></label>';
   return '<article class="countRow" data-row="'+i+'"><div class="flex"><div class="desc"><b>'+(i+1)+'. '+esc(r.raw||'Producto manual')+'</b>'+(r.reading!=null?' <small>· Costo leído S/ '+esc(r.reading)+'</small>':'')+'</div><button class="plain removeRow">Quitar</button></div>'+
   '<div class="lineFields"><label>Producto del catálogo<select data-field="id"><option value="">Selecciona un producto</option><option value="new" '+(r.id==='new'?'selected':'')+'>＋ Crear producto</option>'+
   (possible.length?'<optgroup label="Posibles coincidencias">'+options(possible)+'</optgroup>':'')+options(others)+'</select></label>'+
   field('quantity',delivery()?'Recibido':'Contado','number')+'<label>Unidad<select data-field="unit" '+(r.id!=='new'?'disabled':'')+'><option value="und">Und.</option><option value="kg" '+(r.unit==='kg'?'selected':'')+'>Kg</option></select></label></div>'+
   (r.id==='new'?'<div class="newFields">'+field('name','Nombre y presentación')+field('code','Código opcional','text',80)+field('category','Categoría','text',40)+field('cost','Costo unitario S/','number')+field('price','Precio venta S/','number')+field('minimum','Stock mínimo','number')+'</div>':'')+
   '<output></output></article>';
 }
 function check(r){
   const p=product(r),create=r.id==='new';
   if(!p&&!create)return 'Elige el producto o selecciona Crear producto.';
   if(p && p.byWeight!==(r.unit==='kg'))return 'La unidad cambió. Vuelve a seleccionar el producto.';
   if(create){
     if(!r.name.trim()||r.name.length>160||r.code.length>80)return 'Verifica el nombre y el código.';
     if(catalog.some(p=>norm(p.name)===norm(r.name)||r.code&&norm(p.code)===norm(r.code)))return 'El nombre o el código ya existe en el catálogo.';
     if(!(+r.price>0)||r.cost===''||+r.cost<0||+r.minimum<0)return 'Completa precio de venta, costo y mínimo.';
   }else if(draft.filter(x=>x.id===r.id).length>1)return 'Producto repetido. Suma los renglones en una sola fila.';
   if(r.quantity===''||!Number.isFinite(+r.quantity)||+r.quantity<0||delivery()&&+r.quantity===0)return 'Verifica la cantidad.';
   if(r.unit==='kg'?qty(+r.quantity)!==+r.quantity:!Number.isInteger(+r.quantity))return r.unit==='kg'?'Usa hasta tres decimales.':'Usa cantidades enteras por unidad.';
   return '';
 }
 function impact(r){
   const current=product(r)?.stock||0,final=delivery()?qty(current+Number(r.quantity)):Number(r.quantity);
   const delta=qty(final-current);
   return (r.id==='new'?'Nuevo producto · ':'')+'Stock '+current+' → '+final+' '+r.unit+' ('+(delta>0?'+':'')+delta+')';
 }
 function validate(){
   $('draft').querySelectorAll('output').forEach((o,i)=>{
     const issue=check(draft[i]);o.textContent=issue||impact(draft[i]);o.className=issue?'warn':'';
   });
   controls();
 }
 function render(){
   $('meaning').textContent=delivery()?'Suma las cantidades recibidas a las existencias. No registra gastos ni modifica precios.':'Reemplaza la cantidad existente por la que contaste. Solo se ajustan las filas que confirmes.';
   $('draft').innerHTML=draft.map(rowHTML).join('');validate();
 }
 $('mode').onchange=()=>{render();status('Revisa el efecto del nuevo tipo de registro.',true)};
 $('draft').oninput=e=>{
   const key=e.target.dataset.field;if(!key)return;
   const r=draft[+e.target.closest('[data-row]').dataset.row];r[key]=e.target.value;
   if(key==='id'){
     const p=product(r);
     if(p){if(r.unit!==(p.byWeight?'kg':'und'))r.quantity='';r.unit=p.byWeight?'kg':'und'}
     render();
   }else validate();
 };
 $('draft').onclick=e=>{
   if(!e.target.closest('.removeRow'))return;
   draft.splice(+e.target.closest('[data-row]').dataset.row,1);render();
 };
 $('add').onclick=()=>{
   if(draft.length>=100)return status('Máximo 100 filas por registro.',true);
   draft.push(suggest());render();$('draft').lastElementChild.querySelector('select').focus();
 };
 function fill(rows){
   if(!rows.length||rows.length>100)return status('Incluye de 1 a 100 productos por registro.',true);
   draft=rows.map(suggest);render();status('Se leyeron '+rows.length+' filas. Revisa cada cantidad y presentación antes de guardar.');
 }
 const replace=()=>!draft.length||confirm('¿Reemplazar las filas pendientes por la nueva lectura?');
 $('local').onclick=()=>{
   if(!replace())return;
   const rows=$('note').value.split(/\r?\n/).map(x=>x.trim()).filter(Boolean).map(line=>{
     const m=line.match(/^(\d+(?:[.,]\d+)?)\s+(?:(kg|und\.?|unidades?|kilos?|g)\s+)?(.+)$/i);
     if(!m)return {name:line};
     const unit=norm(m[2]);return {name:m[3],quantity:Number(m[1].replace(',','.'))/(unit==='g'?1000:1),unit:/^kg|kilo|^g$/.test(unit)?'kg':unit?'und':null};
   });fill(rows);
 };
 $('read').onclick=async()=>{
   if(!$('send').checked||!replace())return;
   const photo=image?$('picture').toDataURL('image/jpeg',.87).split(',')[1]:null;
   if(photo?.length>4000000)return status('Recorta un poco más la imagen para enviarla.',true);
   const request={photo,text:photo?null:$('note').value,consent:true};
   busy=true;clearConsent();status('Gemini está leyendo los artículos…');
   try{fill(await storeApi('inventory/read',request))}
   catch(e){status(e.message,true)}
   finally{busy=false;controls()}
 };
 async function refresh(){
   busy=true;controls();
   try{
     catalog=(await storeApi('products')).filter(p=>p.isActive);
     ready=true;
     if(draft.length)status('Existencias actualizadas. Revisa el stock antes de guardar.');
     render();
   }catch(e){ready=false;status(e.message,true)}
   finally{busy=false;controls()}
 }
 $('reload').onclick=refresh;$('back').onclick=()=>location.assign('/inventory.html');
 $('save').onclick=()=>{
   const invalid=draft.findIndex(r=>check(r));
   if(invalid!==-1){$('draft').children[invalid].scrollIntoView({block:'center'});return status('Completa la fila '+(invalid+1)+' antes de guardar.',true)}
   approved={confirmed:true,delivery:delivery(),lines:draft.map(r=>({
     productId:product(r)?.id||0,previous:product(r)?.stock||0,counted:+r.quantity,byWeight:r.unit==='kg',
     create:r.id==='new'?{name:r.name,code:r.code,price:+r.price,cost:+r.cost,minimum:+r.minimum,category:r.category}:null
   }))};
   $('approvalSummary').textContent=delivery()?'Se sumará la mercadería recibida. Comprueba que aún no hayas registrado esta factura.':'Se reemplazará el stock de estos productos con las cantidades contadas.';
   $('changes').innerHTML=draft.map(r=>'<p><b>'+esc(product(r)?.name||r.name)+'</b><br>'+esc(impact(r))+'</p>').join('');
   $('approve').showModal();
 };
 $('cancel').onclick=()=>$('approve').close();
 $('confirm').onclick=async()=>{
   if(!approved||busy)return;
   busy=true;controls();$('approve').close();
   try{
     const result=await storeApi('inventory/count',approved);
     draft=[];$('note').value='';clearPhoto();render();
     status('Guardado. Productos nuevos '+result.created+' · actualizados '+result.updated+'.');
     await refresh();
   }catch(e){status(e.message+' Comprueba el stock antes de reintentar.',true)}
   finally{approved=null;busy=false;controls()}
 };
 addEventListener('beforeunload',e=>{if(draft.length){e.preventDefault();e.returnValue=''}});
 render();await refresh();
 try{enabled=(await storeApi('gemini')).enabled}catch{}
 $('cloudState').textContent=enabled?'Clave configurada. Verifica el resultado antes de guardar.':'Para leer fotos, configura tu clave. Puedes ingresar cantidades manualmente.';
 controls();
})();