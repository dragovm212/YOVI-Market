import java.io.File;
import java.net.URL;
import java.lang.reflect.*;

// Run outside the APK with the project's Android stubs and synthetic store data.
public final class OwnerScreenTest {
    static void set(Object target,String property,Object value)throws Exception{
        Field f=target.getClass().getDeclaredField(property);
        f.setAccessible(true);
        f.set(target,value);
    }
    public static void main(String[] args)throws Exception{
        URL[] urls={new File(args[0]).toURI().toURL(),new File(args[1]).toURI().toURL(),new File(args[2]).toURI().toURL()};
        for(int level:new int[]{26,36}){
            try(ScreenTest loader=new ScreenTest(urls)){
                ScreenTest.texts.clear();ScreenTest.buttons.clear();ScreenTest.listeners.clear();
                loader.loadClass("android.os.Build$VERSION").getField("SDK_INT").set(null,level);
                Object app=loader.loadClass("pe.yovi.market.MainActivity").getConstructor().newInstance();
                ScreenTest.call(app,"onCreate",(Object)null);
                ScreenTest.call(app,"pair");
                ScreenTest.verify(ScreenTest.texts.contains("Enlazar celular"),"Falta enlace");
                var link=loader.loadClass("pe.yovi.market.LocalApi$Link").getDeclaredConstructors()[0];
                link.setAccessible(true);
                set(app,"link",link.newInstance("192.168.1.15","0".repeat(64),"0".repeat(64),"M0001"));
                ScreenTest.call(app,"login","");
                ScreenTest.verify(ScreenTest.texts.contains("Ver mi resumen"),"Falta inicio de sesión");
                String response="""
                    {"day":"2026-12-30","from":"2026-12-01","to":"2026-12-30","expected":14,
                     "estimate":20,"percent":20,"report":{"netProfit":15.25,"grossProfit":20,"revenue":100,
                     "expensesTotal":4,"waste":0.75,"cost":80,"yape":10,"plin":20,"credit":4,"cash":66,
                     "card":0,"otherWallet":0,"linesWithoutCost":1,"salesCount":3},
                     "boxes":[{"station":"P0001","cashier":"Cajero","expected":14}],
                     "lowCount":1,"low":[{"name":"Arroz","byWeight":true,"stock":2}],
                     "datedCount":1,"dated":[{"name":"Leche","expiresOn":"2026-12-30"}],
                     "holdsCount":1,"holds":[{"station":"P0001","totalCents":350,"cashier":"Cajero"}]}
                    """;
                Object json=loader.loadClass("org.json.JSONObject").getConstructor(String.class).newInstance(response);
                var ctor=loader.loadClass("pe.yovi.market.Summary").getDeclaredConstructors()[0];
                ctor.setAccessible(true);
                for(int n=0;n<4;n++){
                    ScreenTest.texts.clear();
                    set(app,"summary",ctor.newInstance(json,n));
                    ScreenTest.call(app,"drawSummary");
                    ScreenTest.verify(ScreenTest.texts.contains("S/ 15.25")&&ScreenTest.texts.contains("S/ 20.00"),"Ganancia y estimación");
                    ScreenTest.verify(ScreenTest.texts.contains("Arroz")== (n==0),"Alertas solo en el día");
                    ScreenTest.verify(ScreenTest.texts.contains("Efectivo en caja")== (n==0),"Efectivo solo en el día");
                }
                ScreenTest.call(app,"onStop");ScreenTest.call(app,"onDestroy");
                System.out.println("OK pantallas simuladas Android API "+level+" · enlace, acceso, ganancias y alertas.");
            }
        }
    }
}
