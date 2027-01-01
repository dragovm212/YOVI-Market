# YOVI Dueño para Android

La aplicación consulta el resumen de la PC principal de YOVI Market 2.6.0 en la red de la tienda. Se instala por separado de YOVI Voz. Funciona en Android 8 o posterior. La aplicación usa HTTPS local y el permiso de red de Android.

## Primera conexión

1. Haz un respaldo desde YOVI y cierra el programa al terminar las operaciones pendientes. Instala la actualización en la computadora que guarda las ventas.
2. En esa PC inicia sesión con la cuenta del dueño, que es el primer administrador creado. Verifica en **Configuración → Red local** que esté seleccionado **PC principal**. Si cambias de modo, pulsa **Aplicar y reiniciar**. Mantén abierto YOVI.
3. Conecta el teléfono al wifi de la misma red. La PC puede estar conectada por cable. Anota la IPv4 que muestra YOVI y pulsa **Enlazar celular del dueño**. El código es personal, de un solo uso y válido por cinco minutos. Puedes copiarlo con **Copiar código**.
4. En el teléfono abre **YOVI Dueño**, escribe la IPv4, pega el código completo y toca **Enlazar celular**. Entra con el usuario y el PIN o contraseña del dueño. No compartas tu contraseña ni el código en un chat.
5. Compara **Hoy** con el resumen de la PC. Revisa ventas, ganancia neta, estimación y saldo de los turnos abiertos. Comprueba que el teléfono se bloquee al pasar a otra aplicación.

## Qué se muestra

- **Hoy** incluye ventas, ganancia neta, referencia porcentual, cobros, efectivo esperado en los turnos abiertos, stock bajo, vencimientos y ventas en espera. Se actualiza cada 45 segundos mientras esta vista permanece activa.
- **Ayer**, **Semana** y **Mes** muestran ventas, cobros, fiados y ganancias. Semana empieza el lunes y mes el día 1. Los dos terminan en el día actual de la PC.
- La PC calcula los totales según su fecha. La ganancia neta descuenta costos guardados, gastos y mermas. La estimación usa el porcentaje vigente configurado en la PC. Si hay líneas de venta sin costo registrado, comprueba el inventario antes de interpretar la ganancia.
- El teléfono no admite ventas ni modificaciones. El PIN y los reportes no se guardan. La credencial del enlace queda protegida por Android Keystore. La app se bloquea al dejarla en segundo plano o después de tres minutos sin interacción. La sesión de la PC dura hasta 15 minutos.

## Resolver un problema de acceso

Si cambia la IP, abre **Revisar conexión**, actualiza la dirección y deja vacío el código. Si cambias de celular, en la principal pulsa **Volver a enlazar** en la fila del dispositivo móvil. Al usar ese código se invalida el enlace anterior. Ante una pérdida, pulsa **Retirar acceso** de inmediato. El acceso retirado impide consultas posteriores.

Si falla la red, la aplicación muestra un aviso con la hora del último resumen que sigue en pantalla. El teléfono necesita llegar a la PC principal por la red interna. Comprueba el wifi, el perfil de red privada, el acceso local de YOVI en el puerto TCP 17837 y que el reloj del teléfono sea correcto. No expongas el puerto a internet.

## Compilación y pruebas del proyecto

En Windows se puede abrir esta carpeta en Android Studio. Para la compilación local se usan el JBR de Android Studio, Android SDK 37.0 y Build Tools 36.0.0. Ejecuta `Compilar.ps1` desde PowerShell 7. La firma local queda en `.firma`, excluida de Git. Conserva esa carpeta privada en el perfil de Windows que firmó la aplicación para poder actualizarla.

Ejecuta `Probar.ps1` con .NET 10, las fuentes de Android 37.0 y Android Studio. Se usan una base temporal, credenciales ficticias, HTTPS en loopback y pantallas simuladas. El cliente Java comprueba el certificado, los permisos, el resumen y la consulta de periodos contra la API. La prueba no requiere conectar un teléfono ni una impresora.
