// Exercise the production page scripts offline. No WebView, devices or customer data.
const {readFileSync} = require('node:fs');
const {join} = require('node:path');
const {runInNewContext} = require('node:vm');
const assert = require('node:assert/strict');
const {randomUUID} = require('node:crypto');
const tick = () => new Promise(resolve => setImmediate(resolve));
const noop = () => {};
const source = file => readFileSync(join(__dirname, '../src/MiniMarket.API/wwwroot', file), 'utf8');

function page(html) {
  const controls = new Map();
  const node = () => ({
    value:'', textContent:'', dataset:{}, children:[], validity:{valid:true}, hidden:false,
    focus:noop, select:noop, setAttribute:noop, querySelector:()=>node(),
    addEventListener(type, callback){this['on'+type] = callback},
    append(...items){this.children.push(...items)},
    replaceChildren(){this.children.length=0}
  });
  for(const tag of source(html).matchAll(/<[^>]*\bid="([^"]+)"[^>]*>/g))
    controls.set(tag[1],{...node(),hidden:/\bhidden\b/.test(tag[0])});
  if (html === 'pos.html' && source('js/app-shell.js').includes('id="changeKey"')) controls.set('changeKey',node());
  const get = id => {
    assert.ok(controls.has(id),'Falta el control '+id);
    return controls.get(id);
  };
  const callbacks = new Map();
  const ctx = {
    document:{body:node(),createElement:node,getElementById:get,addEventListener:noop,
      querySelectorAll:()=>[],querySelector:s=>s.startsWith('#')?get(s.slice(1)):node()},
    matchMedia:()=>({matches:false}), chrome:{webview:{postMessage:noop}},dispatchEvent:noop,
    setTimeout:(callback,ms)=>{callbacks.set(ms,callback);return ms},clearTimeout:ms=>callbacks.delete(ms),
    setInterval:noop, confirm:()=>true,ic:()=>'',illustrate:()=>'',Event,AbortSignal,
    marketPreferences:{get:(_,fallback)=>fallback,set:()=>true},
    marketFormat:{money:n=>'S/ '+n.toFixed(2),escapeHtml:s=>s}
  };
  ctx.window=ctx;
  return {get,ctx,callbacks,run:name=>runInNewContext(source('js/'+name+'.js'),ctx,{filename:name+'.js'})};
}

async function login() {
  const {ctx,run,callbacks,get}=page('login.html');
  let connected=false;
  const calls=[];
  ctx.storeApi=async(path,body)=>{
    calls.push([path,body]);
    if(path==='settings/network')return {role:'caja',station:'C0012',paired:true,address:'192.168.1.10'};
    if(!connected)throw Error('Sin conexión');
    return {station:'C0012',configured:true,cashier:true};
  };
  await run('login');
  assert.equal(get('offlinePanel').hidden,false);
  assert.equal(get('pair').hidden,true);
  assert.equal(get('signin').hidden,true);
  get('editConnection').onclick();
  assert.equal(callbacks.has(5000),false);
  assert.equal(get('pairAddress').value,'192.168.1.10');
  get('backToRetry').onclick();
  await tick();
  connected=true;
  await callbacks.get(5000)();
  assert.equal(get('signin').hidden,false);
  assert.equal(get('offlinePanel').hidden,true);
  assert.match(get('hint').textContent,/PIN/);
  assert.ok(calls.every(([,body])=>body===undefined),'La reconexión nunca transmite credenciales de usuario');
  const initial=page('login.html');
  initial.ctx.storeApi=async path=>{
    if(path==='settings/network')return {role:'caja',paired:false};
    throw Error('Falta enlace');
  };
  await initial.run('login');
  assert.equal(initial.get('pair').hidden,false);
  assert.equal(initial.get('testConnection').hidden,true);
  assert.equal(initial.callbacks.size,0);
  console.log('OK acceso inicial, reintento automático, edición de IP y PIN sin reemparejar');
}

async function manage(){
  const {ctx,get,run,callbacks}=page('settings.html');
  const station='C0012';
  const calls=[];
  let revoked=false;
  ctx.fetch=async (url,options)=>{
    const data=options.body && JSON.parse(options.body);
    calls.push([url,data]);
    if(url.endsWith('/revoke'))revoked=true;
    return {ok:true,json:async()=>({role:'principal',canLinkMobile:true,addresses:['192.168.1.10'],stations:[{station,revoked,recent:!revoked}],code:'ejemplo'})};
  };
  await run('network-settings');
  const row=get('stationList').children[0];
  assert.equal(row.children[0].textContent,station);
  assert.equal(get('linkMobile').hidden,false);
  await get('linkMobile').onclick();
  assert.equal(calls.at(-1)[1].mobile,true);
  assert.match(get('pairingCodeLabel').textContent,/Celular/);
  assert.equal(get('copyNetworkCode').hidden,false);
  await row.children[2].onclick();
  assert.equal(calls.at(-1)[1].station,station);
  assert.equal(get('pairingCode').value,'ejemplo');
  callbacks.get(300000)();
  assert.equal(get('pairingCode').value,'');
  ctx.confirm=()=>false;
  await row.children[3].onclick();
  assert.equal(revoked,false);
  ctx.confirm=()=>true;
  await row.children[3].onclick();
  assert.equal(revoked,true);
  assert.equal(get('stationList').children[0].children[1].textContent,'Acceso retirado');
  console.log('OK lista de cajas, código por estación, vencimiento visual y confirmación para retirar acceso');
}

async function pendingPayment(initial){
  const {ctx,get,run}=page('pos.html');
  const requestId=randomUUID();
  const pending={requestId,paymentMethod:1,amountReceived:5,card:0,wallet:0,expectedTotal:4};
  const session={name:'Prueba',station:'C0001',registerApi:1};
  let state=initial, printed=0, writes=0,stored=JSON.stringify(pending);
  Object.assign(ctx,{
    storeSession:Promise.resolve(session),saveHold:noop,openHolds:noop,updateHoldControls:noop,refreshHoldList:async()=>{},
    marketPreferences:{
      get:(key,def)=>key.endsWith('.pending')?stored:def,
      set:(key,value)=>{if(key.endsWith('.pending'))stored=value;return true}
    },
    finishReceipt:async sale=>{assert.equal(sale.id,9);printed++;return true},
    storeApi:async path=>{
      if(path.startsWith('products'))return [];
      if(path.startsWith('shifts'))return {open:[]};
      assert.equal(path,'v1/sales/requests/'+requestId);
      if(state==='unknown')throw Error('Sin red');
      return {status:state,id:9,receipt:state==='confirmed'?{id:9,total:4}:null};
    },
    fetch:async(path,options)=>{
      assert.equal(path,'/api/sales');
      assert.equal(JSON.parse(options.body).requestId,requestId);
      writes++;
      state='confirmed';
      return {ok:true,json:async()=>({id:9,total:4})};
    }
  });
  run('checkout');
  await tick();
  assert.equal(writes,0);
  assert.equal(printed,0);
  assert.equal(get('chargeButton').disabled,true);
  const retry=get('retrySale');
  assert.equal(retry.hidden,false);
  if(initial==='confirmed')assert.equal(retry.textContent,'Recuperar recibo');
  if(initial==='unknown'){
    await retry.onclick();
    assert.equal(writes,0);
    assert.equal(JSON.parse(stored).requestId,requestId);
    state='missing';
    await retry.onclick();
    assert.equal(writes,0);
  }
  if(initial==='cancelled'||initial==='refunded'){
    ctx.confirm=()=>false;
    await retry.onclick();
    assert.equal(JSON.parse(stored).requestId,requestId);
    ctx.confirm=()=>true;
  }
  await Promise.all([retry.onclick(),retry.onclick()]);
  assert.equal(stored,'null');
  assert.equal(retry.hidden,true);
  assert.equal(writes,['missing','unknown'].includes(initial)?1:0);
  assert.equal(printed,['cancelled','refunded'].includes(initial)?0:1);
}

(async()=>{
  await login();
  await manage();
  for(const state of ['confirmed','missing','unknown','cancelled','refunded'])await pendingPayment(state);
  console.log('OK cobros pendientes, doble clic, respuesta perdida, sin red, anulación y devolución');
})().catch(error=>{console.error(error);process.exitCode=1});
