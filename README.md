# Syncthing Headless

Lanzador portable todo-en-uno para ejecutar Syncthing en segundo plano en Windows sin mostrar ventanas de consola.

## Características

- **Un solo `.exe`:** `Syncthing-Headless.exe` incluye `syncthing.exe` embebido y su icono oficial.
- **Sin ventanas:** Ejecuta `syncthing.exe --no-console --no-browser` completamente oculto en segundo plano.
- **Primera ejecución amigable:** La primera vez que se abre en una PC, espera a que `127.0.0.1:8384` esté listo y abre la interfaz web en el navegador predeterminado para que quede guardada la ruta.
- **Inicio automático con Windows:** Se registra automáticamente en `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (sin requerir permisos de administrador).

## Opciones de línea de comandos

- `--no-startup`: Inicia Syncthing oculto sin registrar el inicio automático en Windows.
- `--uninstall`: Elimina la entrada de inicio automático del registro de Windows.

## Compilar desde el código fuente

1. Coloca `syncthing.exe` (y opcionalmente `src\syncthing.ico`) en la raíz del proyecto.
2. Ejecuta:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
