package pe.yovi.market;
import java.util.*;
import java.io.*;
import javax.net.ssl.SSLException;
import org.json.*;

public class MobileTest {
    static void check(boolean ok){if(!ok)throw new AssertionError("Fallo en el cliente móvil.");}
    static void blocked(LocalApi api,String path,int status) throws Exception {
        try { api.get(path);throw new AssertionError("Acceso inesperado"); }
        catch(LocalApi.Failure f){check(f.code==status);}
    }
    public static void main(String[] args)throws Exception{
        BufferedReader input=new BufferedReader(new InputStreamReader(System.in,java.nio.charset.StandardCharsets.UTF_8));
        JSONObject config=new JSONObject(input.readLine());
        String ip="127.0.0.1";
        int port=config.getInt("port");
        String[] code=config.getString("code").split("\\.");
        for(String addr:new String[]{"192.168.1.21","10.0.1.1","172.31.0.1"})check(LocalApi.privateIp(addr).equals(addr));
        for(String invalid:new String[]{"8.8.8.8","127.0.0.1","192.168.10.300","192.168.1.1/path","172.32.0.1"}){
            try{LocalApi.privateIp(invalid);throw new AssertionError();}catch(IllegalArgumentException ok){}
        }
        try {new LocalApi(ip,port,"0".repeat(64),null).get("session");throw new AssertionError("Certificado diferente aceptado");}
        catch(SSLException ok){}
        LocalApi pair=new LocalApi(ip,port,code[0],null);
        LocalApi.Link link=LocalApi.Link.decode(pair.exchange(code[0],code[1],null).encode());
        check(link.station.startsWith("M"));
        LocalApi api=new LocalApi(ip,port,code[0],link.token);
        blocked(api,"v1/owner/today",401);
        try{api.login(config.getString("cashier"),config.getString("cashierPin"));throw new AssertionError();}
        catch(LocalApi.Failure f){check(f.code==403);}
        api.login(config.getString("user"),config.getString("pin"));
        Summary today=Summary.load(api,0);
        check(today.raw.get("expected").toString().equals(config.get("expected").toString()));
        check(today.value("netProfit").equals(Summary.amountText(config.getJSONObject("report"),"netProfit")));
        check(today.value("revenue").equals(Summary.amountText(config.getJSONObject("report"),"revenue")));
        check(today.rate().equals("20 %"));
        check(today.boxes.length()>0);
        for(int i=1;i<4;i++)check(!Summary.load(api,i).range.isEmpty());
        blocked(api,"v1/owner/profit?period=invalid",400);
        for(String path:new String[]{"sales","owner/today","products","shifts","settings/network","v1/register"})blocked(api,path,403);
        for(String path:new String[]{"sales","v1/sales","owner/rate","session/password","shifts/open","settings/network/code"}){
            try{api.post(path,new JSONObject());throw new AssertionError("Escritura inesperada");}
            catch(LocalApi.Failure f){check(f.code==403);}
        }
        api.logout();
        blocked(api,"v1/owner/today",401);
        System.out.println("OK cliente Android, TLS, PIN, resumen y ganancias en cuatro periodos, solo lectura y bloqueo.");
    }
}
