(async()=>{
 const $=id=>document.getElementById(id);
 $('pattern').innerHTML=Array.from({length:42},(_,i)=>'<span style="transform:rotate('+(i*71%62-31)+'deg)">'+ic(['bread','heart','basket','milk','apple','leaf','cookie','cart','bottle','star','cash'][i*7%11])+'</span>').join('');
 const name=$('account'),password=$('secret'),repeat=$('repeat'),form=$('signin');
 const note=text=>$('pinMessage').textContent=text;
 let target=password,first=false;
 password.onfocus=repeat.onfocus=e=>{target=e.target};
 for(const k of '1 2 3 4 5 6 7 8 9 back 0 arrow'.split(' ')){
   const button=document.createElement('button');
   button.type='button';
   button.setAttribute('aria-label',k==='back'?'Borrar':k==='arrow'?'Continuar':k);
   button.innerHTML=k.length>1?ic(k):k;
   button.onclick=()=>{
     if(k==='arrow'){
       if(first && target!==repeat){repeat.focus();return;}
       form.requestSubmit();return;
     }
     target.focus();
     target.value=k==='back'?target.value.slice(0,-1):(target.value+k).slice(0,256);
   };
   $('pad').append(button);
 }
 const pair=$('pair'),offline=$('offlinePanel');
 let users=[],retryTimer,network;
 function editConnection(){
   clearTimeout(retryTimer);
   offline.hidden=true;
   pair.hidden=false;
   $('pairAddress').value=network.address||'';
   $('testConnection').hidden=$('backToRetry').hidden=!network.paired;
   if(network.station){
     $('pairTitle').textContent='Conexión de '+network.station;
     $('pairHelp').textContent=(network.paired?'Si cambió la IP, verifícala sin pedir otro código. ':'')+
       'Para renovar el enlace, elige «Volver a enlazar» en '+network.station+' de la PC principal.';
   }
   note('');
 }
 $('editConnection').onclick=editConnection;
 $('backToRetry').onclick=()=>{pair.hidden=true;connect()};
 $('testConnection').onclick=async()=>{
   $('testConnection').disabled=true;
   try{
     const result=await storeApi('settings/network/test',{address:$('pairAddress').value.trim()});
     network.address=result.address;
     pair.hidden=true;
     await connect();
   }catch(error){note(error.message)}
   finally{$('testConnection').disabled=false}
 };
 pair.onsubmit=async e=>{
   e.preventDefault();
   if($('linkButton').disabled)return;
   if(network?.paired&&!confirm('¿Renovar el enlace de '+network.station+' y reiniciar YOVI?'))return;
   $('linkButton').disabled=true;
   try{
     await storeApi('settings/network/connect',Object.fromEntries(new FormData(pair)));
     window.chrome.webview.postMessage('restart');
   }catch(error){note(error.message);$('linkButton').disabled=false}
 };
 async function connect(){
   clearTimeout(retryTimer);
   let state;
   try{
     state=await storeApi('session');
   }catch(error){
     if(!pair.hidden)return;
     if(window.chrome?.webview)try{network=await storeApi('settings/network')}catch{}
     if(network?.role==='caja'){
       if(!network.paired)return editConnection();
       $('savedConnection').textContent='Enlace guardado · '+network.station+' · '+network.address;
       offline.hidden=false;
     }
     note(error.message);
     retryTimer=setTimeout(connect,5000);
     return;
   }
   if(!pair.hidden)return;
   offline.hidden=true;
   $('boxTitle').textContent='Caja '+state.station;
   if(!state.configured && state.cashier){
     note('Crea la primera cuenta en la PC principal. Esta caja volverá a comprobarlo automáticamente.');
     retryTimer=setTimeout(connect,5000);
     return;
   }
   first=!state.configured;
   if(first){
     $('welcome').textContent='Crea tu cuenta de administrador';
     $('submit').textContent='Crear cuenta e ingresar';
     $('hint').hidden=repeat.hidden=false;
     repeat.required=true;
   }else{
     if(state.station!=='P0001'){
       $('hint').textContent='Usa tu usuario y PIN de la PC principal. El código de enlace solo sirve para conectar la caja.';
       $('hint').hidden=false;
     }
     try{users=JSON.parse(marketPreferences.get('users','[]'))}catch{}
     users.forEach(n=>$('known').append(new Option(n,n)));
     name.value=users[0]||'';
   }
   note('');form.hidden=false;
   (name.value?password:name).focus();
 }
 form.onsubmit=async e=>{
   e.preventDefault();
   if($('submit').disabled)return;
   const data={name:name.value.trim(),password:password.value};
   $('submit').disabled=true;
   try{
     if(first){
       if(password.value!==repeat.value)throw Error('Las claves no coinciden.');
       await storeApi('operators',data);first=false;
     }
     await storeApi('session/login',data);
     marketPreferences.set('users',JSON.stringify([...new Set([data.name,...users])].slice(0,12)));
     try {sessionStorage.removeItem('yovi.shown')} catch {}
     location.replace('/pos.html');
   }catch(error){
     note(error.message);password.value=repeat.value='';password.focus();
     $('submit').disabled=false;
   }
 };
 await connect();
})();