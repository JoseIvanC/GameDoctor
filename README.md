# GameDoctor

GameDoctor es una aplicación de escritorio para Windows que registra FPS y ayuda a investigar caídas de rendimiento en videojuegos. Está desarrollada en C# con WPF y .NET 10.

## Funciones

- Captura FPS en vivo del proceso seleccionado y muestra su evolución.
- Monitoriza el uso de CPU, GPU y RAM, además de las temperaturas disponibles.
- Importa capturas CSV de PresentMon y guarda el historial de las sesiones en Excel.
- Genera un informe con posibles causas de las caídas de FPS a partir de las muestras registradas.

## Ejecutar el proyecto

Instala el SDK de .NET 10 en Windows. Abre GameDoctor.slnx en Visual Studio y presiona F5. También puedes ejecutar el proyecto desde la raíz del repositorio.

~~~powershell
dotnet run --project .\GameDoctor\GameDoctor.csproj
~~~

Para la captura en vivo necesitarás la [edición de consola de PresentMon](https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.1). GameDoctor permite seleccionar su ejecutable al iniciar la captura. Si Windows deniega el acceso a PresentMon, revisa sus [requisitos de permisos](https://github.com/GameTechDev/PresentMon#privilege-requirements).

## Capturar una partida

1. Abre una partida y elige su ventana en **Buscar juegos abiertos**.
2. Activa **Iniciar monitoreo** para registrar los datos de hardware.
3. Pulsa **Iniciar FPS en vivo** y juega al menos 20 segundos con lecturas válidas.
4. Abre **Diagnóstico inteligente** y pulsa **Analizar mi PC**.
