const assert = require('node:assert/strict');
const {spawn} = require('node:child_process');
const {once} = require('node:events');
const {randomUUID} = require('node:crypto');
const fs = require('node:fs'), path = require('node:path'), os = require('node:os');
const root = path.resolve(__dirname,'..');
const folder = fs.mkdtempSync(path.join(os.tmpdir(),'yovi-test-'));
const url = 'http://127.0.0.1:' + (23000 + Math.floor(Math.random()*18000));
const user = {name:'Prueba',password:randomUUID()};
let server, cookie='';
async function start(dll) {
  cookie = '';
  const file = path.resolve(dll);
  assert.ok(fs.existsSync(file));
  server = spawn('dotnet',[file,'--urls',url],{
    windowsHide:true,cwd:path.join(root,'src/MiniMarket.API'),stdio:['ignore','ignore','inherit'],
    env:{...process.env,YOVI_GEMINI_API_KEY:'',StorageSettingsFile:path.join(folder,'settings.json'),
      ConnectionStrings__MiniMarket:'Data Source='+path.join(folder,'test.db')}});
  for (let i=0;i<150 && server.exitCode===null;i++) {
    try { if ((await fetch(url+'/api/health')).ok) {
      assert.ok(fs.existsSync(path.join(folder,'test.db')));
      return;
    }} catch {}
    await new Promise(r=>setTimeout(r,200));
  }
  throw Error('No se inició la API aislada');
}
async function stop(){
  if (server && server.exitCode===null) {
    const closed=once(server,'exit');
    server.kill(); await closed;
  }
}
async function request(route, data, status, method = data ? 'POST' : 'GET') {
  const r = await fetch(url+'/api/'+route,{method,headers:{cookie,'Content-Type':'application/json'},
    body:data && JSON.stringify(data),signal:AbortSignal.timeout(15000)});
  const content = await r.text();
  if (status) assert.equal(r.status,status,route+' '+r.status+' '+content.slice(0,200));
  else assert.ok(r.ok,route+' '+r.status+' '+content.slice(0,200));
  if (route==='session/login') cookie=r.headers.get('set-cookie').split(';')[0];
  return content ? JSON.parse(content) : null;
}
const sale = (items,amountReceived) => ({items,paymentMethod:1,amountReceived,requestId:randomUUID()});
module.exports={start,stop,user,request,sale,folder,url,sessionCookie:()=>cookie};
