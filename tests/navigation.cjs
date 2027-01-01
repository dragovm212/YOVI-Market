// Isolated browser smoke test. Run after building the API, with playwright-core on NODE_PATH.
const assert=require('node:assert/strict'), fs=require('node:fs'),path=require('node:path');
const {spawn,spawnSync}=require('node:child_process'),{randomUUID}=require('node:crypto');
const {chromium}=require('playwright-core');
const api=path.resolve(process.argv[2]), root=path.resolve(__dirname,'..');
const folder=fs.mkdtempSync(path.join(require('node:os').tmpdir(),'yovi-ui-'));
const baseURL='http://127.0.0.1:'+(31500+Math.floor(Math.random()*12000));
const server=spawn('dotnet',[api,'--urls',baseURL],{cwd:path.join(root,'src/MiniMarket.API'),
  windowsHide:true,stdio:'ignore',env:{...process.env,YOVI_GEMINI_API_KEY:'',StorageSettingsFile:path.join(folder,'settings.json'),
    ConnectionStrings__MiniMarket:'Data Source='+path.join(folder,'test.db')}});
function verifySpool(sample){
 const executable=process.env.YOVI_TEST_SPOOL;
 if(!executable)return;
 const result=spawnSync('dotnet',[executable,'--check-raster'],{
   input:JSON.stringify(sample)+'\n',encoding:'utf8',windowsHide:true,timeout:30000
 });
 assert.equal(result.status,0,result.stderr||result.error?.message);
 assert.match(result.stdout,/validado hasta el corte/);
 console.log('UI PASS ESC/POS de navegador a cola simulada',sample.paper,sample.rows);
}
const wait=ms=>new Promise(r=>setTimeout(r,ms));
async function run(){
 for(let i=0;i<100;i++){
   if(server.exitCode!==null)throw Error('El servidor de prueba se detuvo');
   try{if((await fetch(baseURL+'/api/health')).ok)break}catch{}
   await wait(230);
 }
 const browser=await chromium.launch({channel:process.env.YOVI_TEST_BROWSER||'chrome',headless:true});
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
   let automatic=0;
   await p.route('**/api/alerts/advice',r=>{
     automatic++;assert.equal(r.request().postDataJSON().consent,true);
     return r.fulfill({json:{advice:'Revisa las croquetas antes de pedir.'}});
   });
   await p.goto('/pos.html');await p.waitForSelector('#navigation a');
   await p.evaluate(()=>marketAppearance.setMode('dark'));
   assert.equal(await p.locator('#more').count(),0);
   await p.waitForSelector('#storeAlerts .noticeLine');
   assert.match(await p.innerText('#alertList'),/Croquetas/);
   assert.equal(automatic,0);await shot('opening');await p.click('#closeAlerts');
   await p.click('#changeKey'); await p.click('#cancelKey');
   const targets=await p.locator('#navigation a').evaluateAll(els=>els.map(e=>e.dataset.module));
   assert.deepEqual(targets,['summary','pos','sales','register','index','inventory','assistant']);
   const extra=await p.locator('#moduleLinks a').evaluateAll(els=>els.map(e=>e.dataset.module));
   assert.equal(extra.length,11);
   assert.ok(extra.includes('combos'));
   for(const name of [...extra,...targets]){
     if(extra.includes(name)){await p.click('#manage');if(name==='count')await shot('menu')}
     await p.locator('#app-header a[data-module="'+name+'"]').click();
     await p.waitForSelector('#app-header a[aria-current][data-module="'+name+'"]',{state:'attached'});
     assert.equal(await p.locator('#app-header a[aria-current]').count(),1);
     assert.equal(await p.locator('#app-sidebar').count(),0);
     if(['purchases','suppliers','debts','prices','operators'].includes(name)){
       await p.waitForSelector('#content h2');
       assert.equal(await p.locator('[data-view]').count(),0);
     }
     if(name==='combos')await p.waitForSelector('#addPart');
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
   await p.waitForSelector('#orderDownload');
   assert.match(await p.innerText('#orderSummary'),/8\.00/);
   assert.match(await p.getAttribute('#orderDownload','href'),/order.xlsx\?lead=3$/);
   await shot('stock');
   await p.click('[data-state=low]');assert.equal(await p.locator('#plans tr').count(),1);
   await p.click('a[href="#resumen"]');await p.waitForSelector('#dayTotals b');
   await p.click('#settingsGear');await p.click('#geminiTab');
   await p.selectOption('#cloudPolicy','always');await p.reload();
   await p.waitForSelector('#cloudPolicy');assert.equal(await p.inputValue('#cloudPolicy'),'always');
   await shot('prefs');
   await p.check('#dailyGemini');await p.goto('/pos.html');await p.waitForSelector('#openingTip:not([hidden])',{state:'attached'});
   await p.reload();await p.waitForSelector('#openingTip:not([hidden])',{state:'attached'});
   assert.equal(automatic,1);await p.click('#alertBell');await shot('advice');await p.click('#closeAlerts');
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
   await p.setViewportSize({width:1366,height:768});
   await p.goto('/settings.html#general');await p.waitForSelector('#createBackup');
   await p.click('#createBackup');await p.waitForFunction(()=>document.querySelector('#storageStatus').textContent.includes('guardado'));
   await p.selectOption('#backupList',{index:1});await p.click('#verifyBackup');
   await p.waitForFunction(()=>document.querySelector('#storageStatus').textContent.includes('verificadas'));
   console.log('UI PASS respaldo y verificación');
   await post('products',{name:'Frijol',code:'72501',byWeight:true,stock:4,salePrice:8,purchaseCost:3,minimumStock:1});
   await post('shifts/open',{amount:0});
   await p.goto('/pos.html');await p.waitForSelector('.tile');
   const scan=async q=>{await p.fill('#scanInput',q);await p.press('#scanInput','Enter')};
   await scan('0.5*Croquetas');assert.match(await p.innerText('#saleError'),/decimales/);
   await scan('0,750*72501');await p.waitForSelector('[data-action=weight]');
   await p.keyboard.press('F8');assert.equal(await p.inputValue('#amountReceived'),'6.00');
   const ids=[];
   await p.route('**/api/sales',async r=>{
     if(r.request().method()!=='POST')return r.continue();
     ids.push(r.request().postDataJSON().requestId);
     if(ids.length>1)return r.continue();
     const saved=await r.fetch();
     if(!saved.ok())throw Error('No se guardó la venta: '+saved.status());
     return r.abort('failed'); // lost reply after the server accepted the payment
   });
   await p.click('#chargeButton');await p.waitForSelector('#retrySale:enabled');
   assert.equal(await p.isDisabled('#shiftButton'),true);
   await p.reload();await p.waitForSelector('#retrySale:enabled');
   await p.waitForFunction(()=>document.querySelector('#retrySale').textContent==='Recuperar recibo');
   await p.evaluate(()=>{
     window.jobs=[];
     window.print=()=>{throw Error('Se abrió el selector de impresión')};
     marketPreferences.set('printer','POS-80-Series');
     marketPreferences.set('receiptMode','windows');
     marketDevices.desktop=true;
     marketDevices.request=async(type,data)=>{
       jobs.push({type,...data});
       await new Promise(resolve=>window.completePrint=resolve);
       return {submitted:true};
     };
   });
   await p.click('#retrySale');await p.waitForFunction(()=>window.jobs.length>0);
   const jobs=await p.evaluate(()=>window.jobs);
   assert.equal(jobs.length,1);assert.equal(jobs[0].printer,'POS-80-Series');
   assert.equal(jobs[0].mode,'windows');
   assert.equal(jobs[0].pos80MarginMm,undefined); // Native default when no setting was saved
   assert.equal(Buffer.from(jobs[0].raster,'base64').length,jobs[0].rows*72);
   verifySpool(jobs[0]);
   assert.equal(jobs[0].paper,'80');
   assert.ok(jobs[0].height>50&&jobs[0].height<155);
   assert.equal(await p.locator('#rollView[open]').count(),0);
   const pdf=(await p.pdf({preferCSSPageSize:true,displayHeaderFooter:false})).toString('latin1');
   const boxes=pdf.match(/\/MediaBox\s*\[[^\]]+\]/g);
   console.log('UI PRINT',jobs[0].height,boxes);
   assert.equal(boxes.length,1);
   const dims=boxes[0].match(/[\d.]+/g).map(n=>Number(n)*25.4/72);
   assert.ok(Math.abs(dims[2]-80)<1&&Math.abs(dims[3]-jobs[0].height)<1);
   await p.evaluate(()=>window.completePrint());
   await p.waitForFunction(()=>document.querySelector('#saleError').textContent.includes('Recibo enviado'));
   await p.waitForSelector('#shiftButton:enabled');
   assert.equal(ids.length,1,'El cobro confirmado se recupera sin repetir el POST');
   const history=await (await context.request.get('/api/sales/history')).json();
   assert.equal(history.valid,1);assert.equal(history.amount,6);
   const inventory=await (await context.request.get('/api/products')).json();
   assert.equal(inventory.find(i=>i.name==='Frijol').stock,3.25);
   await p.click('#alertBell');await p.waitForSelector('#storeAlerts .noticeLeader');
   assert.match(await p.innerText('#alertList'),/Frijol/);
   await shot('recent');await p.click('#closeAlerts');
   await p.evaluate(()=>{marketDevices.request=async()=>{throw Error('Ticketera sin papel')}});
   await scan('0,250*72501');await p.keyboard.press('F8');await p.click('#chargeButton');
   await p.waitForSelector('#printWarning:not([hidden])');
   assert.match(await p.innerText('#printWarning'),/Venta guardada/);
   assert.equal(await p.locator('#retrySale:visible').count(),0);
   assert.equal((await (await context.request.get('/api/sales/history')).json()).valid,2);
   await p.click('#closeReceipt');
   console.log('UI PASS impresión directa sin diálogo y fallo sin recobro');
   await p.goto('/sales.html');await p.waitForSelector('#salesRows [data-receipt]');
   await p.fill('#search','V-000001');await p.waitForSelector('#salesRows [data-receipt="2"]',{state:'detached'});
   await p.waitForFunction(()=>document.querySelector('#salesCount').textContent==='1 resultado');
   assert.match(await p.innerText('#todayTotal'),/6\.00/);
   const date=history.from.split('-').reverse().join('/');
   const shortDate=date.slice(0,6)+date.slice(-2);
   const row=await p.innerText('#salesRows');
   assert.ok(row.includes(shortDate)||row.includes(date),'Las fechas de venta y filtro deben coincidir en la zona horaria de la tienda');
   await p.click('#salesRows [data-receipt]');await p.waitForSelector('#rollView[open]');
   assert.ok((await p.innerText('#rollView')).includes(date));
   await p.click('#closeReceipt');
   await shot('history');
   await p.selectOption('#payFilter','Yape');await p.waitForFunction(()=>document.querySelector('#todayCount').textContent==='0');
   console.log('UI PASS kg, pago exacto, pérdida de confirmación, reapertura de caja y filtros de historial');
   await p.goto('/settings.html');await p.waitForSelector('#testPrint');
   await p.evaluate(()=>{
     marketDevices.desktop=true;
     marketDevices.getPrinters=async()=>({printers:[{name:'POS-80-Series',isDefault:true,status:'Lista'},{name:'EPSON TM-T20III Receipt'},{name:'Otra'}]});
     document.querySelector('#receiptMode').disabled=false;
   });
   await p.click('#refreshPrinters');
   await p.waitForSelector('#pos80MarginMm:visible');
   assert.equal(await p.inputValue('#pos80MarginMm'),'auto');
   await p.selectOption('#printerSelect','Otra');
   assert.equal(await p.isVisible('#pos80MarginMm'),false);
   await p.selectOption('#printerSelect','');
   await p.selectOption('#receiptMode','driver');
   assert.equal(await p.isVisible('#pos80MarginMm'),false);
   await p.selectOption('#receiptMode','windows');
   await p.selectOption('#pos80MarginMm','16');
   assert.equal(await p.evaluate(()=>marketPreferences.get('pos80MarginMm','')),'16');
   await p.selectOption('#paperSelect','58');
   assert.equal(await p.isVisible('#pos80MarginMm'),false);
   await p.selectOption('#paperSelect','80');
   assert.equal(await p.inputValue('#pos80MarginMm'),'16');
   console.log('UI PASS margen de corte por caja y solo en POS-80-Series');
   await p.evaluate(()=>{
     window.print=()=>{throw Error('Se abrió un diálogo')};
     marketDevices.desktop=true;
     marketPreferences.set('receiptMode','thermal');
     marketPreferences.set('printer','Ticketera');
     window.thermal=[];
     marketDevices.request=async(type,data)=>{
       if(type==='receipt.print'){
         const bytes=atob(data.raster);
         thermal.push([data.paper,bytes.length,data.height,data.rows,data.mode,data.printer]);
         window.lastTicket=data;
         const canvas=document.createElement('canvas'),w=data.paper==='58'?384:576;
         canvas.width=w;canvas.height=bytes.length*8/w;
         const ctx=canvas.getContext('2d'), pixels=ctx.createImageData(w,canvas.height);
         for(let i=0;i<bytes.length*8;i++){
           const black=bytes.charCodeAt(i>>3)&(128>>(i&7));
           pixels.data.fill(black?0:255,i*4,i*4+3);pixels.data[i*4+3]=255;
         }
         ctx.putImageData(pixels,0,0);
         window.proof=canvas.toDataURL().split(',')[1];
         const mark=document.querySelector('#printCopy .walletLogo');
         if(mark){
           const rect=mark.getBoundingClientRect(), slip=document.querySelector('#printCopy .slip').getBoundingClientRect(), k=w/slip.width;
           const stamp=ctx.getImageData((rect.x-slip.x)*k,(rect.y-slip.y)*k,rect.width*k,rect.height*k);
           window.logoPrinted=stamp.data.filter((value,index)=>index%4===0&&value===0).length;
         }
       }
       return {submitted:true};
     };
   });
   for(const mm of ['58','80']){
     await p.evaluate(mm=>{
       document.documentElement.dataset.paper=mm;
       if(mm==='80'){
         marketPreferences.set('receiptMode','windows');
         marketPreferences.set('printer','');
       }
     },mm);
     await p.selectOption('#samplePayment',mm==='80'?'Yape':'cash');
     await p.click('#testPrint');await p.waitForSelector('#rollView[open]');
     if(mm==='80'){
       assert.match(await p.innerText('#rollView'),/P-000152/);
       assert.equal(await p.locator('#rollView .slipLines .slipGrid').count(),4);
       assert.match(await p.innerText('#rollView .slipTotal'),/17\.90/);
     }
     await shot('test'+mm);
     await p.click('#printReceipt');
     await p.waitForFunction(()=>!document.querySelector('#rollView').open||!document.querySelector('#printWarning').hidden);
     if(await p.isVisible('#printWarning'))throw Error('No se pudo componer ESC/POS: '+await p.innerText('#printWarning'));
     const sample=await p.evaluate(()=>window.lastTicket);
     assert.equal(sample.pos80MarginMm,mm==='80'?16:undefined);
     const bits=Buffer.from(sample.raster,'base64'), stride=mm==='80'?72:48;
     assert.equal(bits.length,sample.rows*stride);
     assert.ok(bits.subarray(-stride*125).filter(b=>b!==0).length>400,'Falta el pie del recibo');
     verifySpool(sample);
   }
   if(process.env.YOVI_TEST_PREVIEWS){
     const proof=await p.evaluate(()=>window.proof);
     for(let i=0;i<proof.length;i+=3600)console.log('UI_roll_'+proof.slice(i,i+3600)+'!');
   }
   const tickets=await p.evaluate(()=>thermal);
   assert.equal(tickets.length,2);
   assert.deepEqual(tickets[0].slice(4),['thermal','Ticketera']);
   assert.deepEqual(tickets[1].slice(4),['windows','']);
   assert.ok(await p.evaluate(()=>window.logoPrinted>250),'Falta el logo de pago en la ticketera');
   assert.ok(tickets[0][1]>10000&&tickets[0][1]%48===0&&tickets[1][1]>10000&&tickets[1][1]%72===0);
   console.log('UI PASS ESC/POS 58 y 80 mm',JSON.stringify(tickets));
   await p.evaluate(()=>{
     document.documentElement.dataset.paper='80';
     showReceipt({id:25,number:'P-01-TEST',createdAtUtc:new Date().toISOString(),paymentMethod:1,cash:30,
       total:30,subtotal:30,change:0,items:Array.from({length:30},(_,i)=>({productName:'Producto '+i,quantity:1,unitPrice:1,lineTotal:1}))},{sample:true});
   });
   const longPdf=(await p.pdf({preferCSSPageSize:true,displayHeaderFooter:false})).toString('latin1');
   const pages=longPdf.match(/\/MediaBox\s*\[[^\]]+\]/g);
   assert.equal(pages.length,1);assert.ok(Number(pages[0].match(/[\d.]+/g)[3])*25.4/72>200);
   await p.click('#printReceipt');
   await p.waitForFunction(()=>!document.querySelector('#rollView').open);
   const longTicket=await p.evaluate(()=>window.lastTicket);
   assert.ok(longTicket.rows>tickets[1][3]);
   verifySpool(longTicket);
   console.log('UI PASS 30 productos en un solo recibo',pages[0]);
   // The 80 mm Epson must not print a fixed-size driver page. Exercise the actual cash example.
   await p.selectOption('#printerSelect','EPSON TM-T20III Receipt');
   assert.equal(await p.isVisible('#pos80MarginMm'),false);
   assert.match(await p.innerText('#printHelp'),/72 mm/);
   await p.selectOption('#samplePayment','cash');
   await p.click('#testPrint');await p.waitForSelector('#rollView[open]');
   assert.match(await p.innerText('#rollView'),/P-000151/);
   assert.match(await p.innerText('#rollView .slipTotal'),/20\.00/);
   await p.click('#printReceipt');
   await p.waitForFunction(()=>!document.querySelector('#rollView').open);
   const epson=await p.evaluate(()=>window.lastTicket);
   assert.equal(epson.printer,'EPSON TM-T20III Receipt');
   assert.equal(epson.mode,'windows');
   assert.equal(epson.pos80MarginMm,undefined);
   const cashBytes=Buffer.from(epson.raster,'base64');
   assert.equal(cashBytes.length,epson.rows*72);
   const top=Math.floor(cashBytes.findIndex(b=>b!==0)/72);
   assert.ok(top>=0 && top<=20,'El logo debe empezar en los primeros 2,5 mm de imagen');
   for(let y=0;y<epson.rows;y++){
     const line=cashBytes.subarray(y*72,(y+1)*72);
     assert.ok(!line.subarray(0,3).some(Boolean) && !line.subarray(69).some(Boolean),'Dejar al menos 3 mm libres a ambos lados');
   }
   assert.ok(epson.rows>700 && epson.rows<1150,'Largo de recibo, no de hoja');
   verifySpool(epson);
   if(process.env.YOVI_TEST_PREVIEWS){
     const proof=await p.evaluate(()=>window.proof);
     for(let i=0;i<proof.length;i+=3600)console.log('UI_cash_'+proof.slice(i,i+3600)+'!');
   }
   console.log('UI PASS Epson P-000151',epson.rows,'filas, margen superior',top,'puntos');
   // A truncated bitmap cannot reach the device. Keep the preview for recovery.
   await p.click('#testPrint');await p.waitForSelector('#rollView[open]');
   await p.evaluate(()=>{
     const proto=CanvasRenderingContext2D.prototype;
     const original=proto.getImageData;
     proto.getImageData=function(...args){
       const pixels=original.apply(this,args);
       if(pixels.width===576)pixels.data.fill(255,576*4*285);
       return pixels;
     };
     window.restoreCanvas=()=>{proto.getImageData=original};
   });
   await p.click('#printReceipt');
   await p.waitForSelector('#printWarning:not([hidden])');
   assert.match(await p.innerText('#printWarning'),/incompleto/);
   assert.equal(await p.evaluate(()=>thermal.length),4);
   await p.evaluate(()=>{
     restoreCanvas();
     marketPreferences.set('receiptMode','driver');
     marketPreferences.set('printer','POS-80-Series');
     marketDevices.request=async(type,data)=>{window.manual=data;return {submitted:true}};
   });
   await p.click('#printReceipt');
   await p.waitForFunction(()=>!document.querySelector('#rollView').open);
   assert.equal(await p.evaluate(()=>manual.mode==='driver' && !manual.raster),true);
   console.log('UI PASS recorte detectado sin enviar y controlador manual');
   assert.deepEqual(errors,[]);
   console.log('UI PASS permisos, navegación, conversación y diseño adaptable');
 }finally{await browser.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1}).finally(()=>server.kill());
