# DataSender (C# Telemetry Client)

Cliente de telemetría en **C# (.NET Framework)** diseñado para extraer la información de calidad del aire desde archivos de texto generados por los dataloggers (ej. `DATOS.TXT`) y transmitirla en tiempo real a una API REST centralizada.

Este proyecto fue desarrollado para sustituir los antiguos scripts de Python/Node.js, ofreciendo mayor estabilidad, reintentos de conexión y una interfaz de usuario nativa de Windows (WinForms).

## Características Principales

- **Monitoreo en Tiempo Real**: Utiliza `FileSystemWatcher` para detectar instantáneamente cuando el hardware actualiza el archivo `DATOS.TXT`.
- **Mapeo Dinámico**: Permite al usuario mapear visualmente qué columna del archivo de texto corresponde a qué contaminante (PM2.5, O3, Temp, etc.).
- **Tolerancia a Fallos**: Implementa **Polly** para reintentar la transmisión de datos automáticamente si hay pérdida temporal de conexión a internet o si el backend está caído.
- **Configuración Persistente**: Toda la configuración (Token JWT, URL de la API, rutas, mapeos) se guarda de manera segura en `%APPDATA%\data-sender\config.json`, por lo que **no hay credenciales hardcodeadas** en este repositorio.
- **Logging Avanzado**: Usa **NLog** para registrar tanto en consola como en la interfaz gráfica todos los eventos y errores del flujo de datos con rotación diaria automática.

## Requisitos

- **.NET Framework 4.7.2** o superior (entorno Windows).
- Acceso de lectura al archivo de texto generado por los módulos de calidad del aire (puede ser una ruta local o de red).
- Credenciales (Token JWT o API Key) para conectarse a la API central de MongoDB.

## Instalación y Compilación

1. Clona este repositorio.
2. Abre la solución `DataSender.sln` secundaria generada.
3. Restaura los paquetes NuGet (si usas Visual Studio, se hará automáticamente. Vía línea de comandos: `nuget restore`).
   Dependencias principales:
   - `Newtonsoft.Json` (Serialización)
   - `NLog` y `NLog.Windows.Forms` (Registro de eventos)
   - `Polly` (Políticas de resiliencia y reintentos)
4. Compila el proyecto en tu entorno preferido (F5 en Visual Studio).

## Uso

1. Ejecuta `DataSender.exe`.
2. En la interfaz gráfica:
   - Ingresa la URL de la API (Ej. `https://tu-dominio.com/api/sensor/`).
   - Ingresa el **ID de la Estación** asociada a ese módulo de HW.
   - Pega tu Token de Autorización si la API lo requiere.
   - Selecciona la ruta completa hacia el archivo `DATOS.TXT`.
   - Ajusta la frecuencia mínima en minutos (ej. 5 min).
3. Haz clic en **Configurar Mapeo** para asignar las variables correctas a la estructura esperada por la API.
4. Presiona **Iniciar Envío**. El cliente se quedará monitoreando y reportando en los logs cualquier éxito o error de conexión.

## Estructura de Seguridad
- El archivo `config.json` que almacena tus tokens **no** se sube a control de versiones (ya está contemplado en el `.gitignore`).
- La carpeta `bin` y `obj` están excluidas para mantener el repositorio ligero.
