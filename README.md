# MT80 Bluetooth para Windows

El puente crea una cola **MT80 Bluetooth** y usa el controlador **MT80** de LuckJingle para preparar el papel y la imagen. Envía sus datos directamente a la impresora por Bluetooth LE. La cola USB existente se puede seguir usando.

El 12 de diciembre de 2026 el usuario confirmó que el encabezado real de un documento de Word imprime **nítido y continuo**, sin el salto que aparecía al dividir la imagen. La corrección fue limitar las escrituras Bluetooth a **20 bytes**, manteniendo una imagen continua por raster. Todavía falta confirmar una página completa y varias páginas seguidas con esta versión. El historial técnico y las instrucciones para continuar están en `AGENTS.md`.

## Usarlo

### Instalador único para otra PC

El archivo `paquete/salida/MT80-USB-Bluetooth-Setup-1.0.2-x64.exe` incluye el controlador oficial firmado, el puente, zlib y una pantalla para buscar la impresora. Sirve para Windows 10 versión 1909 o posterior y Windows 11 **Intel/AMD de 64 bits**. No requiere herramientas de desarrollo en la PC de destino.

Ejecutá el instalador, aceptá UAC y presioná **Buscar impresoras** y elegí tu MT80 en el mismo asistente. La opción predeterminada inicia el puente oculto al iniciar sesión. Para Bluetooth, imprimí en **MT80 Bluetooth**; para USB, conectá el cable y Windows creará la cola **MT80** con el mismo controlador ya preparado. Las dos conexiones pueden coexistir.

Esta primera entrega se compiló y verificó en esta PC, pero aún necesita una instalación completa de validación en otra PC limpia. El instalador nuevo no tiene firma Authenticode propia; los archivos del fabricante mantienen la suya. Detalles de contenido, construcción y pruebas: [paquete/README.md](paquete/README.md).

### Instalación manual de desarrollo

1. Instalá el controlador **MT80** de LuckJingle si todavía no figura en Windows.
2. Abrí PowerShell como administrador en esta carpeta y ejecutá `.\Instalar.ps1` una vez. Crea la cola **MT80 Bluetooth**.
3. Abrí **Iniciar.cmd** con tu usuario de Windows y dejá la ventana abierta. Encendé la impresora y cerrá la conexión de la app LuckJingle en el celular si está activa.
4. En la aplicación desde la que querés imprimir, elegí **MT80 Bluetooth**. Podés desconectar el cable USB.

`Iniciar.cmd` contiene la dirección de la unidad detectada en esta PC. Para usar otra MT80, ejecutá `.\MT80-Bluetooth.exe scan` y copiá su dirección a `MT80_ADDRESS`. El comando `.\MT80-Bluetooth.exe probe DIRECCION` lee el modelo y el estado por Bluetooth sin imprimir.

## Trabajos pendientes

El puente escucha únicamente en `127.0.0.1:515` con el protocolo LPR. Windows puede dar el trabajo por entregado cuando el puente lo recibe. Para saber si llegó a la impresora, mirá la ventana del puente o el archivo `%LOCALAPPDATA%\MT80 Bluetooth\puente.log`.

Si la impresora está apagada, ocupada o sin papel, el puente conserva los trabajos pendientes e intenta de nuevo. Si se pierde la conexión después de empezar a enviar un trabajo, conserva el archivo `.enviando` en `%LOCALAPPDATA%\MT80 Bluetooth\cola`. Revisá si la hoja salió antes de reenviarla desde la aplicación. La carpeta de cola puede contener datos de tus documentos hasta que se confirme la entrega.

## Compilación

`.\Compilar.ps1` genera **MT80-Bluetooth.exe** con .NET Framework y el Windows SDK. Para ejecutarlo hacen falta Windows 10/11 con Bluetooth LE, el controlador MT80 y el archivo **zlib1.dll** junto al ejecutable. La licencia de esa biblioteca se incluye en `LICENSE.zlib`.

La MT80 detectada respondió `MT80T_LJ80CKT` por el servicio GATT `ff00`. Usa `ff02` para datos, `ff01` para respuestas y `ff03` para indicar cuándo puede recibir otro paquete. El puente envía paquetes de hasta **20 bytes** y espera al menos 25 ms después de cada paquete de imagen. Las escrituras de 160 bytes eran aceptadas por Windows, pero las pruebas del encabezado de Word salían superpuestas; las de 20 bytes se confirmaron nítidas. Este límite hace más lento el envío de documentos grandes.

Convierte los mapas raster al marco zlib de 1 KiB que usa LuckJingle para la MT80 (`1F 10`). La compresión zlib de nivel 6 usa bloques dinámicos, igual que la app, para reducir páginas complejas. Los raster A4 más grandes se ajustan a 1616 × 2300 puntos, el tamaño que usa el SDK de Android; se conserva cualquier punto negro que caiga en una celda de salida. Cada raster se envía en un único marco comprimido: dividirlo en bandas de 128 filas introdujo un espacio en blanco visible entre bandas. Referencias: [LuckJingle MT80](https://www.lujiangtech.com/products/a4-thermal-printer-mt103/), [formato zlib, RFC 1950](https://www.rfc-editor.org/rfc/rfc1950) y [formato DEFLATE, RFC 1951](https://www.rfc-editor.org/rfc/rfc1951).

## Referencia de impresión

La etiqueta Git `primera-impresion-legible` conserva la versión confirmada en papel con `muestras/franja-MT80.prn`. Para usar una copia recién clonada, ejecutá primero `.\Compilar.ps1`. La segunda muestra, `muestras/franja-tipografia.prn`, contiene «MT80» en Arial negrita generado por el controlador de Windows, con los márgenes verticales recortados para ahorrar rollo. Para repetirla con la cola vacía, usá `.\MT80-Bluetooth.exe print-file DIRECCION muestras\franja-tipografia.prn`.

Al reducir de 1680 a 1616 puntos se conserva el negro si dos puntos caen en la misma columna de salida. Esto preserva líneas finas y puede engrosar un borde en un punto.

El 12 de diciembre de 2026 se confirmó en papel que la muestra de Arial imprime MT80 con trazos sólidos por Bluetooth. Las fotos originales del usuario están en `evidencia/2026-12-12-MT80-Arial-detalle.png` y `evidencia/2026-12-12-MT80-Arial-papel.png`. En las fotos el papel aparece invertido respecto de la lectura normal.

