package pe.yovi.market;

import org.json.JSONObject;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.cert.CertificateException;
import java.security.cert.X509Certificate;
import java.util.Locale;
import javax.net.ssl.*;

// One pinned TLS origin. Credentials and cookies never follow redirects or a proxy.
final class LocalApi {
    static final class Failure extends IOException {
        final int code;
        Failure(int code, String message) { super(message); this.code = code; }
    }
    static final class Link {
        final String address, fingerprint, token, station;
        Link(String address, String fingerprint, String token, String station) {
            this.address = address;
            this.fingerprint = fingerprint;
            this.token = token;
            this.station = station;
        }
        String encode() throws Exception {
            return new JSONObject().put("address",address).put("fingerprint",fingerprint)
                .put("token",token).put("station",station).toString();
        }
        static Link decode(String data) throws Exception {
            JSONObject j = new JSONObject(data);
            return new Link(j.getString("address"),j.getString("fingerprint"),j.getString("token"),j.getString("station"));
        }
    }
    private final String origin;
    private final SSLSocketFactory tls;
    private final String token;
    private volatile String cookie;
    private final String address;

    static String privateIp(String input) {
        String ip = input.trim();
        String[] parts = ip.split("\\.", -1);
        if (parts.length == 4) {
            boolean valid = true;
            for (String part:parts)
                if (!part.matches("0|[1-9][0-9]{0,2}") || Integer.parseInt(part)>255) valid = false;
            if (valid && (ip.startsWith("192.168.") || ip.startsWith("10.") ||
                (parts[0].equals("172") && Integer.parseInt(parts[1])>=16 && Integer.parseInt(parts[1])<=31))) return ip;
        }
        throw new IllegalArgumentException("Escribe la IPv4 de la principal, por ejemplo 192.168.1.20.");
    }

    LocalApi(Link link) throws Exception {
        this(privateIp(link.address),17837,link.fingerprint,link.token);
    }

    // The loopback test uses a temporary port and an isolated primary.
    LocalApi(String ip, int port, String fingerprint, String token) throws Exception {
        address = ip;
        origin = "https://" + ip + ":" + port + "/api/";
        this.token = token;
        if (!fingerprint.matches("[A-Fa-f0-9]{64}")) throw new IllegalArgumentException("Revisa el código de enlace.");
        byte[] pin = new byte[32];
        for (int i=0;i<pin.length;i++) pin[i]=(byte)Integer.parseInt(fingerprint.substring(i*2,i*2+2),16);
        SSLContext ssl = SSLContext.getInstance("TLS");
        ssl.init(null, new TrustManager[]{new X509TrustManager() {
            public void checkServerTrusted(X509Certificate[] chain, String auth) throws CertificateException {
                if (chain == null || chain.length == 0) throw new CertificateException();
                chain[0].checkValidity();
                try {
                    if (!MessageDigest.isEqual(pin, MessageDigest.getInstance("SHA-256").digest(chain[0].getEncoded())))
                        throw new CertificateException("Certificado diferente.");
                } catch (java.security.NoSuchAlgorithmException e) { throw new CertificateException(e); }
            }
            public void checkClientTrusted(X509Certificate[] chain,String auth) throws CertificateException { throw new CertificateException(); }
            public X509Certificate[] getAcceptedIssuers(){return new X509Certificate[0];}
        }}, null);
        tls = ssl.getSocketFactory();
    }

    static Link pair(String input, String code, Link previous) throws Exception {
        String ip=privateIp(input);
        String key=code.trim().toUpperCase(Locale.ROOT);
        if (!key.matches("[A-F0-9]{64}\\.[A-F0-9]{32}"))
            throw new IllegalArgumentException("Copia el código completo de la PC principal.");
        String pin=key.substring(0,64);
        LocalApi client=new LocalApi(ip,17837,pin,null);
        return client.exchange(pin,key.substring(65),previous);
    }

    Link exchange(String pin,String secret,Link previous) throws Exception {
        JSONObject request=new JSONObject().put("code",secret);
        if(previous!=null)request.put("station",previous.station);
        JSONObject json=post("lan/mobile-pair", request);
        String id=json.getString("station"), key=json.getString("token");
        if (!id.matches("M[0-9]{4}") || !key.matches("[0-9A-Fa-f]{64}") ||
            (previous!=null && !previous.station.equals(id))) throw new IOException("Enlace incorrecto.");
        return new Link(address,pin,key,id);
    }

    String login(String name,String password) throws Exception {
        cookie=null;
        String user=post("session/login",new JSONObject().put("name",name).put("password",password)).getString("name");
        if(cookie==null)throw new Failure(401,"Vuelve a iniciar sesión.");
        return user;
    }
    void logout() {
        try { if(cookie!=null)post("session/logout",new JSONObject()); }
        catch (Exception ignored) { }
        finally { cookie=null; }
    }
    JSONObject get(String path) throws Exception { return new JSONObject(send(path,null)); }
    JSONObject post(String path,JSONObject body) throws Exception {return new JSONObject(send(path,body.toString()));}
    private String send(String path,String body) throws Exception {
        HttpsURLConnection c=(HttpsURLConnection)new URL(origin+path).openConnection(Proxy.NO_PROXY);
        c.setSSLSocketFactory(tls);
        // The self-signed server is identified by the paired certificate, not its changing LAN IP.
        c.setHostnameVerifier((host,session)->address.equals(host));
        c.setInstanceFollowRedirects(false);
        c.setUseCaches(false);
        c.setConnectTimeout(5500); c.setReadTimeout(12000);
        c.setRequestProperty("Accept","application/json");
        if(token!=null)c.setRequestProperty("Authorization","Bearer "+token);
        if(cookie!=null)c.setRequestProperty("Cookie",cookie);
        try {
            if(body!=null) {
                byte[] bytes=body.getBytes(StandardCharsets.UTF_8);
                c.setRequestMethod("POST");
                c.setDoOutput(true);
                c.setFixedLengthStreamingMode(bytes.length);
                c.setRequestProperty("Content-Type","application/json");
                try(OutputStream out=c.getOutputStream()){out.write(bytes);}
            }
            int status=c.getResponseCode();
            boolean ok=status>=200 && status<300;
            String data=read(ok?c.getInputStream():c.getErrorStream());
            if(!ok) {
                String message=null;
                try {message=new JSONObject(data).optString("message",null);}catch(Exception ignored){}
                if (status==403 && message==null) message=path.equals("lan/mobile-pair")?"Usa un código vigente de «Enlazar celular del dueño».":"Acceso retirado. Revisa el enlace en la principal.";
                if (status==401) { cookie=null; message="La sesión venció. Ingresa de nuevo con tu PIN."; }
                if (status==404) message="Actualiza YOVI en la PC principal.";
                if (message==null || message.isEmpty() || status>=500)message="La PC principal no pudo completar la operación.";
                throw new Failure(status,message);
            }
            if(path.equals("session/login")){
                String header=c.getHeaderField("Set-Cookie");
                if (header!=null) {
                    String value=header.split(";",2)[0];
                    if (value.matches("YoviOperator=[A-Fa-f0-9]{64}"))cookie=value;
                }
            }
            return data.isEmpty()?"{}":data;
        } finally { c.disconnect(); }
    }
    private static String read(InputStream in) throws IOException {
        if(in==null)return "";
        try(InputStream stream=in;ByteArrayOutputStream out=new ByteArrayOutputStream()) {
            byte[] buffer=new byte[8192];
            int count;
            while((count=stream.read(buffer))!=-1){
                if(out.size()+count>16*1024*1024)throw new IOException("Respuesta demasiado grande.");
                out.write(buffer,0,count);
            }
            return new String(out.toByteArray(),StandardCharsets.UTF_8);
        }
    }
}
