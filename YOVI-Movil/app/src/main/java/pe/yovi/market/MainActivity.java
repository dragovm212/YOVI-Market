package pe.yovi.market;

import android.os.*;
import android.text.InputType;
import android.view.*;
import android.view.inputmethod.*;
import android.widget.*;
import java.time.LocalTime;
import java.time.format.DateTimeFormatter;
import java.util.concurrent.*;
import java.util.function.Consumer;
import org.json.*;
import javax.net.ssl.SSLException;

// The phone only reads owner summaries. No business database or offline copy of financial reports.
public final class MainActivity extends Ui {
    private final ExecutorService worker=Executors.newSingleThreadExecutor();
    private final Handler ui=new Handler(Looper.getMainLooper());
    private Vault vault;
    private LocalApi.Link link;
    private LocalApi api;
    private boolean busy,foreground;
    private int generation;
    private Summary summary;
    private String updated="";
    private final Runnable refresh=()->{if(foreground && api!=null && !busy)fetch(0,true);};
    private final Runnable timeout=()->{if(api!=null)lock("Sesión bloqueada por inactividad.");};

    @Override protected void onCreate(Bundle saved){
        super.onCreate(saved);
        vault=new Vault(this);
    }
    @Override protected void onStart(){
        super.onStart();
        foreground=true;
        begin(false,null);
        text(body,"Preparando el acceso…",16,SUB,false);
        execute(()->{
            String data=vault.read("link");
            return data==null?null:LocalApi.Link.decode(data);
        },value->{link=value;if(link==null)pair();else login("");},error->{
            body.removeAllViews();
            text(body,"No se pudo abrir el enlace guardado.",18,INK,true);
            space(body,14);button(body,"Volver a enlazar",true,this::pair);
        });
    }
    @Override public void onUserInteraction(){
        super.onUserInteraction();
        if(api!=null)armLock();
    }
    private void armLock(){ui.removeCallbacks(timeout);ui.postDelayed(timeout,180000);}
    @Override protected void onStop(){
        foreground=false;
        clearSession();
        root.removeAllViews();
        super.onStop();
    }
    @Override protected void onDestroy(){worker.shutdown();super.onDestroy();}
    private void clearSession(){
        generation++;busy=false;
        ui.removeCallbacks(timeout);ui.removeCallbacks(refresh);
        LocalApi old=api;api=null;summary=null;updated="";
        if(old!=null)worker.execute(old::logout);
    }
    private void lock(String message){
        clearSession();login(message);
    }
    private void hideKeyboard(){
        InputMethodManager keyboard=(InputMethodManager)getSystemService(INPUT_METHOD_SERVICE);
        if(keyboard!=null)keyboard.hideSoftInputFromWindow(root.getWindowToken(),0);
    }
    private static String message(Exception error){
        if(error instanceof LocalApi.Failure)return error.getMessage();
        if(error instanceof SSLException)return "No se pudo verificar la PC principal. Comprueba la IP, el código y la fecha del teléfono.";
        if(error instanceof JSONException || error instanceof NumberFormatException)return "Revisa que la PC tenga la versión de YOVI con acceso móvil.";
        if(error instanceof IllegalArgumentException)return error.getMessage();
        if(error instanceof java.security.GeneralSecurityException)return "Android no pudo proteger el enlace. Revisa el bloqueo del equipo.";
        return "Sin conexión. Usa el wifi de la tienda y deja YOVI abierto en la PC principal.";
    }
    private <T> void execute(Callable<T> task,Consumer<T> success,Consumer<Exception> failure){
        if(busy||!foreground)return;
        int version=generation;
        busy=true;progress.setVisibility(View.VISIBLE);note("");
        worker.execute(()->{
            try {
                T result=task.call();
                ui.post(()->{
                    if(!foreground||generation!=version)return;
                    busy=false;progress.setVisibility(View.INVISIBLE);success.accept(result);
                });
            }catch(Exception error){
                ui.post(()->{
                    if(!foreground||generation!=version)return;
                    busy=false;progress.setVisibility(View.INVISIBLE);failure.accept(error);
                });
            }
        });
    }
    private void pair(){
        if(busy)return;
        begin(false,null);
        boolean known=link!=null;
        space(body,10);
        text(body,known?"Revisar enlace":"Conecta tu tienda",26,INK,true);
        space(body,8);
        text(body,"Usa el wifi de la tienda. En la PC principal entra como dueño en Configuración → Red local.",16,SUB,false);
        space(body,18);
        LinearLayout c=card(body);
        text(c,known?"Celular "+link.station:"Enlazar celular del dueño",18,INK,true);
        EditText ip=input(c,"IPv4 de la PC principal","192.168.1.20",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_URI);
        if(known)ip.setText(link.address);
        EditText code=input(c,known?"Código nuevo (solo para renovar)":"Código de un solo uso","Pega el código completo",
            InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS|InputType.TYPE_TEXT_VARIATION_VISIBLE_PASSWORD);
        code.setImeOptions(EditorInfo.IME_ACTION_DONE);
        space(c,9);
        text(c,known?"Si solo cambió la IP, deja el código vacío. Para renovar, elige «Volver a enlazar» junto a "+link.station+" en la PC.":
            "Pulsa «Enlazar celular del dueño» en la PC y copia el código. Vence en 5 minutos.",14,SUB,false);
        space(c,18);
        button(c,known?"Verificar y guardar":"Enlazar celular",true,()->{
            if(busy)return;
            String address=ip.getText().toString(), secret=code.getText().toString().trim();
            LocalApi.Link previous=link;
            hideKeyboard();
            execute(()->{
                LocalApi.Link result;
                if(previous!=null && secret.isEmpty()){
                    result=new LocalApi.Link(LocalApi.privateIp(address),previous.fingerprint,previous.token,previous.station);
                    JSONObject state=new LocalApi(result).get("session");
                    if(!previous.station.equals(state.getString("station")))throw new IllegalArgumentException("Esta IP no corresponde al enlace.");
                }else result=LocalApi.pair(address,secret,previous);
                vault.save("link",result.encode());
                return result;
            },saved->{link=saved;code.setText("");login("");},error->note(message(error)));
        });
        if(known){space(c,9);button(c,"Volver al acceso",false,()->{if(!busy)login("");});}
        space(body,18);text(body,"Solo lectura · Los datos permanecen en la PC principal.",14,SUB,false);
    }
    private void login(String info){
        begin(false,null);
        if(!info.isEmpty())note(info);
        space(body,16);
        text(body,"Bienvenido",28,INK,true);
        space(body,7);text(body,"Consulta las ventas y ganancias de tu tienda.",16,SUB,false);
        space(body,20);
        LinearLayout form=card(body);
        text(form,"Acceso del dueño",19,INK,true);
        EditText user=input(form,"Usuario","Nombre de la cuenta",
            InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        EditText pin=input(form,"PIN o contraseña","Clave de la PC principal",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
        pin.setImeOptions(EditorInfo.IME_ACTION_DONE);
        space(form,20);
        Button enter=button(form,"Ver mi resumen",true,()->{
            if(busy)return;
            String account=user.getText().toString().trim(), pass=pin.getText().toString();
            if(account.isEmpty()||pass.isEmpty()){note("Ingresa el usuario y la clave del dueño.");return;}
            pin.setText("");hideKeyboard();
            LocalApi.Link current=link;
            execute(()->{
                LocalApi client=new LocalApi(current);
                client.login(account,pass);
                return client;
            },client->{
                api=client;armLock();begin(true,()->lock(""));
                text(body,"Consultando la PC principal…",16,SUB,false);
                fetch(0,false);
            },error->note(message(error)));
        });
        pin.setOnEditorActionListener((v,action,e)->{if(action==EditorInfo.IME_ACTION_DONE){enter.performClick();return true;}return false;});
        space(body,24);text(body,"Enlace guardado · "+link.station+" · "+link.address,14,SUB,true);
        space(body,10);button(body,"Revisar conexión",false,this::pair);
    }
    private void retryLater(){
        ui.removeCallbacks(refresh);
        if(summary!=null && summary.period==0)ui.postDelayed(refresh,45000);
    }
    private void fetch(int period,boolean automatic){
        if(api==null||busy)return;
        LocalApi client=api;
        ui.removeCallbacks(refresh);
        execute(()->Summary.load(client,period),result->{
            int offset=automatic?scroll.getScrollY():0;
            summary=result;
            updated=LocalTime.now().format(DateTimeFormatter.ofPattern("HH:mm:ss"));
            drawSummary();
            scroll.post(()->scroll.scrollTo(0,offset));
            retryLater();
        },error->{
            if(error instanceof LocalApi.Failure && (((LocalApi.Failure)error).code==401||((LocalApi.Failure)error).code==403)){
                lock(message(error));return;
            }
            if(summary==null){
                body.removeAllViews();
                button(body,"Volver a intentar",true,()->fetch(period,false));
            }
            note(message(error)+(summary==null?"":" Sigues viendo «"+Summary.LABELS[summary.period]+"» de las "+updated+"."));
            retryLater();
        });
    }
    private void drawSummary(){
        body.removeAllViews();
        Summary s=summary;
        LinearLayout head=box(body,true);
        LinearLayout heading=box(head,false);flex(heading,0);
        text(heading,"Resumen",25,INK,true);
        text(heading,"Actualizado a las "+updated,13,SUB,false);
        button(head,"Actualizar",false,()->fetch(s.period,false));
        space(body,15);
        LinearLayout tabs=box(body,true);
        for(int i=0;i<Summary.LABELS.length;i++){
            int index=i;
            Button item=button(tabs,Summary.LABELS[i],s.period==i,()->fetch(index,false));
            pad(item,2,7);item.setTextSize(14);item.setSelected(s.period==i);
            flex(item,i==0?0:5);
        }
        space(body,12);
        text(body,s.range+"   ·   Todas las cajas",14,SUB,true);space(body,12);
        LinearLayout hero=box(body,false);shape(hero,0xff083e38,0,21);pad(hero,20,20);
        text(hero,"Ganancia neta",16,0xffbcf6dd,true);
        TextView profit=text(hero,s.value("netProfit"),35,PAPER,true);fit(profit,35);
        space(hero,10);
        int count=s.report.optInt("salesCount");
        text(hero,s.value("revenue")+" en ventas  ·  "+count+(count==1?" venta":" ventas"),15,PAPER,false);
        if(s.missingCosts()){
            space(body,10);
            TextView note=text(body,"Hay productos vendidos con costo cero. La ganancia puede estar sobreestimada.",14,WARN,false);
            shape(note,0xffffedda,0,11);pad(note,12,10);
        }
        space(body,12);
        LinearLayout digital=box(body,true);
        tile(digital,"Yape",s.value("yape"),0);
        tile(digital,"Plin",s.value("plin"),10);
        if(s.period==0){
            space(body,10);
            LinearLayout cash=card(body);
            line(cash,"Efectivo en caja",Summary.amountText(s.raw,"expected"),true);
            text(cash,s.boxes.length()==0?"Sin turnos abiertos":"Suma de los turnos abiertos",13,SUB,false);
            for(int i=0;i<s.boxes.length();i++){
                JSONObject b=s.boxes.optJSONObject(i);
                line(cash,b.optString("station")+"  ·  "+b.optString("cashier"),Summary.amountText(b,"expected"),false);
            }
        }
        block(body,"Cómo se obtuvo la ganancia");
        LinearLayout detail=card(body);
        line(detail,"Ventas con fiados",s.value("revenue"),false);
        line(detail,"Costo de lo vendido",Summary.money(Summary.amount(s.report,"cost").negate()),false);
        line(detail,"Ganancia bruta",s.value("grossProfit"),true);
        divider(detail);
        line(detail,"Gastos",Summary.money(Summary.amount(s.report,"expensesTotal").negate()),false);
        line(detail,"Mermas",Summary.money(Summary.amount(s.report,"waste").negate()),false);
        line(detail,"Ganancia neta",s.value("netProfit"),true);
        space(body,12);
        LinearLayout reference=card(body);
        line(reference,"Estimación al "+s.rate(),Summary.amountText(s.raw,"estimate"),true);
        text(reference,"Referencia sobre las ventas con el porcentaje actual de la tienda. La ganancia neta se calcula con los costos registrados.",14,SUB,false);
        block(body,"Cobros y fiados");
        LinearLayout methods=card(body);
        line(methods,"Efectivo cobrado",s.value("cash"),false);
        line(methods,"Tarjetas",s.value("card"),false);
        if(Summary.amount(s.report,"otherWallet").signum()!=0)line(methods,"Otras billeteras",s.value("otherWallet"),false);
        line(methods,"Fiados",s.value("credit"),false);
        if(s.period==0){
            block(body,"Atención de hoy");
            group("Stock bajo",s.low,s.raw.optInt("lowCount"),0);
            group("Vencidos y próximos 14 días",s.dated,s.raw.optInt("datedCount"),1);
            group("Ventas en espera",s.holds,s.raw.optInt("holdsCount"),2);
        }
        space(body,16);
        text(body,s.period==0?"Solo lectura · Se actualiza cada 45 segundos.":"Solo lectura · Periodo según la fecha de la principal.",13,SUB,false);
        space(body,16);
    }
    private void tile(LinearLayout parent,String label,String value,int left){
        LinearLayout c=card(parent);flex(c,left);
        text(c,label,14,SUB,true);fit(text(c,value,20,INK,true),20);
    }
    private void group(String title,JSONArray rows,int count,int type){
        LinearLayout c=card(body);
        line(c,title,String.valueOf(count),true);
        for(int i=0;i<rows.length();i++){
            JSONObject row=rows.optJSONObject(i);
            String label=row.optString("name"), value;
            if(type==0)value=row.optString("stock")+(row.optBoolean("byWeight")?" kg":" und.");
            else if(type==1){
                String d=row.optString("expiresOn");
                int cmp=d.compareTo(summary.raw.optString("day"));
                value=cmp<0?"Vencido":cmp==0?"Hoy":Summary.date(d);
            }else{
                label=row.optString("station")+" · "+row.optString("cashier");
                value=Summary.money(java.math.BigDecimal.valueOf(row.optLong("totalCents"),2));
            }
            line(c,label,value,false);
        }
        if(count>rows.length())text(c,"Mostrando "+rows.length()+" de "+count+".",13,SUB,false);
        space(body,10);
    }
}
