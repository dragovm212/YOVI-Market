// Prueba de flujo en la JVM. Las llamadas a Android son dobles de prueba, no un dispositivo.
import org.objectweb.asm.*;
import java.io.*;
import java.net.*;
import java.util.*;
import java.lang.reflect.Method;
import java.lang.reflect.InvocationTargetException;
import static org.objectweb.asm.Opcodes.*;

public class ScreenTest extends URLClassLoader {
    static boolean mounted, brokenIcons, restricted, landscape, dark;
    static List<String> texts = new ArrayList<>();
    static Map<Object,Object> listeners = new IdentityHashMap<>();
    static Map<String,Object> buttons = new HashMap<>();
    static Object voiceRequest, notice, localVoice, progress;
    static String origin, body;
    static List<String> spoken=new ArrayList<>();
    public static long stamp;
    static final Map<String,Object> prefs=new HashMap<>();
    static final Set<String> commands=new HashSet<>();
    static boolean simulatePanel, allowPost, allowChannel, failPromotion;
    static int requests, launches, foreground, stopped;
    static String command, panelTitle, panelDetail;
    static Runnable delayed;
    public static boolean enqueue(Runnable task,long ms) {
        if(ms==10000L) delayed=task;
        return true;
    }
    public static Object manager(Class<?> type) throws Exception {
        if(simulatePanel && type.getName().equals("android.app.NotificationManager")) return provide(type);
        return null;
    }
    public static int result(String method) {
        return switch(method) {
            case "checkSelfPermission" -> allowPost ? 0 : -1;
            case "isNotificationListenerAccessGranted" -> simulatePanel?1:0;
            case "areNotificationsEnabled" -> allowChannel?1:0;
            default -> 0;
        };
    }
    public static Object fakeValue(String method,Object arg) {
        return switch(method) {
            case "getVoices" -> Set.of(localVoice);
            case "getLocale" -> Locale.forLanguageTag("es-PE");
            case "getName" -> "voz-prueba";
            case "getPackageName" -> origin;
            case "getKey" -> "evento-de-prueba";
            case "getNotification" -> notice;
            case "getCharSequence" -> "android.text".equals(arg) ? body : null;
            case "getAction" -> command;
            default -> null;
        };
    }
    static int sdk;
    public ScreenTest(URL[] paths) {super(paths,ScreenTest.class.getClassLoader());}

    public static void mark(String name, Object view, Object arg) {
        switch (name) {
            case "setContentView" -> mounted=true;
            case "getInsetsController" -> {
                if(!mounted) throw new NullPointerException("DecorView.getWindowInsetsController()");
            }
            case "setAction" -> commands.add((String)arg);
            case "startForegroundService" -> launches++;
            case "startForeground" -> {
                if(failPromotion) throw new SecurityException("Servicio denegado");
                foreground++;
            }
            case "stopForeground" -> stopped++;
            case "requestPermissions" -> {
                if(!(arg instanceof String[] list) || !Arrays.equals(list,new String[]{"android.permission.POST_NOTIFICATIONS"}))
                    throw new AssertionError("Permiso inesperado");
                requests++;
            }
            case "setContentTitle" -> panelTitle=(String)arg;
            case "setContentText" -> panelDetail=(String)arg;
            case "setOnClickListener" -> listeners.put(view,arg);
            case "setContentDescription", "setText" -> {
                if (arg != null) {
                    texts.add(arg.toString());
                    if(name.equals("setContentDescription") || !listeners.containsKey(buttons.get(arg.toString()))) buttons.put(arg.toString(),view);
                }
            }
            case "setImageResource" -> {
                if(brokenIcons) throw new IllegalArgumentException("icono no disponible");
            }
            case "getSystemService" -> {
                if(restricted) throw new SecurityException("servicio restringido");
            }
            case "tts" -> voiceRequest=arg;
            case "post" -> ((Runnable)arg).run();
            case "setOnUtteranceProgressListener" -> progress=arg;
            case "speak" -> spoken.add(arg.toString());
        }
    }

    public static Object provide(Class<?> type) throws Exception {
        if (type.isInterface()) {
            return java.lang.reflect.Proxy.newProxyInstance(type.getClassLoader(),new Class<?>[]{type},(obj,m,args)->{
                if (m.getName().startsWith("get") && args.length==2) return prefs.getOrDefault(args[0],args[1]);
                if (m.getName().equals("edit")) return provide(m.getReturnType());
                if (m.getName().startsWith("put")) { prefs.put((String)args[0],args[1]);return obj; }
                if (m.getName().equals("apply")) return null;
                throw new AssertionError(m.getName());
            });
        }
        var result=type.getDeclaredConstructor().newInstance();
        if(type.getName().equals("android.content.res.Configuration")){
            type.getField("orientation").set(result,landscape?2:1);
            type.getField("uiMode").set(result,dark?32:16);
        }
        if(type.getName().equals("android.util.DisplayMetrics")) type.getField("density").set(result,2.5f);
        return result;
    }

    // Se conservan las firmas públicas de android.jar. Los cuerpos originales solo lanzan "Stub!".
    @Override protected Class<?> findClass(String name) throws ClassNotFoundException {
        if(!name.startsWith("android.")) return super.findClass(name);
        try(var file=getResourceAsStream(name.replace('.','/')+".class")){
            if(file==null) throw new ClassNotFoundException(name);
            var r=new ClassReader(file);
            if((r.getAccess() & ACC_INTERFACE)!=0) return super.findClass(name);
            var w=new ClassWriter(ClassWriter.COMPUTE_MAXS);
            String parent=r.getSuperName().startsWith("android/") ? r.getSuperName() : "java/lang/Object";
            r.accept(new ClassVisitor(ASM9) {
                boolean ctor;
                @Override public void visit(int v,int a,String n,String sig,String p,String[] i) {
                    w.visit(V17,ACC_PUBLIC|ACC_SUPER,n,null,parent,null);
                }
                @Override public FieldVisitor visitField(int a,String n,String d,String sig,Object val) {
                    w.visitField(ACC_PUBLIC|(a&ACC_STATIC),n,d,null,val).visitEnd();
                    return null;
                }
                @Override public MethodVisitor visitMethod(int a,String n,String d,String sig,String[] exceptions) {
                    if(n.equals("<clinit>")) return null;
                    var m=w.visitMethod(ACC_PUBLIC|(a&ACC_STATIC),n,d,null,null);
                    m.visitCode();
                    if(n.equals("<init>")) {
                        if(d.equals("()V")) ctor=true;
                        m.visitVarInsn(ALOAD,0);
                        m.visitMethodInsn(INVOKESPECIAL,parent,"<init>","()V",false);
                    }
                    var params=Type.getArgumentTypes(d);
                    boolean tts=name.equals("android.speech.tts.TextToSpeech") && n.equals("<init>") && params.length>=2;
                    if((a&ACC_STATIC)==0 && (tts || Set.of("setText","setContentDescription","setOnClickListener","setContentView",
                        "getInsetsController","getSystemService","setImageResource","post","setOnUtteranceProgressListener","speak",
                        "setAction","requestPermissions","startForegroundService","startForeground","stopForeground",
                        "setContentTitle","setContentText").contains(n))) {
                        m.visitLdcInsn(tts?"tts":n);
                        m.visitVarInsn(ALOAD,0);
                        if(tts) m.visitVarInsn(ALOAD,2);
                        else if (params.length>0 && (params[0].getSort()==Type.OBJECT || params[0].getSort()==Type.ARRAY)) m.visitVarInsn(ALOAD,1);
                        else m.visitInsn(ACONST_NULL);
                        m.visitMethodInsn(INVOKESTATIC,"ScreenTest","mark","(Ljava/lang/String;Ljava/lang/Object;Ljava/lang/Object;)V",false);
                    }
                    var ret=Type.getReturnType(d);
                    switch(ret.getSort()) {
                        case Type.VOID -> m.visitInsn(RETURN);
                        case Type.DOUBLE -> {m.visitInsn(DCONST_0);m.visitInsn(DRETURN);}
                        case Type.FLOAT -> {m.visitInsn(FCONST_0);m.visitInsn(FRETURN);}
                        case Type.LONG -> {
                            if (n.equals("getPostTime")) m.visitFieldInsn(GETSTATIC,"ScreenTest","stamp","J");
                            else m.visitInsn(LCONST_0);
                            m.visitInsn(LRETURN);
                        }
                        case Type.OBJECT,Type.ARRAY -> {
                            if(n.equals("getSystemService") && d.equals("(Ljava/lang/Class;)Ljava/lang/Object;")) {
                                m.visitVarInsn(ALOAD,1);
                                m.visitMethodInsn(INVOKESTATIC,"ScreenTest","manager","(Ljava/lang/Class;)Ljava/lang/Object;",false);
                            } else if(Set.of("getPackageName","getNotification","getKey","getCharSequence","getLocale","getName","getVoices","getAction").contains(n)) {
                                m.visitLdcInsn(n);
                                if(params.length>0 && params[0].getSort()==Type.OBJECT) m.visitVarInsn(ALOAD,(a&ACC_STATIC)==0?1:0);
                                else m.visitInsn(ACONST_NULL);
                                m.visitMethodInsn(INVOKESTATIC,"ScreenTest","fakeValue","(Ljava/lang/String;Ljava/lang/Object;)Ljava/lang/Object;",false);
                                m.visitTypeInsn(CHECKCAST,ret.getInternalName());
                            } else if((a&ACC_STATIC)==0 && ret.getClassName().equals(name) && (n.startsWith("set") ||
                                n.startsWith("add") || n.equals("bigText") || n.startsWith("putExtra"))){
                                m.visitVarInsn(ALOAD,0);
                            } else if(Set.of("startForegroundService","build","makeText","createWithResource","getActivity","getService",
                                "getResources","getSharedPreferences","getMainLooper","getContext","getWindow",
                                "getDecorView","getConfiguration","getDisplayMetrics","getApplicationContext",
                                "getContentResolver","getLayoutParams").contains(n) && ret.getClassName().startsWith("android.")){
                                m.visitLdcInsn(ret);
                                m.visitMethodInsn(INVOKESTATIC,"ScreenTest","provide","(Ljava/lang/Class;)Ljava/lang/Object;",false);
                                m.visitTypeInsn(CHECKCAST,ret.getInternalName());
                            }else m.visitInsn(ACONST_NULL);
                            m.visitInsn(ARETURN);
                        }
                        default -> {
                            if(n.equals("postDelayed") && d.equals("(Ljava/lang/Runnable;J)Z")) {
                                m.visitVarInsn(ALOAD,1);
                                m.visitVarInsn(LLOAD,2);
                                m.visitMethodInsn(INVOKESTATIC,"ScreenTest","enqueue","(Ljava/lang/Runnable;J)Z",false);
                            } else {
                                m.visitLdcInsn(n);
                                m.visitMethodInsn(INVOKESTATIC,"ScreenTest","result","(Ljava/lang/String;)I",false);
                            }
                            m.visitInsn(IRETURN);
                        }
                    }
                    m.visitMaxs(0,0); m.visitEnd();return null;
                }
                @Override public void visitEnd(){
                    if(!ctor) visitMethod(ACC_PUBLIC,"<init>","()V",null,null);
                    w.visitEnd();
                }
            },ClassReader.SKIP_CODE|ClassReader.SKIP_DEBUG|ClassReader.SKIP_FRAMES);
            var bytes=w.toByteArray();
            return defineClass(name,bytes,0,bytes.length);
        }catch(IOException e){throw new ClassNotFoundException(name,e);}
    }

    static void verify(boolean condition,String what) {
        if(!condition) throw new AssertionError(what+" "+texts);
    }
    static void call(Object target,String method,Object... args) throws Exception {
        Method m=Arrays.stream(target.getClass().getDeclaredMethods()).filter(x->x.getName().equals(method)
                && x.getParameterCount()==args.length).findFirst().orElseThrow();
        m.setAccessible(true);
        m.invoke(target,args);
    }
    static void click(String label) throws Exception {
        var view=buttons.get(label);
        verify(view!=null && listeners.get(view)!=null,"Falta "+label);
        call(listeners.get(view),"onClick",view);
    }
}
