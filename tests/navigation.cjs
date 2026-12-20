// Isolated browser smoke test. Run after building the API, with playwright-core on NODE_PATH.
const assert=require('node:assert/strict'), fs=require('node:fs'),path=require('node:path');
const {spawn}=require('node:child_process'),{randomUUID}=require('node:crypto');
const {chromium}=require('playwright-core');
const api=path.resolve(process.argv[2]), root=path.resolve(__dirname,'..');
const folder=fs.mkdtempSync(path.join(require('node:os').tmpdir(),'yovi-ui-'));
const baseURL='http://127.0.0.1:'+(31500+Math.floor(Math.random()*12000));
const server=spawn('dotnet',[api,'--urls',baseURL],{cwd:path.join(root,'src/MiniMarket.API'),
  windowsHide:true,stdio:'ignore',env:{...process.env,YOVI_GEMINI_API_KEY:'',StorageSettingsFile:path.join(folder,'settings.json'),
    ConnectionStrings__MiniMarket:'Data Source='+path.join(folder,'test.db')}});
const wait=ms=>new Promise(r=>setTimeout(r,ms));
async function run(){
 for(let i=0;i<100;i++){
   if(server.exitCode!==null)throw Error('El servidor de prueba se detuvo');
   try{if((await fetch(baseURL+'/api/health')).ok)break}catch{}
   await wait(230);
 }
 const browser=await chromium.launch({channel:'chrome',headless:true});
 try{
   const context=await browser.newContext({baseURL,timezoneId:'America/Lima',viewport:{width:1366,height:768}});
   const p=await context.newPage(),errors=[];
   p.setDefaultTimeout(9000);
   p.on('pageerror',e=>{console.log('UI ERROR '+e.stack?.slice(0,300));errors.push(e.message)});
   async function post(url,data){
     const r=await context.request.post('/api/'+url,{data});
     if(!r.ok())throw Error(url+' '+r.status());
   }
   const user={name:'Admin',password:randomUUID()};
   await post('operators',user);await post('session/login',user);
   await post('products',{name:'Croquetas',stock:3,salePrice:7,purchaseCost:4,minimumStock:5,category:'Mascotas'});
   await post('products',{name:'Arroz',stock:20,salePrice:6,purchaseCost:4,minimumStock:2,category:'Abarrotes'});
   await post('suppliers',{name:'Mayorista de prueba'});
   await post('expenses',{description:'Consumo del mes',category:'Luz',amount:37,paymentMethod:1});
   let calls=0,submitted;
   await p.route('**/api/insights?*',async route=>{
     const r=await route.fetch();const json=await r.json();json.enabled=true;
     await route.fulfill({response:r,json});
   });
   await p.route('**/api/gemini',r=>r.fulfill({json:{enabled:true,canStore:true,saved:true}}));
   await p.route('**/api/insights/chat',r=>{
     calls++;assert.equal(r.request().postDataJSON().consent,true);
     return r.fulfill({json:{advice:'**Reposición:** Pide 2 unidades de croquetas para alcanzar el mínimo de 5.\n**Arroz:** Tienes 20 unidades en stock.'}});
   });
   p.on('request',r=>{if(r.url().endsWith('/insights/context'))submitted=r.postDataJSON()});
   async function shot(name){
     if(!process.env.YOVI_TEST_PREVIEWS)return;
     await p.evaluate(()=>document.fonts.ready);
     const data=(await p.screenshot({type:'jpeg',quality:68})).toString('base64');
     for(let i=0;i<data.length;i+=3600)console.log('UI_'+name+'_'+data.slice(i,i+3600)+'!');
   }
   await p.goto('/pos.html');await p.waitForSelector('#navigation a');
   await p.evaluate(()=>marketAppearance.setMode('dark'));
   assert.equal(await p.locator('#more').count(),0);
   await p.click('#changeKey'); await p.click('#cancelKey');
   const targets=await p.locator('#navigation a').evaluateAll(els=>els.map(e=>e.dataset.module));
   assert.equal(targets.length,14);
   for(const name of targets){
     await p.locator('#navigation a[data-module="'+name+'"]').click();
     await p.waitForSelector('#navigation a[aria-current][data-module="'+name+'"]');
     assert.equal(await p.locator('#navigation [aria-current]').count(),1);
     assert.equal(await p.locator('#app-sidebar').count(),0);
     if(['purchases','suppliers','debts','prices','operators'].includes(name)){
       await p.waitForSelector('#content h2');
       assert.equal(await p.locator('[data-view]').count(),0);
     }
     if(name==='suppliers')await p.waitForSelector('input[name=phone]');
     if(name==='sales'){await p.waitForSelector('#todayCount');await shot('sales')}
     if(name==='pos'){await p.waitForSelector('.tile');await shot('pos')}
     if(name==='assistant')await p.waitForSelector('#ask:enabled');
     console.log('UI PASS '+name);
   }
   await shot('form');
   const question='¿Qué falta?';
   await p.fill('#question',question);await p.press('#question','Enter');await p.waitForSelector('#approval[open]');
   assert.equal(calls,0);assert.equal(JSON.parse(await p.textContent('#preview')).inventarioActual.productosActivos,2);
   await p.click('#cancelSend');assert.equal(calls,0);
   await p.click('#ask');await p.click('#sendOnce');await p.waitForSelector('.adviceCard');
   assert.equal(calls,1);assert.equal(await p.locator('.adviceCard').count(),2);
   await shot('answer');
   await p.fill('#question','¿Y el arroz?');await p.click('#ask');await p.waitForSelector('#approval[open]');
   assert.equal(submitted.history[0].question,question);await p.click('#cancelSend');
   await p.click('a[href="#reposicion"]');await p.waitForSelector('#plans tr');
   assert.equal(await p.locator('#plans tr').count(),2);
   await shot('stock');
   await p.click('[data-state=low]');assert.equal(await p.locator('#plans tr').count(),1);
   await p.click('a[href="#resumen"]');await p.waitForSelector('#dayTotals b');
   await p.click('#settingsGear');await p.click('#geminiTab');
   await p.selectOption('#cloudPolicy','always');await p.reload();
   await p.waitForSelector('#cloudPolicy');assert.equal(await p.inputValue('#cloudPolicy'),'always');
   await shot('prefs');
   await p.click('#navigation a[data-module=assistant]');await p.waitForSelector('#ask:enabled');
   await p.fill('#question',question);await p.click('#ask');await p.waitForSelector('.adviceCard');
   assert.equal(calls,2);assert.equal(await p.locator('#approval[open]').count(),0);
   await p.click('#settingsGear');await p.click('#geminiTab');await p.selectOption('#cloudPolicy','local');
   await p.click('#navigation a[data-module=assistant]');await p.waitForSelector('#ask:enabled');
   await p.fill('#question','¿Cuánto gasté hoy?');await p.click('#ask');await p.waitForSelector('.adviceCard');
   assert.match(await p.innerText('#reply'),/37\.00/);assert.equal(calls,2);
   await p.evaluate(()=>marketAppearance.setMode('light'));
   for(const width of [1920,1366,1100,800,390]){
     await p.setViewportSize({width,height:780});await wait(160);
     const size=await p.evaluate(()=>[document.documentElement.scrollWidth,document.querySelector('#navigation').clientWidth,document.querySelector('#navigation').scrollWidth]);
     console.log('UI SIZE '+width+' '+size.join(','));
     assert.ok(size[0]<=width+1);
     if(width===390)await shot('small');
   }
   assert.deepEqual(errors,[]);
   console.log('UI PASS permisos, navegación, conversación y diseño adaptable');
 }finally{await browser.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1}).finally(()=>server.kill());
