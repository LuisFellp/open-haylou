[English](README.md) | [Português](README.pt-BR.md) | **Español**

<img src="docs/icone.png" alt="" width="96">

# Open Haylou

**Para el Haylou S40, en Windows.** Proyecto independiente, sin relación con Haylou.

La alternativa open source a **Haylou Sound** para el headset Haylou S40. Funciona de forma nativa en Windows 11 y se comunica con el headset por Bluetooth: sin móvil, sin emulador y sin cuenta.

![La app con el espectro en vivo, el control multimedia y los ajustes del headset](docs/pantalla-es.png)

[**Descargar la última versión**](../../releases/latest)

## Por qué usarla en lugar de Haylou Sound

| | Open Haylou | Haylou Sound |
|---|---|---|
| Dónde funciona | Windows 11, nativa | Android e iOS |
| Cuenta | No hay | Cuenta Haylou o modo invitado |
| Permiso de ubicación | Nunca lo pide | Lo pide, para encontrar el headset |
| SDK de Facebook y Google Analytics | Ninguno | Incluye ambos |
| Código | Abierto, GPL-3.0 | Cerrado |
| Curvas de EQ propias | Sin límite | Hasta 8 |
| Importar y exportar curvas (Equalizer APO, AutoEq) | Sí | No |
| Comparar dos curvas con un botón y deshacer | Sí | No |
| Espectro en vivo de lo que suena | Sí | No |
| Perfil por programa o juego | Sí | No |
| Transparencia automática en llamadas | Sí | No |
| Atajos de teclado | Sí | No |
| Códec en uso y elección entre AAC y SBC en el PC | Sí | No |

**Dónde Haylou Sound sigue siendo mejor:** funciona lejos del PC, admite otros modelos de Haylou, tiene una biblioteca de curvas listas (Sound Market), restaura los valores de fábrica y es la vía comprobada para actualizar el firmware.

<sub>Haylou Sound se revisó en el paquete de Android, versión 1.5.8, en diciembre de 2026. La versión de iOS puede ser distinta. Exodus Privacy también muestra los [rastreadores encontrados en la versión 1.3.7](https://reports.exodus-privacy.eu.org/en/reports/520069).</sub>

## Qué hace

- **Ecualizador:** 10 bandas arrastrables, los preajustes del headset, curvas con nombre, comparar, deshacer con Ctrl+Z e importar o exportar en `.txt`
- **Espectro en vivo:** detallado, en 10 bandas alineadas con el ecualizador o en barras, con caída, cuadros por segundo y retraso del Bluetooth ajustables. El color de la ventana sigue el sonido. La curva aparece cuando tocas el ecualizador
- **Control multimedia:** lo que suena en el PC, anterior, reproducir o pausar y siguiente
- **Ruido:** ANC con intensidad y filtro de viento, adaptativo y transparencia
- **Sonido:** audio espacial (dinámico o estático, con escenas de música, carrera y película), modo juego, LDAC y dos dispositivos
- **Automatización:** perfiles que se aplican al abrir un programa y se deshacen al cerrarlo, y transparencia mientras un programa usa el micrófono
- **Códec:** cuál está en uso, su tasa real en AAC y la elección entre AAC y SBC
- **Windows:** icono en la bandeja con batería y modos de ruido, atajos, aviso de batería baja, inicio con Windows, micrófono del headset activado o desactivado y ventana siempre visible
- **Headset:** renombrar, encontrar, actualizar el firmware y opciones ocultas (experimental)
- En español, inglés y portugués, con tema claro, oscuro o negro (OLED) y el color de énfasis que elijas, o el color de la portada de la música que suena

## Instalar

1. Descarga el `.zip` en [Releases](../../releases/latest) y extrae la carpeta.
2. Conecta el S40 a Windows por Bluetooth.
3. Abre `S40.exe`.

El programa no tiene firma digital, así que Windows puede mostrar un aviso de SmartScreen la primera vez. No hace falta instalar .NET. Requiere Windows 11 de 64 bits (x64).

## Qué necesita administrador

La app se ejecuta como usuario normal. Windows solo muestra la petición de permiso cuando usas una de estas tres funciones:

| Función | Por qué |
|---|---|
| Medir el códec en uso (botón **Medir**) | Lee el tráfico Bluetooth del PC durante la medición |
| Cambiar entre AAC y SBC | Modifica una opción del controlador Bluetooth de Windows |
| Activar o desactivar el micrófono del headset | Activa o desactiva un dispositivo de Windows |

Todo lo demás funciona sin eso: ecualizador, ruido, audio espacial, espectro, multimedia, perfiles, atajos y actualización del firmware. Si rechazas la petición, solo deja de funcionar esa función.

## Conviene saber

- El headset habla con una app a la vez. Si usas Haylou Sound en este PC con un emulador de Android, ciérralo antes.
- Al cerrar la ventana, la app sigue en la bandeja. Para terminarla, usa **Salir** en el icono.
- **Encontrar:** el headset pita cada vez más fuerte hasta que lo detienes. Solo funciona si está encendido y conectado al PC.
- **Audio espacial:** al activarlo se desactiva LDAC, y el headset se reconecta en unos segundos.
- **LDAC:** la opción sirve para móviles y otros dispositivos que envían LDAC. En el PC no cambia nada, porque el controlador de audio de Windows no envía LDAC.
- **Cambiar el códec** modifica una opción del controlador de Windows (`BluetoothAacEnable`), vale para todos los auriculares del PC y reinicia el Bluetooth. Elegir AAC lo deshace. Si un video abierto se detiene con un error de audio, recarga la página.
- **SBC:** la app muestra el máximo calculado del S40 (245 kbps), porque el chip Bluetooth codifica el sonido y no informa la tasa real.
- **Micrófono del headset:** cuando un programa lo usa, el Bluetooth pasa al modo de llamada y el sonido empeora. Desactivarlo lo evita.
- **Opciones ocultas:** existen en el código de la app original, pero aún no sabemos cómo funcionan en el S40. Si cambias lo que hacen los botones del headset, la app no puede volver a dejarlo como estaba.
- **Preajustes:** el headset no informa sus curvas, así que el dibujo es solo ilustrativo.
- **Carpeta de ajustes:** la app se llamaba Haylou S40, así que el programa sigue siendo `S40.exe` y tus ajustes se quedan en `%LOCALAPPDATA%\HaylouS40`.
- **Privacidad:** el espectro usa la salida de sonido del PC, no el micrófono, y nada se graba ni se envía. La app solo se conecta a internet para ver en GitHub si hay una versión nueva, una vez al día (se puede desactivar), y al servidor de Haylou cuando buscas una actualización del headset.
- **Actualización del firmware:** el archivo viene del servidor de Haylou y solo se graba cuando lo confirmas. Se probó **solo con un headset simulado**. Si prefieres no arriesgarte, usa Haylou Sound en el móvil.

Probado con un único S40. Falta probar en el headset real: guardar un nombre nuevo, el pitido de "Encontrar", la función de los botones y la actualización del firmware.

## Compilar

Con el SDK de .NET 10:

```
dotnet publish app -c Release -o programa
```

El protocolo del headset está en [docs/protocolo.md](docs/protocolo.md) (en portugués).

## Licencia

[GPL-3.0](LICENSE): puedes usarla, estudiarla, modificarla y compartirla, y las versiones modificadas que distribuyas deben seguir abiertas con la misma licencia. Como permiso adicional de la sección 7, puede combinarse y distribuirse con el runtime de Microsoft .NET, el Windows App SDK y Win2D.

Proyecto independiente, sin relación con Haylou ni aprobación suya. Haylou y Haylou Sound son nombres de sus respectivos dueños.
