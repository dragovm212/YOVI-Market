(async()=>{
 const $=id=>document.getElementById(id);
 $('appearanceMode').value=marketAppearance.mode;
 $('appearanceMode').onchange=e=>marketAppearance.setMode(e.target.value);
 const session=await storeSession;
 if(!session)return;
 $('startSummary').hidden=false;
 const setting='summary.'+session.name;
 $('onEntry').checked=marketPreferences.get(setting,'1')==='1';
 $('onEntry').onchange=()=>marketPreferences.set(setting,$('onEntry').checked?'1':'0');
 if(session.cashier)return;
 const choice=cloudPreference(session);
 const autoKey='alerts.gemini.'+session.station+'.'+session.name;
 const daily=$('dailyGemini');
 function sync(){
   daily.disabled=choice.read()!=='always';
   daily.checked=!daily.disabled&&marketPreferences.get(autoKey,'0')==='1';
 }
 daily.onchange=()=>{
   const saved=marketPreferences.set(autoKey,daily.checked?'1':'0');
   sync();$('policyStatus').textContent=saved?'Preferencia de apertura guardada.':'No se pudo guardar la preferencia.';
 };
 const policy=$('cloudPolicy');
 policy.value=choice.read();sync();
 policy.onchange=()=>{
   const saved=choice.write(policy.value);
   if(!saved)policy.value=choice.read();
   if(choice.read()!=='always')marketPreferences.set(autoKey,'0');
   sync();
   $('policyStatus').textContent=saved?'Preferencia guardada para este usuario en esta PC.':'No se pudo guardar el permiso. Comprueba el almacenamiento local.';
 };
 $('preferencesNav').hidden=$('geminiTab').hidden=false;
 function panel(){
   const ai=location.hash==='#gemini';
   $('general').hidden=ai;$('gemini').hidden=!ai;
   for(const a of $('preferencesNav').querySelectorAll('a')){
     if(a.hash===(ai?'#gemini':'#general'))a.setAttribute('aria-current','page');
     else a.removeAttribute('aria-current');
   }
   scrollTo(0,0);
 }
 addEventListener('hashchange',panel);panel();
 async function state(){
   const status=await storeApi('gemini');
   $('apiStatus').textContent=status.enabled?'· Clave configurada':'· Sin clave';
   $('saveKey').hidden=!status.canStore;
   $('removeKey').hidden=!status.saved;
   $('testKey').disabled=!status.enabled;
   if(!status.canStore)$('keyMessage').textContent='Para guardar una clave abre la aplicación de Windows en la PC principal.';
 }
 async function changeKey(remove){
   if(remove&&!confirm('¿Quitar la clave guardada en Windows?'))return;
   const key=$('apiSecret').value.trim();$('apiSecret').value='';
   try{
     await storeApi('gemini/key',{remove,key:remove?null:key});
     await state();
     $('keyMessage').textContent=remove?'Se quitó la clave guardada.':'Clave guardada. Pulsa Probar conexión.';
   }catch(e){$('keyMessage').textContent=e.message}
 }
 $('saveKey').onsubmit=e=>{e.preventDefault();changeKey(false)};
 $('removeKey').onclick=()=>changeKey(true);
 $('testKey').onclick=async()=>{
   $('testKey').disabled=true;$('keyMessage').textContent='Comprobando conexión con Google…';
   try{$('keyMessage').textContent=(await storeApi('gemini/test',{})).message}
   catch(e){$('keyMessage').textContent=e.message}
   finally{$('testKey').disabled=false}
 };

 state().catch(e=>$('keyMessage').textContent=e.message);
})();
