// node tests/held-sales.cjs <API.dll> [API.dll anterior]
const assert = require('node:assert/strict');
const fs = require('node:fs');
const {randomUUID} = require('node:crypto');
const {start,stop,user,request,sale,folder,url,sessionCookie}=require('./isolated-store.cjs');
const reference = ({id,revision})=>({id,revision});
const hold = (items,discount=0)=>({items,discount,requestId:randomUUID()});
const [,,current,old]=process.argv;
async function run() {
  await start(old || current);
  await request('operators',user);
  await request('session/login',user);
  const clerk={name:'Caja',password:randomUUID()};
  await request('operators',clerk);
  await request('shifts/open',{amount:25});
  const data={name:'Agua',stock:10,code:'00123',salePrice:3,purchaseCost:2,minimumStock:1,
    presentations:[{name:'Helada',units:1,price:3.5},{name:'Pack x6',units:6,price:16}]};
  const water=await request('products',data);
  const rice=await request('products',{name:'Arroz',stock:3,salePrice:4,byWeight:true,purchaseCost:2});
  const [cold,six] = water.presentations.map(p=>({productId:water.id,presentationId:p.id,
    unitsPerPresentation:p.units,quantity:1,price:p.price}));
  const kg={productId:rice.id,quantity:0.375,price:4};
  const normal={productId:water.id,quantity:1,price:3};
  const untouched=async()=>{
    assert.equal((await request('products/'+water.id)).stock,10);
    assert.equal((await request('products/'+rice.id)).stock,3);
    assert.equal((await request('shifts')).expected,25);
    assert.equal((await request('reports/summary')).salesCount,0);
    assert.equal((await request('sales/history')).total,0);
    assert.equal((await request('inventory/movements')).length,2);
  };
  if (old) {
    await stop();await start(current);
    await request('holds',null,401);
    await request('session/login',user);
    assert.ok(fs.readdirSync(folder).some(s=>s.startsWith('test.db.pre-migration-')));
    await untouched();
  }
  const first={...hold([six,cold,kg],1.25),expectedTotal:19.75};
  const a=await request('holds',first);
  assert.equal(a.totalCents,1975);
  assert.equal(a.discountCents,125);
  assert.ok(a.lines.some(l=>l.unitsPerPresentation===6 && l.name.includes('Pack x6')));
  assert.ok(!/UnitCost|purchaseCost|password|customer/i.test(JSON.stringify(a)));
  assert.deepEqual(await request('holds',first),a);
  await request('holds',{...first,discount:0},409);
  await request('holds',hold([normal],3),400);
  await request('holds',hold([{...six,unitsPerPresentation:1}]),409);
  await request('holds',hold([{...normal,quantity:0.5}]),400);
  const b=await request('holds',hold([normal]));
  await untouched();
  await stop();await start(current);
  await request('session/login',clerk);
  assert.deepEqual(await request('holds'),[]);
  await request('holds/discard',reference(a),409);
  await request('sales',{...sale(first.items,25),held:reference(a)},409);
  const mine=await request('holds',hold([normal]));
  await request('holds/discard',reference(mine));
  await request('session/login',user);
  const saved=await request('holds');
  assert.equal(saved.length,2);
  assert.deepEqual(saved.find(h=>h.id===a.id),a);
  await request('holds/discard',reference(b));
  await untouched();
  console.log('OK migración, reinicio, permisos, pausa, reintento, descarte, caja e inventario intactos');
  const update={...hold([...first.items,normal],1.25),previous:reference(a)};
  const edited=await request('holds',update);
  assert.equal(edited.totalCents,2275);
  assert.equal(edited.id,a.id);
  assert.deepEqual(await request('holds',update),edited);
  await request('holds',first,409);
  await request('holds/discard',reference(a),409);
  const charge={...sale(update.items,25),held:reference(edited),discount:1.25,expectedTotal:22.75};
  await request('sales',{...charge,held:reference(a)},409);
  await request('sales',{...charge,amountReceived:5},400);
  assert.deepEqual(await request('holds'),[edited]);
  await untouched();
  const race=await Promise.all([charge,{...charge,requestId:randomUUID()}].map(async payload=>{
    const reply=await fetch(url+'/api/sales',{method:'POST',body:JSON.stringify(payload),
      headers:{cookie:sessionCookie(),'Content-Type':'application/json'}});
    return {payload,status:reply.status,result:await reply.json()};
  }));
  assert.deepEqual(race.map(a=>a.status).sort(),[201,409]);
  const winner=race.find(a=>a.status===201);
  assert.equal((await request('sales',winner.payload,200)).id,winner.result.id);
  await request('holds',update,409);
  await request('holds',first,409);
  assert.deepEqual(await request('holds'),[]);
  assert.equal((await request('products/'+water.id)).stock,2);
  assert.equal((await request('products/'+rice.id)).stock,2.625);
  assert.equal((await request('shifts')).expected,47.75);
  assert.equal((await request('reports/summary')).salesCount,1);
  console.log('OK edición, descuento, peso, presentaciones, pago fallido y dos intentos con un solo cobro');
  const c=await request('holds',hold([normal]));
  await request('products/'+water.id,{...data,stock:2,previousStock:2,salePrice:4,presentations:water.presentations},200,'PUT');
  await request('sales',{...sale([normal],5),held:reference(c)},409);
  await request('sales',sale([{...normal,price:4,quantity:2}],8),201);
  await request('sales',{...sale([{...normal,price:4}],5),held:reference(c)},409);
  assert.deepEqual(await request('holds'),[c]);
  assert.equal((await request('products/'+water.id)).stock,0);
  assert.equal((await request('shifts')).expected,55.75);
  console.log('OK una pausa no reserva stock. Los cambios de precio o stock conservan la venta en espera.');
}
run().catch(e=>{console.error(e);process.exitCode=1}).finally(stop);
