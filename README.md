# YOVI Market 2.6.0

[Windows x64](https://github.com/dragovm212/YOVI-Market/releases/download/v2.6.0/YOVI-Market-2.6.0-Setup.exe) · [YOVI Dueño para Android](https://github.com/dragovm212/YOVI-Market/releases/download/v2.6.0/YOVI-Dueno-0.1.0.apk) · [Instalación automática](https://github.com/dragovm212/YOVI-Market/releases/download/v2.6.0/Instalar-YOVI-Market.cmd) · [Requisitos de Windows](https://github.com/dragovm212/YOVI-Market/releases/download/v2.6.0/Instalar-Requisitos-YOVI-Market.cmd)

### Novedades de 2.6.0

- **Vender** admite varias presentaciones con stock compartido, venta en espera con F4, combos y devoluciones parciales.
- **Caja y Resumen** incluyen arqueo por caja, ganancia neta y una referencia porcentual editable. Compras y kardex registran los movimientos de inventario.
- Si falla la red, la caja consulta el cobro pendiente antes de volver a enviarlo. La principal administra los equipos vinculados.
- **YOVI Dueño 0.1.0 para Android** permite al dueño consultar ventas y ganancias desde la red de la tienda. [Cómo enlazar el celular](YOVI-Movil/README.md).
- Actualiza primero la principal y después las demás cajas. Haz un respaldo y resuelve los cobros pendientes antes de instalar.

### Novedades de 2.5.3

- **Epson TM-T20III.** En Configuración → Impresora de recibos, selecciona **EPSON TM-T20III Receipt**, **Compacto · 80 mm** y **Automático**. También funciona si esa cola es la predeterminada de Windows. El recibo ocupa el largo de la compra y se centra en el área imprimible de 72 mm. El papel avanza hasta la cuchilla después del número.
- Para verificar el resultado sin registrar una venta, elige **Efectivo con vuelto** y **Ver e imprimir prueba**. En el P-000151 deben verse los cuatro importes completos, el total de S/ 20.00 y el código de barras. Si necesitas volver al formato del controlador, elige **Solo Windows**. El ajuste de corte de la POS-80-Series sigue siendo independiente.

### Novedades de 2.5.2

- **Corte del recibo en POS-80-Series.** Con rollo de 80 mm y modo Automático o ESC/POS, YOVI solicita que el papel avance hasta la cuchilla antes de cortar. Conserva el código de barras y su número al final del recibo.
- En **Configuración → Impresora de recibos → Corte del recibo** selecciona **Avanzar hasta la cuchilla** y usa **Ver e imprimir prueba**. Si la ticketera no reconoce esa orden, prueba **Avance fijo · +16 mm**. En avance fijo, cada caja puede ajustar el margen adicional entre 0 y 20 mm. Las demás impresoras conservan el avance anterior.

### Novedades de 2.5.1

- **POS-80-Series de 80 mm.** La opción anterior «Windows · largo según el recibo» ahora se llama **Automático**. Con esa cola, incluso como predeterminada, YOVI envía directamente el recibo por ESC/POS en franjas de 24 filas y pide el corte al final. Las demás impresoras conservan la impresión de Windows. Para usar el controlador en esta misma ticketera elige **Solo Windows**.
- **Prueba sin venta.** En Configuración → Impresora de recibos selecciona POS-80-Series, 80 mm y Automático. Selecciona Yape, pulsa **Ver e imprimir prueba** y luego **Imprimir prueba**. El P-000152 debe mostrar cuatro productos, S/ 17.90, el medio de pago y el código de barras con el número debajo. El corte físico depende del modelo. Si falla, revisa la cola antes de repetir la impresión y evita cobrar otra vez.

### Novedades de 2.5.0

- **Cobrar e imprimir.** En la aplicación para Windows, selecciona una vez la impresora y el papel de cada caja en Configuración. Al cobrar una venta confirmada, la aplicación la envía directamente a la impresora. Para elegir cuándo imprimir desactiva **Imprimir al cobrar**. En el navegador se mantiene el diálogo. Si falla el papel o la conexión, revisa la cola y reimprime desde Ventas sin repetir el cobro.
- **Rollos de 58 y 80 mm.** El modo Windows pide el largo del recibo, sin cabeceras ni pies del navegador. Si el controlador usa una hoja fija, configura el rollo en Windows o elige por nombre una térmica ESC/POS compatible de 203 ppp y selecciona ESC/POS. Prueba el corte y el ancho con **Ver e imprimir prueba** antes de abrir la caja. La alimentación mínima depende del equipo.
- La barra incluye Resumen, Vender, Ventas, Caja, Productos, Inventario y YOVI IA según tus permisos. **Gestión** agrupa Conteo, Compras, Proveedores, Precios, Gastos, Fiados, Estadísticas, Reportes y Usuarios.
- **Avisos de tienda.** La campana reúne faltantes, stock al mínimo, vencimientos a 14 días y el producto presente en más ventas distintas de los últimos 60 minutos. Si no hubo ventas busca el líder de hoy o ayer. Ignora las anulaciones y resuelve empates por nombre. Se actualiza al vender y cada minuto con la ventana visible. Funciona en la red local sin Gemini.
- En **Configuración → Gemini**, los administradores con clave pueden elegir **Permitir siempre** y activar la sugerencia diaria. Se envía un resumen limitado por usuario y estación al abrir Caja. La sugerencia de apertura se identifica con su hora, mientras que las cifras de la campana se actualizan durante el turno.

### Novedades de 2.4.0

- **Ventas** suma todo el periodo, incluso si hay más de 100 recibos. Las anulaciones se cuentan aparte. Filtra por caja, fecha, forma de pago o estado. Busca un producto, código, cajero o cliente. Para reimprimir un recibo anterior, escribe su número completo con el prefijo V- y pulsa Enter.
- **Vender** acepta `0,750*arroz` para agregar 750 g de un producto por kilo. **F8** completa el efectivo exacto pendiente y deja el cobro en tus manos. Si se pierde la confirmación, vuelve a la misma caja con el mismo usuario y pulsa **Confirmar cobro pendiente**. El sistema reutiliza el identificador original. Evita volver a cobrar al cliente.
- **Inventario → Lista de compras** muestra el costo estimado de la reposición según el plazo de entrega. Puedes descargar la lista completa en Excel y ajustar cantidades y costos. Los productos sin costo quedan señalados y fuera del presupuesto hasta completar su precio. El último proveedor es una referencia. La lista no modifica el inventario ni registra pedidos.
- **Configuración → Base de datos y respaldos** muestra el espacio usado, el espacio libre y el último respaldo. Puedes verificar una copia sin restaurar. Si la segunda carpeta falla, se conserva la copia principal y se vuelve a intentar con el último respaldo al revisar la programación. Los cambios de carpeta de respaldo se aplican en el momento. Mover o restaurar la base activa requiere reiniciar.

### Novedades de 2.3.0

- La barra superior es común para Caja, Ventas y administración. Las flechas permiten recorrer las pestañas en pantallas pequeñas. El engranaje abre Configuración. En la caja, la llave permite cambiar la clave y el candado bloquea la sesión.
- **YOVI IA** separa Consultas, Reposición y Resumen de hoy. La búsqueda de la tabla no restringe el análisis de Gemini. El conteo asistido tiene su propia pestaña.
- En **Configuración → Gemini** el administrador puede pedir confirmación antes de cada envío (predeterminado), permitir las consultas siempre en este equipo o trabajar solo con el análisis local. El programa recuerda la elección por usuario y estación en el perfil local. Se puede cambiar en cualquier momento. Borrar el almacenamiento de la aplicación vuelve al valor predeterminado.
- El asistente consulta el negocio en modo lectura. Pregunta por ventas, pagos, gastos, margen, stock, precios, compras, proveedores, cobros, fiados o turnos. Elige el periodo en el selector o escribe hoy, ayer o un rango de fechas. El inventario y el saldo pendiente corresponden al momento de la consulta. El periodo automático toma los últimos 30 días si no se indica otro plazo.

### Novedades de 2.2.1

- Las respuestas de Gemini se agrupan en tarjetas por tema y se adaptan al ancho de la pantalla.
- En Configuración, elige efectivo, Yape o Plin y pulsa **Ver e imprimir prueba**. Se usa la misma plantilla que para las ventas y reimpresiones. Las pruebas llevan el prefijo `P-` y no registran una venta ni mueven el stock.
- El recibo interno termina con el código de barras y el número. Mantiene el encabezado de venta interna.

### Actualizar las cajas

1. En la PC principal, crea un respaldo en **Configuración → Base de datos y respaldos**. Termina los cobros y sal de YOVI Market en ambas computadoras.
2. Instala `YOVI-Market-2.6.0-Setup.exe` en la misma carpeta y con el mismo usuario de Windows. Empieza por la principal y mantén el mismo modo de red en cada PC.
3. Abre primero la principal y comprueba el inventario y las ventas anteriores. El programa genera una copia previa a la migración junto a la base de datos. Abre la otra caja y verifica que muestre el mismo catálogo.
4. Las versiones deben coincidir entre cajas. El instalador lleva .NET 10 y, si falta WebView2, descarga su instalador desde Microsoft. En ese caso se necesita internet.

### Uso diario

- Al abrir el sistema usa tu cuenta existente. Si no hay usuarios, crea al primer administrador en la principal. Elige un PIN de al menos 6 dígitos o una contraseña de 8 caracteres o más. Añade cajeros en **Usuarios**. La caja adicional solo tiene permisos de venta. El candado bloquea la sesión y **Caja → Cambiar mi clave** cambia tus credenciales.
- Escribe un nombre o código y pulsa **Enter**. Si hay varias coincidencias, elige con las flechas y confirma con Enter. Usa `3*9071` para tres unidades, **F2** para buscar, **Esc** para limpiar, **F6** para ingresar el efectivo y **F8** para el importe exacto. Asigna categorías en Productos o en la octava columna del Excel. La estrella marca favoritos.
- Confirma los abonos de Yape y Plin en la aplicación del banco. Los pagos históricos sin identificación siguen agrupados. Busca el código corto del recibo en Ventas para reimprimir. En Configuración selecciona 80 mm, 58 mm o una hoja.
- **Estadísticas** consulta la PC principal cada tres segundos. Muestra las ventas válidas por hora o acumuladas, comparadas con ayer hasta la misma hora. Las ventas al fiado se registran una sola vez. Los abonos cuentan en el efectivo del cierre.
- **Caja → Abrir turno** registra el fondo inicial por estación. Abre el turno antes de cobrar desde Vender. Al terminar, cuenta el dinero del cajón incluido el fondo y elige **Cerrar turno**. La diferencia es el efectivo contado menos el esperado. Si cambió el saldo mientras contabas, actualiza antes de volver a cerrar.
- El efectivo esperado suma el fondo inicial, las ventas en efectivo después del vuelto, los abonos de fiados y otros ingresos. Resta los gastos en efectivo, los retiros y las devoluciones en efectivo. Yape, Plin y tarjeta se muestran aparte. Una anulación completa devuelve el efectivo desde la caja original y conserva los arqueos cerrados.
- En **Caja** el administrador registra ingresos o retiros con motivo. El dueño puede elegir otra caja abierta desde la PC principal. Cada estación abre y cierra su propio turno. En **Gestión → Gastos** y **Gestión → Fiados**, selecciona la caja de salida o abono. Un retiro del dueño no se registra también como gasto.
- **Resumen** está reservado a la primera cuenta administradora en la PC principal. En **Gestión → Usuarios** se identifica como Dueño. El efectivo corresponde a los turnos abiertos. Las ventas vigentes del día incluyen fiados y excluyen anulaciones. Un abono no vuelve a sumar ventas. Los pedidos en espera se cuentan en todas las cajas y se retoman en su caja y usuario originales.
- **Resumen → Editar %** ajusta la referencia de los dueños, inicialmente el 20 % de las ventas del día. La ganancia bruta descuenta de las ventas el costo histórico por línea. La neta también descuenta gastos y mermas. En **Inventario → Ajustar stock** elige Merma para registrar la pérdida al costo de ese momento. Una corrección de conteo no se trata como merma.
- **Productos** permite elegir unidad o kilo al crear cada artículo. Las fichas anteriores se conservan por unidad. Para un nuevo artículo a granel, usa precio por kg y hasta tres decimales de peso. Para imprimir una etiqueta, genera un EAN-13 de uso interno, guarda y pulsa **Etiqueta**.
- La ficha del producto muestra la fecha más próxima con stock. Cuando hay varios lotes, edita las fechas en **Inventario → Kardex**. El filtro del catálogo muestra los próximos 30 días y los artículos vencidos con existencias.
- En **Punto de venta**, pulsa **F4** o **Pausar** para atender a otro cliente. La base de la tienda guarda los productos, presentaciones, cantidades y descuento para esa caja y usuario. El pago se ingresa al cobrar. La pausa no reserva mercadería ni mueve efectivo.
- Con el carrito vacío, pulsa **F4** o **En espera** y elige **Retomar**. Revisa los precios y las existencias antes de cobrar. Si cambias el pedido, pulsa **F4** para volver a guardarlo. Los pedidos de versiones anteriores aparecen como **En esta PC** hasta que los retomes. Los botones frecuentes se basan en ventas previas de ese perfil.
- Una oferta porcentual se aplica hasta su último día, inclusive. **Descuento** indica soles adicionales a restar al total. En **Mixto**, escribe lo pagado por tarjeta y billetera y después el efectivo recibido. Yape o Plin se registran manualmente.
- En **Fiado**, identifica al cliente. En **Fiados** registra los abonos de efectivo por venta. Los reportes incluyen la venta original una sola vez. Una venta con abonos registrados queda protegida contra anulación.
- **Compras** suma al stock y adopta el nuevo costo unitario. El historial de precios registra los cambios del precio base. En **Reportes** consulta el día, la semana o el mes y los importes vendidos por producto.

### Compras y kardex (etapa 4 en desarrollo local)

1. En **Inventario → Compras**, selecciona el proveedor y escribe su número de documento si lo tienes. Cada número se admite una sola vez por proveedor. Si vas a registrar dos lotes del mismo producto en el mismo documento, agrega una línea por lote.
2. Busca el producto por nombre o código. Indica unidades sueltas o kilos, costo por unidad o kilo, lote y vencimiento. Lote y fecha son opcionales. Pulsa **+ Agregar** por cada línea. Revisa el total y confirma **Registrar compra**. Cada comprobante admite hasta 100 líneas. Si pierdes la conexión al confirmar, usa **Reintentar compra** en la misma pestaña para verificar la operación. Si cerraste la pestaña, revisa el historial antes de repetirla.
3. La recepción actualiza el stock y el costo del producto. Para ventas y mermas posteriores se usa el último costo registrado, incluso si quedan lotes anteriores. Si hay varias líneas del mismo producto prevalece la última. Recibir mercadería no registra un gasto ni un pago de caja. Si pagas desde la caja, registra el movimiento de dinero por separado.
4. Pulsa el producto en **Historial de compras** o entra en **Inventario → Kardex**. Elige fechas y pulsa **Consultar**. El saldo inicial, entradas, salidas y saldo final incluyen todos los movimientos del periodo en todas las cajas. El filtro de movimiento cambia el detalle y la descarga Excel. Los lotes muestran siempre el stock actual. El kardex y sus costos requieren permisos de administración.
5. En **Lotes actuales**, corrige una fecha o registra una **Merma** con cantidad y motivo. Al vender, YOVI descuenta primero el lote que vence antes y deja al final los lotes sin fecha. Ordena la mercadería de la misma forma y retira los productos vencidos físicamente. Las alertas de fecha no impiden el cobro. Al anular una venta nueva se restituyen las cantidades a los lotes que se descontaron.
6. Para el stock anterior a esta etapa se conserva la fecha de la ficha como un solo saldo previo. Los saldos históricos se reconstruyen desde el stock y los movimientos existentes. Los costos y usuarios que no se guardaron aparecen en blanco o con un guion.

Para practicar en Windows desde el proyecto, ejecuta **tests/Probar-Presentaciones.cmd**. Usa el usuario Demo y el PIN temporal que aparecen en consola. La prueba inicia una base aislada con un proveedor, diez botellas de agua (00123) y veinte kilos de arroz (777). Para finalizar, cierra la pestaña y pulsa Enter en la consola.

### Combos, devoluciones y bienvenida (etapa 5 en desarrollo local)

- **Productos → Combos** permite juntar de 2 a 20 productos distintos, por unidad o por kilo, y fijar un precio para el conjunto. Si al aplicar promociones los productos cuestan menos por separado, revisa el combo antes de volver a venderlo. Desactiva el combo y crea uno nuevo para cambiar su composición o precio.
- En **Vender**, busca el combo por nombre o elige **Combos**. Puedes escribir `2*duo` y pulsar Enter. El carrito muestra las cantidades totales de los componentes. F4 pausa sin reservar existencias. Al cobrar, YOVI valida el stock conjunto de los combos, packs y productos sueltos. El recibo desglosa los componentes y el descuento.
- **Ventas → Devolver** está disponible para administración. Elige una línea, la cantidad y el motivo. Pulsa **Revisar importe** y comprueba la distribución antes de confirmar. El reembolso se calcula según el importe cobrado, con sus descuentos. En pagos mixtos se reparte entre los medios originales. Si hay fiado se reduce la deuda hasta el saldo pendiente. Los pagos con tarjeta o billetera se devuelven por separado desde el medio correspondiente. YOVI registra la devolución y repone el inventario. Si un artículo ya no puede venderse, registra la merma del lote en el kardex.
- **Ventas → Con devolución** permite revisar operaciones anteriores y abrir el recibo original. Los reportes ajustan la venta y el costo del día de la operación original. El efectivo sale del turno abierto en la caja de origen al registrar la devolución. Para cancelar lo restante utiliza **Anular**.
- La **campana** muestra el último día con ventas, las pausas del usuario en la caja actual, los productos por revisar y la rotación de los últimos 28 días. Los más vendidos se ordenan por cantidad de tickets distintos. Los artículos nuevos también pueden figurar sin ventas. Solo el dueño ve el importe del último día en la bienvenida.
- **YOVI IA → YOVI local** permite consultar la ganancia de la semana y preparar un borrador de pedido por proveedor sin internet. Se usa el último proveedor registrado cuando existe. Revisa las cantidades y el destinatario antes de enviar por tu cuenta.

**Prueba aislada en Windows.** Abre `tests/Probar-Presentaciones.cmd` desde el proyecto y usa Demo con el PIN temporal de la consola. Busca `2*duo` en Vender. El total debe ser S/ 9.00 por dos botellas y un kilo de arroz. Pulsa F4, retoma la venta, pulsa F8 y cobra. En Ventas devuelve una botella. La devolución es S/ 2.70 y la venta ajustada queda en S/ 6.30. En el kardex deben quedar nueve botellas y diecinueve kilos de arroz. Cierra la pestaña y pulsa Enter en la consola para detener la demostración.

### Inventario y asistente de compras

En la PC principal, entra como administrador en **YOVI IA → Reposición**. El panel muestra los agotados, los que necesitan reposición, los que alcanzan para el plazo seleccionado, los que no tienen suficientes datos para una proyección, los que no tuvieron salida y los que requieren revisar el vencimiento. Las alertas de rotación y fecha pueden coincidir con otros grupos.

Ajusta los días que demora tu proveedor. El cálculo toma hasta 28 días completos de ventas sin anulaciones. Con menos de siete días de historial para un producto solo se utiliza su mínimo. Si no se registró el mínimo ni hay ventas, un producto agotado se marca para revisión sin inventar una cantidad de compra. Comprueba faltantes anteriores, pedidos en tránsito y cambios de temporada.

1. Abre **Conteo** o pulsa **Inventariar** en YOVI IA → Reposición. Escoge ingreso para **sumar** una factura o conteo físico para **reemplazar** el stock con lo contado.
2. Selecciona una foto JPG, PNG o WebP. Recorta los datos del proveedor y revisa lo que se enviará a Google. También puedes escribir una cantidad y el producto por línea, por ejemplo `6 Agua mineral` o `1,5 kg Arroz`. La lectura de listas en ese formato funciona sin internet.
3. Revisa las presentaciones, cantidades, unidades y códigos. Si falta un artículo en el catálogo selecciona **Crear producto** y revisa costo, precio de venta y mínimo. El ingreso no cambia precios ni costos existentes, no crea gastos y no registra cuentas por pagar. Evita registrar dos veces una factura.
4. Pulsa **Revisar y guardar**. Comprueba el stock anterior y el nuevo antes de confirmar. Si otra caja cambió las existencias se rechaza el lote completo.

### Activar Gemini en Windows

En [Google AI Studio](https://aistudio.google.com/apikey), crea una clave y revisa el plan y la cuota de tu proyecto. En la PC principal abre **Configuración → Gemini**, pega la clave, pulsa **Guardar clave** y después **Probar conexión**. Se protege con el perfil de Windows. La variable de entorno `YOVI_GEMINI_API_KEY` continúa disponible como alternativa. No compartas la clave.

El análisis local y la carga manual funcionan sin conexión a Google. El envío de una foto o lista requiere su propia autorización. Al preguntar con Gemini se envían la pregunta, hasta tres intercambios previos de la conversación y un resumen comercial de solo lectura. Incluye importes, costos, productos, categorías, proveedores, gastos por categoría, compras, turnos y fiados agregados. Los totales abarcan los datos del periodo. Para limitar el tamaño, el detalle puede ser parcial (hasta 100 fichas de productos priorizadas según la pregunta, 60 proveedores, 35 compras, 25 turnos y 25 cambios de precio). No se incluyen credenciales, teléfonos, notas privadas ni nombres de clientes o trabajadores en el resumen. Evita incluir información personal en las consultas y los nombres de productos, proveedores o categorías. Si eliges preguntar antes de enviar, puedes revisar el contenido local y cancelar. **Nueva consulta** borra el hilo de la pantalla. Google puede usar el contenido del plan gratuito para mejorar sus servicios. Verifica las recomendaciones antes de tomar decisiones.

### Conexión y actualizaciones

Si cambia la IP de la PC principal, la caja intenta encontrarla por el nombre de Windows guardado y comprueba su certificado. Las cajas emparejadas antes de la actualización aprenden ese nombre al conectar correctamente por primera vez con la versión 2. Si la red no resuelve el nombre, vuelve a emparejar con la nueva IPv4.

Si se corta la red al cobrar, espera a que la caja consulte la operación. Si la venta ya existe, pulsa **Recuperar recibo**. Si aún no figura, **Confirmar cobro pendiente** reutiliza el identificador original.

En **Configuración → Actualizaciones** puedes desactivar la búsqueda y descarga al inicio. El programa consulta la última publicación estable de `dragovm212/YOVI-Market` y verifica el SHA-256 del instalador. Pide confirmación al salir. Para futuras versiones usa una etiqueta como `v2.6.0`, adjunta `YOVI-Market-2.6.0-Setup.exe` y genera el archivo con el argumento `-Version 2.6.0`.

## Desarrollo

Sistema de punto de venta para una tienda pequeña. Solución .NET 10 organizada en capas con arquitectura hexagonal.

## Proyectos

- `MiniMarket.Domain`: entidades y reglas del negocio.
- `MiniMarket.Application`: contratos y casos de uso.
- `MiniMarket.Infrastructure`: persistencia SQLite con Entity Framework Core.
- `MiniMarket.API`: API REST y composición de dependencias.

## Requisitos

- .NET 10 SDK.
- JetBrains Rider con soporte para .NET 10.

## Abrir en Rider

Abre `MiniMarket.sln` desde Rider. Restaura los paquetes NuGet y ejecuta `MiniMarket.API`.

La base `minimarket.db` se crea en la carpeta de ejecución de la API al iniciar por primera vez.

## YOVI Market en Windows

En Rider, selecciona **MiniMarket.Desktop** como proyecto de ejecución. Abre una ventana WinForms con la caja dentro de WebView2 y hospeda la API en el mismo proceso. Requiere Windows x64 y Microsoft Edge WebView2 Runtime. El modo navegador se puede seguir ejecutando con **MiniMarket.API**.

- **F11** alterna pantalla completa. Al minimizar, puedes recuperar la ventana desde el icono de la bandeja o el acceso directo.
- Para aplicar un cambio de almacenamiento, pulsa **Reiniciar MiniMarket** en Configuración o **Reiniciar** en el menú de la bandeja.
- La base inicial, los respaldos por defecto y el perfil de WebView2 se guardan bajo `%LocalAppData%\MiniMarket`. Se mantiene la configuración de almacenamiento en `%AppData%\MiniMarket\settings.json`. Si ya elegiste una carpeta activa allí, la aplicación la reutiliza.
- Si registraste datos en la base predeterminada de la versión web antes de configurar carpetas, genera un respaldo en esa versión y restáuralo desde Configuración en la aplicación de escritorio. La instalación nueva empieza con una base nueva por defecto.
- Los errores se registran en `%LocalAppData%\MiniMarket\logs`. La API integrada usa el puerto local 17836.

### Generar el instalador

Instala [Inno Setup](https://jrsoftware.org/isdl.php) y ejecuta este comando desde la raíz.

```powershell
pwsh -File installer/build.ps1 -Version 2.6.0
```

El script publica la aplicación con .NET incluido para Windows x64 y compila `outputs/YOVI-Market-2.6.0-Setup.exe`. El instalador ofrece accesos directos e inicio opcional con Windows. Los archivos de datos se guardan fuera de la carpeta de instalación.

Si Inno Setup está en otra carpeta, indica `-InnoCompiler "C:\Ruta\ISCC.exe"`. Puedes incluir un instalador de WebView2 firmado por Microsoft con `-WebViewInstaller`. Para preparar una compilación sin descargar los paquetes del runtime, `-LocalDotnetRuntime` permite empaquetar una instalación x64 local de .NET 10 con los runtimes Core, Desktop y ASP.NET Core.

### Cambiar la apariencia

En **Configuración → General → Apariencia**, elige Claro, Oscuro o Automático. Automático sigue la preferencia de color del sistema. MiniMarket guarda el modo para la próxima vez que abras la aplicación. La interfaz usa blanco, negro y azul noche. El emblema YOVI Market conserva sus colores.

Para comprobarlo, cambia a Oscuro, navega a otra sección y vuelve a abrir MiniMarket. Después selecciona Automático y cambia el modo de color de Windows. En Oscuro, abre la vista de impresión de un recibo para comprobar que aparezca con texto negro sobre fondo blanco.

### Impresora y escáner en caja

En **MiniMarket.Desktop → Configuración**, elige la impresora de recibos. Para un lector USB en modo teclado, pulsa **Registrar lector USB** y escanea un código de al menos tres caracteres con el lector configurado para enviar Enter. Para un lector serie, selecciona su puerto COM y pulsa **Registrar puerto**. El registro del lector es local a la PC. La detección COM comprueba la presencia del puerto. La entrada de códigos en caja usa el modo teclado del lector.

En **Punto de venta**, revisa los indicadores y pasa el cursor por uno para ver el motivo. Desconecta y reconecta el lector para comprobar el cambio de estado. La impresora informa los estados que publica su controlador a Windows. Si indica un error al cobrar, la venta queda guardada y el recibo se puede recuperar desde Ventas. En un navegador sin la aplicación de escritorio los indicadores quedan en gris.

### Consultar el negocio desde Android

[YOVI Dueño](YOVI-Movil/README.md) permite al primer administrador consultar ventas, ganancias, efectivo y alertas en la red de la tienda. En **Configuración → Red local** de la PC principal usa **Enlazar celular del dueño**. El perfil móvil es de solo lectura y se puede revocar de forma independiente. Las cajas de venta conservan sus permisos de cajero.

### Usar varias cajas en la red local

1. Conecta las PC a la misma red privada de Windows. Ejecuta **MiniMarket.Desktop** en cada una.
2. En **Configuración → Red local**, selecciona **PC principal** en la computadora que guarda SQLite. Pulsa **Aplicar y reiniciar**. Vuelve a Configuración, anota la IPv4 y pulsa **Enlazar nueva caja**. Cada código admite un solo uso, vence en cinco minutos y sustituye al anterior.
3. En la otra PC, selecciona **Caja adicional** y aplica el cambio. En la pantalla de enlace escribe la IPv4 y pega el código completo. Pulsa **Enlazar caja**. Tras el reinicio entra con el usuario y el PIN del cajero creados en la PC principal. Cada caja adicional se vincula una vez.
4. Registra un producto en la principal y comprueba que aparezca en la caja adicional. Vende desde una caja y observa cómo cambia el stock en la otra. Para probar una caída, cierra la principal entre ventas y comprueba que en la caja adicional aparezca el indicador rojo y se deshabilite **Cobrar**.

La PC principal conserva la base SQLite y los respaldos. Las cajas adicionales envían las ventas por HTTPS al puerto TCP 17837, verifican el certificado de la principal con el código de emparejamiento y usan un token individual. La numeración incorpora la caja de origen. El escáner y la impresora se consultan localmente en cada PC.

El instalador ofrece configurar el firewall de la PC principal con una regla entrante limitada al ejecutable, TCP 17837, perfil privado y subred local. Si ejecutas desde Rider o cambias el rol después de instalar, puede ser necesario que un administrador habilite esa misma regla para el ejecutable que lanzas. Mantén YOVI abierto en la principal. La tienda puede vender sin internet mientras las cajas se comuniquen por la red local.

#### Cuando falla la conexión

- Si se corta la red interna, la caja adicional conserva el carrito y suspende los cobros. En la pantalla de acceso reintenta automáticamente cada cinco segundos después de un fallo. Al reiniciar la principal se pide el PIN otra vez.
- Si cambió la dirección de la principal, en la pantalla de acceso abre **Revisar conexión** o entra en **Configuración → Red local**. Escribe la IP y pulsa **Verificar y guardar IP**. La caja comprueba el certificado y el número de estación antes de guardar la dirección.
- Si se perdió la respuesta de un cobro, usa el mismo usuario y la misma caja. La consulta automática solo lee el estado. **Recuperar recibo** permite terminar una venta ya registrada. **Confirmar cobro pendiente** permite enviar la misma operación cuando todavía no figura en la principal. Ante una anulación o devolución, revisa el historial y cierra el pendiente. Evita crear otra venta o volver a pedir el pago.
- Actualiza primero la principal y luego las demás cajas para disponer de la consulta de cobros. Con una principal anterior, el botón de reintento conserva el identificador original.
- En **Configuración → Red local** de la principal pulsa **Actualizar** para consultar las cajas. El contacto reciente indica una conexión válida en los últimos 30 segundos. **Retirar acceso** invalida el enlace de esa estación. Para renovarlo, usa **Volver a enlazar** en la misma fila. El turno y el historial permanecen en la principal. Un borrador o un cobro sin confirmar solo está guardado en la PC donde se inició.
- La credencial de la caja se protege con el perfil de Windows al guardar o abrir una configuración anterior. Si cambias de perfil, utiliza el código de renovación de la misma estación. Antes de cambiar de equipo o de modo, resuelve los cobros pendientes.

#### API local de cajas, versión 1

El cliente valida la huella SHA-256 del certificado de la principal antes de enlazar. El código contiene la huella y un secreto de un uso separados por un punto. Envía solo la segunda parte como `code` en JSON a `POST /api/lan/pair`. Para renovar un enlace incluye también `station` con la estación previa. Protege el token recibido y envíalo como Bearer por HTTPS al mismo servidor verificado. Inicia sesión con `POST /api/session/login` usando `name` y `password` y conserva la cookie de sesión. Una renovación exige iniciar sesión nuevamente. El token identifica el equipo y el PIN identifica al operador. Las cajas vinculadas tienen permisos de cajero.

| Solicitud | Uso |
| --- | --- |
| `GET /api/session` | Detectar compatibilidad mediante `registerApi` y conocer la estación. |
| `GET /api/v1/register` | Consultar versión, rol efectivo, hora del servidor y rutas de catálogo, turno y cobro. |
| `POST /api/v1/sales` | Mismos campos que el cobro de escritorio. Exige turno abierto, `requestId` UUID y `expectedTotal` en soles. El servidor comprueba el total. |
| `GET /api/v1/sales/requests/{requestId}` | Consultar el UUID con guiones. Devuelve `missing`, `confirmed` con el recibo, `cancelled` o `refunded` para la estación y el operador actuales. |

Guarda el UUID y el cuerpo antes del envío. En caso de interrupción consulta el estado. Un resultado `missing` puede coincidir con una solicitud aún en curso. Solo reintenta con el mismo UUID, el mismo cuerpo y la confirmación del cajero. La primera creación devuelve HTTP 201 y la repetición idéntica devuelve HTTP 200. Ante un conflicto HTTP 409 revisa la operación antes de continuar. La gestión de cajas, los respaldos y el acceso a SQLite permanecen en la PC principal.

Para validar la navegación y el permiso de Gemini, compila la API en Release. Con Chrome y `playwright-core` disponibles para Node, ejecuta `node tests/navigation.cjs ruta/a/MiniMarket.API.dll`. La prueba utiliza una base temporal y simula las respuestas de Google. El script `tests/store-v2.ps1` valida los totales, el alcance, las fechas y las restricciones por rol.

Para repetir la prueba de conexión, permisos y concurrencia en Windows con el SDK de .NET 10, ejecuta `tests\Probar-Red-Local.cmd` desde el proyecto. Se usan una base temporal, HTTPS local, puertos de prueba y una cola de impresión simulada. Con Node.js puedes probar la lógica de las pantallas mediante `node tests/lan-interface.cjs`.

Como ampliación futura, un servicio central en internet podría sustituir el servidor LAN cuando existan tiendas en redes distintas. Requeriría autenticación administrada, base central y una política de conectividad. Una cola de ventas sin conexión también requeriría un diseño de reconciliación de stock y cobros.

## Validar la migración de SQLite

La API ejecuta las migraciones de EF Core al iniciar. Si encuentra una base anterior sin historial de migraciones, primero genera una copia verificada con nombre `*.pre-migration-*.db` junto al original. La migración inicial conserva las tablas existentes y crea las que faltan.

Desde PowerShell 7, después de restaurar los paquetes de la solución, ejecuta:

```powershell
pwsh -File tests/phase0-smoke.ps1
```

También puedes pasar `-LegacyDatabase "C:\Ruta\respaldo-anterior.db"` con una copia estable para probar la actualización sin tocar la base de trabajo. Si `dotnet` no encuentra el SDK 10 de Rider, pasa su ruta con `-Dotnet`. El script comprueba una venta, dos solicitudes simultáneas contra la última unidad, UTC, la copia diaria y la apertura de un respaldo en otra base.

## Funcionalidades actuales

- Catálogo de productos: alta, edición, búsqueda y desactivación.
- Inventario: entradas, salidas y ajustes con historial de movimientos.
- Punto de venta: escaneo por lector de código, carrito, pagos en efectivo/tarjeta/billetera digital, vuelto y descuento automático de stock.
- Historial de ventas: consulta de ventas recientes y reimpresión de recibo interno.
- Gastos: registro y consulta por periodo.
- Reportes: resumen de ventas y gastos en la API y exportación a Excel de ventas, gastos e inventario.
- **Dispositivos.** Consulta del estado de las impresoras de Windows, impresión directa de recibos y vista previa opcional.

Los recibos son internos y el sistema aún no se conecta con SUNAT. En Configuración puedes probar el lector USB, consultar las impresoras instaladas en Windows y elegir un recibo de 58 mm, de 80 mm o para hoja. Selecciona una impresora física y el tamaño compatible con su controlador. En la versión web se sigue usando el cuadro de impresión del navegador. El resumen estima la utilidad neta restando de los ingresos el costo de los productos vendidos y los gastos registrados.

En **Configuración → Base de datos y respaldos**, usa el selector de Windows para elegir las tres carpetas. El sistema comprueba que existan, sean escribibles y dispongan de espacio. Para la base activa usa una carpeta local. Las carpetas sincronizadas y de red se pueden usar para copias.

Las preferencias de almacenamiento se guardan en `%AppData%\MiniMarket\settings.json`. La API usa la ruta de arranque habitual hasta elegir una nueva. Por defecto crea un respaldo cada 24 horas mientras está en ejecución y conserva hasta 30 copias automáticas y manuales en la carpeta principal. La segunda copia es opcional.

Para mover o restaurar la base, programa el cambio desde Configuración, detén la API en Rider y vuelve a ejecutarla. Al iniciar se comprueba una copia con SQLite y se conserva el archivo original. Al restaurar también se genera un archivo `antes-de-restaurar-*.db` con el estado previo. Para validar el flujo con datos temporales, ejecuta `pwsh -File tests/phase0-smoke.ps1 -StorageWorkflow`.
El lector USB tipo teclado se valida al recibir una lectura; el navegador no permite confirmar su conexión física.

## Interfaz React y publicación

El código de la nueva interfaz está en `frontend/`. Usa TypeScript y React con Vite, Tailwind, componentes locales estilo shadcn/ui, gráficos Recharts y transiciones Framer Motion. Con Node y npm instalados:

```powershell
Set-Location frontend
npm install
npm run build
```

Vite escribe la compilación en `src/MiniMarket.API/wwwroot/ui`. Vuelve a compilar y ejecutar `MiniMarket.Desktop`. En el menú aparece **Vista React** cuando la compilación está presente. Conserva la interfaz actual para Configuración, periféricos y cajas LAN mientras se termina de verificar la transición. Para desarrollo web, arranca primero la API desde su carpeta con `dotnet run --urls http://127.0.0.1:5075` y luego ejecuta `npm run dev` en `frontend`.

En Productos puedes descargar una plantilla Excel, guardar los códigos como texto para conservar ceros y cargar el archivo completo. Si una fila falla, la importación se revierte. En Historial puedes anular una venta completa y devolver sus unidades al stock. El historial de arqueos está en Caja. El botón Turno en Vender abre esa misma pantalla.

Para verificar las funciones de tienda sobre una base temporal:

```powershell
pwsh -File tests/phase0-smoke.ps1 -StoreWorkflow
```

Cuando publiques el código, incluye la solución, `src/`, `frontend/`, `tests/`, `installer/`, el README y la configuración de compilación. Los datos SQLite, respaldos, publicaciones, certificados y dependencias instaladas se excluyen con `.gitignore`. Si npm genera `frontend/package-lock.json`, versiona ese archivo. El instalador compilado se adjunta a una **Release** de GitHub. El script de Inno Setup incluye el icono oficial del proyecto y ofrece el acceso directo en el escritorio. Si ya verificaste la vista React y quieres incluirla en la publicación, pasa `-IncludeReactPreview` al script `installer/build.ps1`.
