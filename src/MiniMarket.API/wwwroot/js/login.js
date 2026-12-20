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
 $('pair').onsubmit=async e=>{
   e.preventDefault();
   try{
     await storeApi('settings/network/connect',Object.fromEntries(new FormData(e.target)));
     window.chrome.webview.postMessage('restart');
   }catch(error){note(error.message)}
 };
 let users=[];
 try{
   const state=await storeApi('session');
   if(!state.configured && state.cashier) throw Error('Crea primero una cuenta en la PC principal.');
   first=!state.configured;
   $('boxTitle').textContent='Caja '+state.station;
   if(first){
     $('welcome').textContent='Crea tu cuenta de administrador';
     $('submit').textContent='Crear cuenta e ingresar';
     $('hint').hidden=repeat.hidden=false;
     repeat.required=true;
   }else{
     try{users=JSON.parse(marketPreferences.get('users','[]'))}catch{}
     users.forEach(n=>$('known').append(new Option(n,n)));
     name.value=users[0]||'';
   }
   note('');form.hidden=false;
   (name.value?password:name).focus();
 }catch(error){
   note(error.message+' · Revisa la conexión con la PC principal.');
   if(window.chrome?.webview)try{$('pair').hidden=(await storeApi('settings/network')).role!=='caja'}catch{}
   return;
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
     const session=await storeApi('session');
     location.replace(!session.cashier && marketPreferences.get('summary.'+data.name,'')==='1'?'/assistant.html#resumen':'/pos.html');
   }catch(error){
     note(error.message);password.value=repeat.value='';password.focus();
     $('submit').disabled=false;
   }
 };
})();