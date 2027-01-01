// node tests/presentations.cjs <current API dll> [previous API dll for upgrade + retry]
const assert = require('node:assert/strict');
const fs = require('node:fs');
const {start,stop,user,request,sale,folder,url,sessionCookie}=require('./isolated-store.cjs');
async function run() {
  const [, , current, old] = process.argv;
  await start(old || current);
  await request('operators',user);
  await request('session/login',user);
  await request('shifts/open',{amount:50});
  const data={name:'Agua',code:'00123',salePrice:3,purchaseCost:2,stock:10,minimumStock:1};
  const {id}=await request('products',data);
  const base='products/'+id;
  const normal={productId:id,quantity:1,price:3};
  const before=sale([normal],3);
  const original=await request('sales',before,201);
  if (old) {
    await stop();
    await start(current);
    await request('session/login',user);
    assert.ok(fs.readdirSync(folder).some(s=>s.startsWith('test.db.pre-migration-')));
  }
  const replay=await request('sales',before,200);
  assert.equal(replay.id,original.id);
  assert.equal(replay.items[0].unitsPerPresentation,1);
  assert.equal((await request(base)).stock,9);
  await request('sales/'+original.id+'/cancel',{reason:'Prueba anterior'});
  assert.equal((await request(base)).stock,10);
  console.log('OK producto, venta anterior, reintento y anulación'+(old?' tras migración con respaldo':''));
  data.presentations=[{name:'Helada',units:1,price:3.5},{name:'Pack x6',units:6,price:16,code:'123456'}];
  const item=await request(base,data,200,'PUT');
  assert.equal(item.presentations.length,2);
  const cold=item.presentations.find(x=>x.units===1), pack=item.presentations.find(x=>x.units===6);
  await request('products',{...data,code:'990',name:'Otra',presentations:[{name:'Pack',units:6,price:15,code:'00123'}]},409);
  await request('products',{name:'Otra',salePrice:1,code:pack.code},409);
  await request('products',{...data,code:'777',byWeight:true},400);
  for(const invalid of [{units:0},{units:-1},{price:0.009},{name:'normal'}])
    await request(base,{...data,presentations:[{...pack,...invalid}]},400,'PUT');
  const unitCold={...normal,presentationId:cold.id,unitsPerPresentation:1,price:3.5};
  const six={...normal,presentationId:pack.id,unitsPerPresentation:6,price:16};
  for (const invalid of [{price:1},{unitsPerPresentation:1},{presentationId:999999}])
    await request('sales',sale([{...six,...invalid}],20),409);
  await request('sales',sale([{...normal,quantity:5},six],31),409);
  await request('sales',sale([{...six,quantity:0.5},{...six,quantity:0.5}],16),400);
  assert.equal((await request(base)).stock,10);
  assert.equal((await request('shifts')).expected,50);
  const purchase=sale([normal,unitCold,six],25);
  const result=await request('sales',purchase,201);
  assert.equal(result.total,22.5);
  assert.equal(result.change,2.5);
  assert.equal(result.items.length,3);
  assert.equal(result.items.find(i=>i.presentationId===pack.id).unitCost,12);
  assert.equal((await request('sales',purchase,200)).id,result.id);
  assert.equal((await request(base)).stock,2);
  assert.equal((await request('shifts')).expected,72.5);
  assert.equal((await request('reports/summary')).netProfit,6.5);
  assert.equal((await request('alerts')).fast.quantity,8);
  assert.equal((await request('sales/history?q=Helada')).valid,1);
  assert.equal((await request('insights?lead=3')).plans.find(p=>p.id===id).soldToday,8);
  console.log('OK normal + helada + pack x6, stock 10 → 2, caja, costo histórico, rotación, reintentos y bloqueos');
  const changed={...data,stock:2,previousStock:2,purchaseCost:4,presentations:[{...cold,price:4}]};
  await request(base,changed,200,'PUT');
  const priceLog=(await request('prices'))[0];
  assert.match(priceLog.name,/Helada/);
  assert.equal(priceLog.oldPrice,3.5);
  assert.equal(priceLog.newPrice,4);
  await request('sales',sale([unitCold],4),409);
  await request('sales',sale([six],16),409);
  assert.equal((await request('reports/summary')).netProfit,6.5);
  const details=await request('sales/'+result.id);
  assert.ok(details.items.some(i=>i.productName.includes('Pack x6') && i.productCode===pack.code));
  await request('sales/'+result.id+'/cancel',{reason:'Restituir presentación retirada'});
  assert.equal((await request(base)).stock,10);
  assert.equal((await request('shifts')).expected,50);
  assert.equal((await request('reports/summary')).netProfit,0);
  const edited=await request(base,{...data,previousStock:10,promoPercent:10,promoEnd:'2099-12-31'},200,'PUT');
  const promo=edited.presentations.find(v=>v.units===6);
  assert.notEqual(promo.id,pack.id);
  assert.equal(promo.effectivePrice,14.4);
  const race=await Promise.all([1,2].map(()=>fetch(url+'/api/sales',{method:'POST',
    headers:{cookie:sessionCookie(),'Content-Type':'application/json'},body:JSON.stringify(sale([{...six,presentationId:promo.id,price:14.4}],15))})));
  assert.deepEqual(race.map(r=>r.status).sort(),[201,409]);
  assert.equal((await request(base)).stock,4);
  console.log('OK anulación tras cambios, stock 2 → 10, historial, promoción, dos cobros simultáneos y un solo pack vendido');
}
run().catch(e=>{console.error(e);process.exitCode=1}).finally(stop);
