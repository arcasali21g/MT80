# Continuación del puente MT80 Bluetooth en Windows

Registro actualizado el **12 de diciembre de 2026**. Leer antes de modificar el puente o volver a imprimir pruebas. El usuario pidió conservar los hallazgos, lo comprobado y los intentos descartados para poder continuar en otra sesión.

## Resultado confirmado y límite de la validación

- El usuario confirmó en papel que el encabezado **real de su documento de Word** sale nítido y continuo con escrituras BLE de **20 bytes**, pausa de 25 ms y **un marco de imagen continuo**.
- Antes imprimían bien las muestras pequeñas «MT80», pero Word salía superpuesto en una franja. Que una muestra pequeña funcione no prueba que un documento completo funcione.
- El encabezado de validación tenía 180 filas originales, recortadas desde la fila 50 de la página; conservaba el título, subtítulo, fecha y parte del logotipo. Se añadieron 48 puntos de avance final. La salida Bluetooth continua ocupó **5066 bytes**.
- La variante anterior de esa misma prueba, dividida en 128 + 52 filas y con paquetes de 20 bytes, imprimió nítido pero dejó un salto en blanco dentro del logotipo y del recuadro de fecha. El usuario aportó una foto y lo señaló. Al quitar la división, confirmó: «quedó nítido y continuo. Está perfecto».
- **Todavía no está confirmada en papel una página completa de Word ni varias páginas seguidas con la versión de 20 bytes.** No afirmar que ya es un controlador general terminado.
- La evidencia de dos bandas conserva el defecto intermedio; no usar su foto como prueba de continuidad final. La continuidad final fue confirmada por el usuario en el chat.
- La foto intermedia quedó en `evidencia/2026-12-12-Word-paquetes20-con-salto.png`.

## Carpetas y componentes instalados

- Repositorio e instalación activa: `D:\Desarrollo\Drivers\MT80` (rama `main`).
- Carpeta de trabajo de esta sesión: `D:\Desarrollo\Drivers\MT180`. No es un repositorio Git. No confundirla con la instalación activa: compilar allí no actualiza el servicio instalado.
- Investigación y datos de prueba locales: `D:\Desarrollo\Drivers\MT180\.mt80-protocol`. Contiene APK, decompilaciones, biblioteca nativa y datos derivados del Word del usuario. No incorporarlos automáticamente al repositorio ni subirlos a servicios externos.
- Cola Windows **MT80**: controlador LuckJingle `MT80`, puerto `USB001`.
- Cola Windows **MT80 Bluetooth**: mismo controlador, puerto `MT80-BLE-Local`, envío LPR al puente en `127.0.0.1:515`, cola LPR `MT80`.
- El puente es una aplicación de usuario .NET Framework, **no un controlador de núcleo Bluetooth**. Reutiliza el controlador oficial para convertir Word a raster y adapta ese raster al protocolo BLE.
- `Iniciar.cmd` ejecuta `MT80-Bluetooth.exe serve 20223306A2E1`. No suponer que arranca automáticamente con Windows; comprobar el proceso y el puerto antes de diagnosticar.
- `%LOCALAPPDATA%\MT80 Bluetooth\puente.log` registra recepciones, envíos y confirmaciones. `%LOCALAPPDATA%\MT80 Bluetooth\cola` conserva trabajos locales.

## Preferencias del usuario para las pruebas

- Ahorrar rollo: usar franjas cortas y añadir un pequeño avance para poder verlas.
- El usuario puede rebobinar manualmente y pedir desplazar la prueba hacia un costado. No asumir que el puente puede retroceder el papel de forma fiable.
- No repetir una página completa fallida sin revisar qué se imprimió. Los `.enviando` son entregas inciertas y el puente **no los reenvía automáticamente**.
- El usuario ya autorizó investigar, corregir, instalar y probar este puente y guardar sus avances en Git. Conservar la versión comprobada antes de experimentar.
- Una solicitud anterior de suspender el equipo era para una prueba anterior; no convertirla en una regla permanente de este proyecto.

## Dispositivo comprobado

- Impresora negra portátil de rollo: **MT80**, no MT180 ni MT810.
- Nombre BLE: `MT80_E1A2_L`; dirección: `20223306A2E1`.
- Modelo devuelto por la impresora: `MT80T_LJ80CKT`.
- Firmware leído: `V1.4.3`. La etiqueta de autoprueba del usuario también mostraba V1.4.3.
- Sonda de batería: comando `10 FF 50 F1`, respuesta cruda `00 38`. No convertirla a porcentaje sin confirmar el formato.
- La muestra Arial «MT80» seguía nítida durante el fallo del encabezado. Esto ayudó a distinguir el problema de transmisión de una incapacidad general de imprimir. No prueba por sí solo la alimentación bajo cualquier carga.
- No actualizar firmware para probar el puente; la corrección confirmada no requirió hacerlo.

## BLE y control de flujo

- Servicio: `0000ff00-0000-1000-8000-00805f9b34fb`.
- `ff02`: escritura. En esta unidad admite `WriteWithoutResponse` y `Write`; el puente usa `WriteWithoutResponse`.
- `ff01`: notificaciones de respuestas y estado.
- `ff03`: créditos y capacidad de carga. Activar notificaciones en ambos canales antes de enviar.
- `01 nn`: sumar `nn` créditos. Consumir un crédito por escritura y esperar a que haya otro. No inventar créditos al agotarse ni reenviar a ciegas datos de una imagen empezada.
- `02 lo hi`: capacidad de **carga útil** anunciada en little endian; no es un tamaño ATT al que restar otros tres bytes. El SDK Android solicita un MTU de `capacidad + 3`.
- Medición en esta PC: `session.MaxPduSize = 240`, carga anunciada `200`, tres créditos disponibles después de la consulta de modelo.
- Capacidad efectiva actual: mínimo de `MaxPduSize - 3`, carga anunciada y **20 bytes**. El límite de 20 es una decisión empírica comprobada, aunque Windows y la impresora anuncien valores mayores.
- Con 160 bytes + 25 ms: encabezado de Word ilegible/superpuesto; Word completo también fallaba. Con 20 bytes + 25 ms: ese encabezado quedó nítido. El mecanismo interno exacto de la corrupción de escrituras grandes no quedó demostrado; no afirmar que el límite físico universal de todas las MT80 sea 20 bytes.
- Mantener 25 ms entre paquetes de imagen. No optimizar tamaño o velocidad usando solo la muestra diminuta «MT80»; comprobar una imagen compleja y recibir validación física.
- El envío es más lento: una imagen de unos 53 KB requiere más de un minuto con este límite. El tiempo de espera de 90 s del cierre se cuenta **después** de enviar los datos.
- La sesión BLE se abre por trabajo y se libera al finalizar o fallar. El servicio LPR sigue escuchando. No se mantiene una conexión deliberada en reposo.
- El programa no observa el color físico del LED. El manual indica azul para Bluetooth conectado o impresión; la foto posterior del usuario muestra verde al quedar en reposo.

## Comandos observados

| Bytes | Función comprobada/usada |
| --- | --- |
| `10 FF 20 F0` | Identificación del modelo |
| `10 FF 20 F1` | Versión de firmware |
| `10 FF 40` | Estado; `00` fue listo en esta unidad |
| `10 FF 50 F1` | Consulta de batería; conservar respuesta cruda |
| `10 FF 10 00 01` | Densidad de la muestra; esperar `OK` |
| `10 FF F1 03` | Habilitar impresión, igual que el SDK |
| Doce bytes `00` | Despertar impresora, como el SDK |
| `1F 80 01 10` | Papel continuo; esperar `OK` |
| `1B 4A nn` | Avance final de `nn` puntos |
| `10 FF F1 45` | Cierre del trabajo; esperar `OK` o `AA` |

El prefijo de Windows también trae `FC FF 00 02 24 00 01 24`: el SDK identifica el comando `24` como contador de impresión (`setMarkPrintCount`), no como densidad. La prueba corta del encabezado omitió este comando; el puente instalado sigue preservándolo como en los trabajos anteriores.

Windows acepta el trabajo LPR antes de terminar el envío BLE. **Que Word o Windows lo marquen completado no significa que la MT80 haya terminado ni que el papel sea legible.** Incluso un `OK` de cierre requiere comprobación física al validar cambios de imagen.

## Formato de imagen y compresión

- El controlador oficial genera raster crudo `1D 76 30 00 WL WH HL HH`, ancho en **bytes**, alto en filas, ambos little endian; datos por filas, bit más significativo primero, `1 = negro`.
- En el Word estudiado: ancho 210 bytes (1680 puntos), alto 2529 filas, archivo de 531138 bytes; el raster empieza en el desplazamiento 33 y sus píxeles en 41. Son valores de esa muestra, no offsets universales para el parser.
- Se reconstruyó visualmente esa imagen local: texto y gráficos estaban correctos **antes de transmitir por BLE**. Word no había producido la franja superpuesta.
- BLE usa `1F 10` + ancho en bytes (2 bytes **big endian**) + alto (2 bytes **big endian**) + longitud comprimida (4 bytes **big endian**) + flujo **zlib completo**, con cabecera RFC 1950 y Adler-32. No enviar DEFLATE crudo ni el raster USB directamente.
- El SDK `PrinterImageProcessor.getBitmapByteArrayCompress(bitmap, 0, false)` empaqueta así y llama a `Compress.codeESC`.
- `codeESC` usa `deflateInit2` con nivel por defecto (6), método 8, `windowBits = 10` (ventana de 1 KiB), `memLevel = 8`, estrategia 0, `Z_FINISH = 4`. La cabecera observada es `28 91`.
- Se ejecutó **el código ARM original** del compresor con Unicorn, no solo una reimplementación supuesta. Para el raster crudo de Word produjo 59764 bytes, idénticos byte por byte a Python `zlib.compress(..., level=6, wbits=10)`. Para el raster ajustado produjo 53039 bytes, también idénticos. Ambos descomprimieron exactamente.
- Esos tamaños corresponden a los archivos estudiados; pequeñas diferencias entre trabajos de Word son normales. No usar un número de bytes fijo como criterio de validez.
- `ZlibNative.cs` usa P/Invoke contra `zlib1.dll` de Git para Windows. Incluir la DLL junto al ejecutable y su licencia `LICENSE.zlib`. `Compilar.ps1` comprueba que exista. La compresión fija anterior producía ~75 KB para el trabajo complejo; la dinámica reduce su tamaño, pero **la compresión por sí sola no solucionó la corrupción**.
- `RasterEncoder.cs` ajusta el ancho superior a 1616 puntos y el alto superior a 2300 filas antes de comprimir. Es el tamaño A4 de 200 dpi elegido en el SDK Android, **no un máximo de hardware demostrado**. El SDK también contempla otros papeles; este puente aún necesita validación de formatos largos/personalizados.
- Al reducir se hace OR de los puntos negros que caen en cada celda para conservar trazos de un punto; puede engrosar un borde. El SDK además contiene un factor de alto de 1.0648 para MT80, salvo el modelo `MT80L_LJ80CKT`; ese factor no se implementó ni fue necesario para el encabezado confirmado.
- Mantener **un marco comprimido por raster original**. El experimento de bandas de 128 filas añadía saltos visibles en este firmware. No reintroducirlo para ahorrar memoria o como arreglo de transporte sin nueva evidencia física.

## Historial de las pruebas del 12 de diciembre

1. Word con compresión fija: 74900 bytes preparados; enviados todos en ~16 s; sin respuesta final durante 90 s. El usuario vio una franja.
2. Compresión zlib nativa dinámica: muestras cortas con `OK`; verificación local de descompresión exacta de Word. Se instaló en `3779f7b`.
3. Ajuste de alto A4 a 2300: `752a778`. La conversión local era válida, pero seguían paquetes de 160 bytes. El siguiente Word preparó 53085 bytes y se detuvo tras 37153, esperando créditos `ff03` durante 30 s. La foto mostraba superposición. **No quedó demostrada la hipótesis de un límite de 64 KB.**
4. Encabezado de 180 filas dividido en dos bandas, paquetes de 160: `OK` de cierre pero el usuario confirmó deformación.
5. La muestra pequeña Arial «MT80» volvió a salir nítida, confirmada por el usuario.
6. Mismo encabezado en dos bandas, paquetes de **20**: 5110 bytes; `OK`; foto y usuario confirmaron buena nitidez con un corte y blanco entre bandas.
7. Mismo encabezado, **un solo marco** y paquetes de **20**: 5066 bytes; `OK`; el usuario confirmó nitidez y continuidad perfectas. Esta es la configuración que se conserva.

La prueba de bandas de la página completa se verificó solo **sin imprimir**: 18 bandas, 2300 filas en total, cada bloque se descomprimía a la longitud correcta. Ese resultado matemático no evitó los saltos físicos, y se descartó esa variante.

## Compilar, instalar y comprobar sin gastar papel

1. Trabajar sobre los fuentes del repositorio; verificar qué carpeta tiene el Git y qué ejecutable usa el proceso activo.
2. Ejecutar `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Compilar.ps1` desde el repositorio. Compila con `csc.exe` de .NET Framework 4 y metadatos del Windows SDK. Mantener `ZlibNative.cs` entre los fuentes.
3. Para actualizar una instancia en marcha, conservar copia de la versión previa, detener **solo** el proceso cuyo `ExecutablePath` sea el ejecutable MT80 previsto, compilar y arrancar `serve 20223306A2E1` con `Start-Process -WindowStyle Hidden`. Los PID cambian: no reutilizar un número de una sesión anterior.
4. `MT80-Bluetooth.exe probe 20223306A2E1` conecta sin imprimir, comprueba estado y lee batería y firmware. Las consultas WinRT por reflexión desde PowerShell 7 fallaron con «Operation is not supported on this platform»; el ejecutable .NET Framework sí funciona.
5. Verificar escucha exclusivamente en `127.0.0.1:515`, proceso, colas Windows, log y archivos `.pendiente`/`.enviando`. Una cola con estado Windows «Normal» no valida la entrega física.
6. `git diff --check` antes del commit. Los `.exe` se generan al compilar y están ignorados; comprobar que la DLL zlib requerida y su licencia estén disponibles al copiar/clonar.
7. Para validar impresión, usar primero una franja compleja de documento; `muestras/franja-tipografia.prn` sirve como control pequeño, pero no como única prueba. El archivo de Word del usuario no se distribuye como muestra de Git.

## Investigación local reproducible

- `.mt80-protocol/full/sources/com/luckprinter/sdk_new/device/normal/base/PrinterImageProcessor.java`, `BaseNormalDevice.java`, `BaseLujiangA4Device.java`, `BaseA4Device.java`, `A4DotSize.java` y `device/normal/a4/MT80.java`: protocolo y tamaños del SDK.
- `.mt80-protocol/full/sources/J4/{a,c,d,e,f}.java`: enlace BLE, créditos, MTU y escrituras. El SDK suma créditos y espera hasta 30 s al agotarse.
- `.mt80-protocol/native.so`: biblioteca ARMv7 `libPrinterNative.so`, extraída de `arm.apk`. `native.asm` fue generado inicialmente con modo ARM incorrecto y contiene instrucciones falsas; para analizar usar **Thumb**.
- Herramienta disponible: `C:\Users\PC\AppData\Local\Android\Sdk\ndk\28.2.13676358\toolchains\llvm\prebuilt\windows-x86_64\bin\llvm-objdump.exe -d --triple=thumbv7 ...`.
- `codeESC` empieza en `0x596c`; el envoltorio zlib en `0x5e50`; `deflateInit2` en `0x6270`; `deflate` en `0x65ac`. Direcciones correspondientes solo a este archivo nativo.
- Python utilizable: `C:\Users\PC\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe`; no usar el alias `python.exe` de WindowsApps, que no arrancó en este entorno.
- `.mt80-protocol/check_sdk_compressor.py` emula la rutina zlib original con Unicorn, carga segmentos ELF, aplica relocaciones y sustituye malloc/free/memcpy/memset. Dependencias locales en `.mt80-protocol/pydeps` (`unicorn`, `pyelftools`); no se instalaron globalmente. Entrada: raster binario; salida: zlib; comprueba ida y vuelta e igualdad con zlib de Python.
- Se conserva una versión reutilizable en el repositorio: `investigacion/comparar-compresor-sdk.py`. Uso: `python comparar-compresor-sdk.py RUTA_NATIVE.SO RASTER.BIN SALIDA.ZLIB [CARPETA_DEPENDENCIAS]`. Fija el SHA-256 `25a908623b549f98256c7fb1a682c7bff42528882e4992587211a8bea3a369c6` para evitar ejecutar direcciones de otra versión del SDK. No incluye el APK ni los documentos del usuario, y no imprime.
- `.mt80-protocol/word-header-test.prn` es la prueba corta real. `word-header-wire.bin` y `word-bands-wire.bin` pertenecen a **experimentos de bandas**, no asumir que reflejan el ejecutable actual.
- Los fuentes `RasterEncoder-bandas-confirmado.cs` y `BlePrinter-paquetes20-confirmado.cs` guardan el estado intermedio con nitidez y salto. No sustituir con ellos la versión continua final.
- `word-input.png` en la carpeta MT180 reconstruye el documento original sin deformación. Los `.bin`, `.zlib`, `.prn` y esa imagen contienen contenido del usuario y deben quedarse locales.

## Puntos pendientes para otra sesión

- Imprimir una página completa por **la cola de Word** con esta versión y confirmar físicamente final, proporción, gráficos y márgenes. Después probar varias páginas. Mantener consumo de papel acordado con el usuario.
- Verificar que el contador `FC FF ... 24 ...` y los comandos de avance de trabajos completos no generen saltos adicionales; la prueba corta usó el prefijo mínimo del SDK.
- Si vuelve a fallar, conservar el trabajo y el log, distinguir un crédito agotado de un cierre sin respuesta, y mirar las respuestas cortas `ff01` que ahora se registran. El SDK reconoce `FF 01` sin papel, `FF 02` tapa, `FF 03`/`FF 13` temperatura y `FF 04` batería baja; el puente aún no convierte todos esos avisos asíncronos en errores específicos.
- No optimizar a paquetes mayores sin prueba física compleja. No volver a dividir el raster como arreglo genérico: ya se comprobó el hueco entre bandas.

## Referencias y puntos Git anteriores

### Paquete instalador 0.2.0, creado después de confirmar el encabezado

- El usuario pidió un solo paquete para otra PC Windows 10/11 con **USB y Bluetooth**. Se creó `paquete/salida/MT80-USB-Bluetooth-Setup-0.2.0-x64.exe` (~2.4 MB), con fuentes y detalles en `paquete/README.md`. El `.sha256` es opcional para verificar la copia; solo se necesita el EXE para instalar.
- Soporte declarado: Windows 10 build 19041 / versión 2004 o posterior y Windows 11 **Intel/AMD x64** con .NET Framework 4.8. No afirmar soporte x86 ni ARM64: la DLL zlib y el filtro incluidos son x64. Bluetooth requiere adaptador BLE. La PC de destino no necesita el SDK ni Python.
- `paquete/fabricante` contiene seis archivos originales del DriverStore: INF, CAT, GPD MT80, manifiesto MT80, XML de pipeline y filtro nativo. Se conservan sin alterar; CAT y DLL tienen firma válida de Xiamen Lujiang. INF versión `12.1.24.72`, fecha 30/06/2026. No editar el INF para personalizar nombres ni invalidar el catálogo.
- Solo se distribuyen esos archivos oficiales y los propios necesarios. El EXE original NSIS del fabricante no hace falta para esta instalación; no se incluye. Dependencias nativas del filtro y zlib son de Windows, sin dependencia observada del redistribuible VC++.
- `Compilar.ps1` ahora admite `-OutputDirectory` y compila explícitamente x64. La construcción del paquete no reemplaza el ejecutable de desarrollo que esté imprimiendo. Mantener BLE 20 bytes + 25 ms y raster continuo.
- `paquete/Configurar.cs` crea una GUI .NET WinForms independiente, sin consola: ejecuta `scan`, permite elegir la dirección y usa `probe` sin imprimir. Guarda `%LOCALAPPDATA%\MT80 Bluetooth\impresora.txt`; no fija la dirección de desarrollo dentro del instalador.
- Al guardar, inicia `MT80-Bluetooth.exe serve DIRECCION` oculto. `--auto` lee esa configuración y se inicia al logon mediante HKLM Run, en la sesión del usuario y sin privilegios elevados. La ejecución al finalizar Setup usa `runasoriginaluser`. El puente sigue siendo una aplicación interactiva en segundo plano, no un servicio de Session 0.
- Un listener de otro programa/otra sesión no se considera automáticamente propio. El configurador avisa de conflicto; solo una sesión puede usar el LPR local a la vez. Configuración y documentos siguen siendo por usuario.
- `Instalar-Colas.ps1` valida versión de Windows/.NET, archivos, manifiesto SHA-256 y firmas antes de cambiar Windows. Requiere token UAC de administrador en la fase de instalación. Usa `pnputil`, registra el INF exacto del DriverStore con `Add-PrinterDriver`, crea LPR/cola Bluetooth y rechaza conflictos. Revierte solo lo recién creado si falla.
- USB se prepara mediante el paquete PnP; **no se inventa un puerto USB001** si no existe. Windows crea la cola MT80 al conectar la unidad; las colas USB existentes se conservan. El instalador no cambia la impresora predeterminada.
- La desinstalación detiene solo los ejecutables de su carpeta, quita la cola/puerto Bluetooth si corresponden y su autostart; conserva controlador/cola USB y documentos/registros locales. No borrar DriverStore para desinstalar este puente.
- Inno Setup 6.7.4 fue descargado del enlace oficial y se verificó su firma Pyrsys B.V. Herramienta local: `D:\Desarrollo\Drivers\MT180\.tools\Inno\ISCC.exe`. No incluir `.tools` en Git ni en la distribución. La compilación es para uso no comercial conforme a esa edición; revisar licencia del compilador si se cambia el uso.
- Construir: `paquete/Construir-Instalador.ps1 -IsccPath RUTA_ISCC`. El empaquetado tiene lista explícita de archivos y rechaza extras; nunca empaquetar la carpeta de investigación ni datos reales del usuario.
- `paquete/Verificar-Paquete.ps1` comprueba payload íntegro, firmas, los límites BLE del binario, validación positiva/negativa de direcciones y rechazo de un GPD alterado en una copia. Se ejecutó con éxito, sin instalar colas ni imprimir. Scripts del payload llevan BOM UTF-8 para PowerShell 5.1.
- Durante la prueba negativa se detectó que un proceso PowerShell 5.1 lanzado desde `Start-Process` bajo PowerShell 7 puede heredar rutas de módulos incompatibles: `Get-FileHash` no aparecía. Los scripts de instalación/desinstalación ahora anteponen `$PSHOME\Modules` a su búsqueda de módulos; repetir este caso si se modifica el lanzador.
- Se renderizó e inspeccionó la GUI y el binario del payload buscó/detectó la MT80 real con sonda satisfactoria. No hubo impresión de prueba del instalador y las colas actuales permanecieron intactas.
- **No se probó una instalación completa en una PC limpia.** La prueba de instalación en esta PC se detuvo antes de mutaciones por falta de token de administrador de Windows. `sandbox_permissions=require_escalated` no equivale a elevación UAC. Setup final sí declara `PrivilegesRequired=admin`; no eliminar el guard de administrador para hacer pasar la prueba.
- **El instalador y ejecutables propios no están firmados con un certificado comercial.** Los componentes oficiales sí mantienen firma válida; no desactivar verificaciones ni políticas de seguridad para instalar.
- La instalación manual de desarrollo en `D:\Desarrollo\Drivers\MT80` sigue ejecutándose como antes. Crear el paquete no migró esta PC a Program Files ni creó autostart aquí. El siguiente paso es validar instalación/USB/BLE en otra PC y después una página completa/multipágina.

- `bd55656`, etiqueta `primera-impresion-legible`: primera muestra legible.
- `7dce537`: conservación de trazos finos al reducir ancho y muestra Arial.
- `1c8c404`: evidencia fotográfica de Arial confirmado.
- `3779f7b`: zlib dinámico de ventana de 1 KiB y licencia/dependencia nativa.
- `752a778`: ajuste del alto A4 a 2300 filas.
- [Producto LuckJingle MT80](https://www.lujiangtech.com/products/a4-thermal-printer-mt103/).
- [Manual de MT80 y LED](https://device.report/m/94cb296132896db4752fa45e125a19e570cde9d5da519cd824d87f54f049e861).
- [RFC 1950: zlib](https://www.rfc-editor.org/rfc/rfc1950), [RFC 1951: DEFLATE](https://www.rfc-editor.org/rfc/rfc1951).
- Se consultaron proyectos de impresoras similares, entre ellos [thermal-pocket-printer](https://github.com/ChiaraCannolee/thermal-pocket-printer/blob/main/PROTOCOL.md) y [thermoprint](https://github.com/tomLadder/thermoprint/blob/main/REVERSE_ENGINEERING.md). Son referencias de otras unidades/modelos; la confirmación principal de esta configuración proviene del SDK local y del papel observado por el usuario.

### Asistente único 1.0.1 (13 de diciembre de 2026)

- El EXE incorpora una página de búsqueda y selección BLE antes de instalar. El puente extraído temporalmente ejecuta solo `scan`. Si hay varias unidades se exige elegir una. Se puede posponer incluso sin adaptador y preparar ambas conexiones.
- Una vez preparado el controlador USB por PnP y creada la cola Bluetooth, el asistente invoca `MT80-Configurar.exe --conectar DIRECCION` en la sesión del usuario original. Comparte la sonda y el arranque con el configurador del menú Inicio. Un fallo permite reintentar o completar la conexión más tarde. Ejecutar el instalador con doble clic y aceptar UAC cuando lo solicite.
- El verificador también comprueba que la entrada del asistente rechace direcciones inválidas. La validación del paquete pasó. En la comprobación actual la búsqueda desde Windows terminó sin detectar ninguna MT80 anunciándose. La instalación nueva completa y la impresión en la PC de destino siguen pendientes.

### Compatibilidad Windows 10 1909 (14 de diciembre de 2026)

- El usuario mostró una captura de la PC de destino con Windows 10 Pro versión 1909, compilación 18363.1556. El instalador 1.0.1 rechazó ese sistema antes de mostrar el asistente porque exigía compilación 19041. El mensaje de Inno también puede señalar arquitectura no admitida; todavía falta corroborar si esa PC es x64.
- El paquete 1.0.2 permite desde Windows 10 compilación 18363 en Inno, el script y el manifiesto. Windows 10 1909 incluye .NET Framework 4.8 según Microsoft; las API GattSession utilizadas aparecieron desde la compilación 15063. Esto justifica ampliar el umbral, pero la instalación e impresión de USB/BLE en esa PC siguen pendientes.
- La construcción y Verificar-Paquete.ps1 pasaron en la PC de desarrollo. El filtro oficial y zlib incluidos son x64, por lo que no hay soporte para Windows de 32 bits. No afirmar que el error quedó resuelto en la PC de destino sin repetir allí la instalación.

### Instalación real en Windows 10 1909, corrección 1.0.3 (14 de diciembre de 2026)

- La PC de destino es x64, Windows 10 Pro 1909 build 18363.1556. El instalador 1.0.2 llegó a la fase de colas, pero Inno mostró un error de ejecución.
- El registro entregado en `Z:\instalacion.log` estaba accesible en esta PC como `\\ARCANAS\hddnas\instalacion.log`. Dos intentos mostraron que `pnputil` agregó el paquete y lo publicó como `oem34.inf`, con texto de que estaba actualizado en todos los destinos aplicables, pero terminó con código 259. El script trató el 259 como error y no llegó a crear las colas.
- Microsoft documenta 259 (`ERROR_NO_MORE_ITEMS`) para `pnputil /add-driver /install` cuando no hay dispositivos coincidentes o ya usan un controlador mejor. La versión 1.0.3 acepta ese código y, antes de continuar, exige encontrar en DriverStore el INF idéntico por SHA-256. Mantiene el rechazo de otros códigos y la reversión de cola/puerto nuevos si falla.
- Sigue pendiente confirmar en esa PC la creación de ambas colas y la impresión física USB/BLE desde Word. No confundir la aceptación de `pnputil` con esa validación final.
