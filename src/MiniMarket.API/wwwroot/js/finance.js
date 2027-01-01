// Shared controls for the two financial pages. Committed amounts always come from the local API.
const fin = (() => {
  const $ = id => document.getElementById(id);
  const { money, escapeHtml:esc } = marketFormat;
  function date(value) {
    return new Date(value.endsWith('Z') ? value : value+'Z').toLocaleString('es-PE',
      { day:'2-digit',month:'short',year:'numeric',hour:'2-digit',minute:'2-digit',timeZone:window.marketTimeZone });
  }
  function line(label, value, strong=false) {
    return '<div class="entry'+(strong?' emphasis':'')+'"><span>'+esc(label)+'</span><strong>'+esc(value)+'</strong></div>';
  }
  function notice(text, error=false) {
    $('notice').textContent=text;
    $('notice').classList.toggle('error',error);
  }
  const editor=$('editor'), input=$('value'), submit=$('commit'), reason=$('reason');
  let submitting=false, loading=false, render;
  async function refresh(feedback='') {
    if(loading || editor.open) return;
    loading=true;
    $('reload').disabled=true;
    try {
      await render();
      notice(feedback);
    } catch(e) {
      notice((feedback?feedback+' ':'')+(e instanceof TypeError?'Sin conexión con la caja principal. Actualiza para ver los importes actuales.':e.message), true);
    } finally {
      loading=false;
      $('reload').disabled=false;
    }
  }
  $('reload').onclick=()=>refresh();
  $('cancel').onclick=()=>editor.close();
  editor.oncancel=e=>{if(submitting)e.preventDefault()};
  function edit({title, info, label, action, value='', max=999999999, movement=false, preview, confirmText, save}) {
    if(submitting || editor.open || loading)return;
    $('editTitle').textContent=title;
    $('editInfo').textContent=info;
    $('valueLabel').textContent=label;
    $('editError').textContent='';
    input.max=max;
    input.min=movement?0.01:0;
    input.value=value;
    reason.required=movement;
    reason.value='';
    $('reasonRow').hidden=!movement;
    submit.textContent=action;
    input.oninput=()=>{ $('preview').textContent=preview && input.validity.valid ? preview(input.valueAsNumber) : ''; };
    input.oninput();
    $('editForm').onsubmit=async e=>{
      e.preventDefault();
      const amount=input.valueAsNumber;
      if(submitting || !input.validity.valid)return;
      if(movement && !reason.value.trim()){ $('editError').textContent='Escribe el motivo.';return; }
      if(confirmText && !confirm(confirmText(amount,reason.value.trim())))return;
      submitting=submit.disabled=$('cancel').disabled=input.disabled=reason.disabled=true;
      try {
        const message=await save(amount,reason.value.trim());
        editor.close();
        await refresh(message);
      } catch(error) {
        $('editError').textContent=error instanceof TypeError ?
          'No se pudo confirmar. Revisa el historial de caja antes de repetir el movimiento.':error.message;
      } finally { submitting=submit.disabled=$('cancel').disabled=input.disabled=reason.disabled=false; }
    };
    editor.showModal();
    input.focus();input.select();
  }
  function start(handler,live=false) {
    storeSession.then(async session=>{
      if(!session)return;
      render=()=>handler(session);
      await refresh();
      if(live)setInterval(()=>{if(!document.hidden && !editor.open)refresh()},30000);
    });
  }
  return {$,money,esc,date,line,edit,start,refresh};
})();
