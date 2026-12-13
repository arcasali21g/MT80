# Instalador MT80 USB + Bluetooth 1.0.1

`salida/MT80-USB-Bluetooth-Setup-1.0.1-x64.exe` es el único archivo necesario para llevar a otra PC. El `.sha256` adjunto sirve para comprobar su integridad; no es un requisito de instalación.

## Instalación en otra PC

1. Windows 10 versión 2004 / build 19041 o posterior, o Windows 11, para **Intel/AMD de 64 bits**. No incluye Windows de 32 bits ni ARM64. Requiere adaptador Bluetooth LE para la conexión inalámbrica y .NET Framework 4.8, incluido en esas versiones de Windows.
2. Ejecutar el instalador y aceptar UAC. Se necesita un administrador para agregar el controlador y las colas.
3. En la pantalla Conexión Bluetooth del asistente, presionar Buscar impresoras, elegir la MT80 encendida y continuar. Si la impresora está apagada, se puede posponer la selección hasta después de instalar. El paquete no contiene la dirección de la impresora de desarrollo: se elige por usuario.
4. Para Bluetooth elegir **MT80 Bluetooth** al imprimir. Para cable conectar y encender la impresora; Windows crea su cola **MT80** usando el controlador ya preparado. Las dos conexiones pueden coexistir y no hace falta reinstalar para alternar entre ellas.

El puente se inicia oculto al iniciar sesión si se mantiene la opción predeterminada del instalador. No es un servicio de sistema: las API Bluetooth se usan en la sesión interactiva. Solo una sesión puede atender el puerto local de impresión a la vez. Los trabajos fallidos y registros se conservan por usuario.

El configurador comprueba conexión sin imprimir. No envía una página de prueba ni cambia la impresora predeterminada. La desinstalación retira la cola Bluetooth y su inicio automático; conserva el controlador y cola USB, y los documentos locales pendientes de revisión.

## Componentes

- Puente .NET Framework y `MT80-Configurar.exe`, más sus archivos de configuración de .NET 4.8.
- `zlib1.dll` x64 y `LICENSE.zlib`.
- INF, CAT, GPD, manifiesto, XML y filtro nativo oficiales, copiados sin alteraciones del paquete instalado de Xiamen Lujiang. El controlador es versión `12.1.24.72`, fecha INF 30/06/2026. CAT y filtro mantienen su firma válida.
- Scripts de instalación/desinstalación, instrucciones y manifiesto SHA-256 de todos los componentes.

Las dependencias nativas observadas del filtro son `prntvpt.dll`, `KERNEL32.dll`, `ADVAPI32.dll`, `ole32.dll` y `OLEAUT32.dll`; zlib usa `KERNEL32.dll` y `msvcrt.dll`. No se detectó dependencia del redistribuible Visual C++. La aplicación usa .NET/WinRT del sistema; la PC de destino no necesita el SDK, Python, Java ni Inno Setup.

El controlador original está firmado. El nuevo instalador y los ejecutables comunitarios todavía **no tienen firma Authenticode propia**; puede aparecer un aviso de editor desconocido. No se alteran la comprobación de firmas de Windows ni su configuración de seguridad.

## Construcción reproducible

En la raíz del repositorio, con .NET Framework y Windows SDK instalados para compilar:

```powershell
.\paquete\Construir-Instalador.ps1 -IsccPath 'RUTA\ISCC.exe'
.\paquete\Verificar-Paquete.ps1
```

Se usó Inno Setup **6.7.4**, descargado del enlace del [sitio oficial](https://jrsoftware.org/inno-setup/downloads) y con firma de Pyrsys B.V. validada antes de ejecutarlo. El compilador es una herramienta de desarrollo y no se incluye en el paquete distribuido.

La construcción usa una lista explícita de archivos y rechaza extras en `build/payload`; no empaqueta el repositorio completo. No debe incluir documentos reales, las APK investigadas, colas, registros ni fotos. El manifiesto se vuelve a comprobar antes de instalar. Los scripts incluidos llevan BOM UTF-8 para PowerShell 5.1.

Para la instalación: `pnputil /add-driver ... /install` prepara el paquete firmado; si hace falta, `Add-PrinterDriver` registra MT80 usando su INF exacto en DriverStore. Se crea la cola LPR local únicamente si no existe, y se rechazan nombres o puertos existentes con otra configuración. Un fallo revierte solo la cola y puerto recién creados. No se elimina una cola USB ni se añade un puerto USB ficticio.

## Validación y límite actual

- Compilación del EXE y validación positiva de archivos, hashes, firmas, sistema y módulo de impresión.
- Ejecutable del paquete: búsqueda BLE y sonda real satisfactorias de `MT80_E1A2_L`, modelo `MT80T_LJ80CKT`, firmware `V1.4.3`, escrituras de 20 bytes.
- Configurador compilado, renderizado e inspeccionado; direcciones válidas aceptadas e inválidas rechazadas.
- La verificación negativa modifica una copia de un GPD y confirma que se rechaza sin instalar nada.
- Las colas existentes USB y Bluetooth siguieron presentes y en estado Normal. No se gastó papel para probar el empaquetado.
- **Todavía no se ejecutó una instalación completa en una PC limpia Windows 10/11.** El intento de integración sobre esta PC se detuvo correctamente al comprobar que el proceso de prueba no tenía token de administrador de Windows; la aprobación del sandbox no equivale a UAC. El instalador final sí solicita elevación mediante su manifiesto.
- Sigue pendiente la validación física de una página completa y de varias páginas del puente. El resultado físico confirmado es el encabezado complejo nítido y continuo de `AGENTS.md`.

No confundir validación de archivos y conectividad con validación de una instalación limpia o de documentos completos.
