# YFTPd

Servidor **FTP y SFTP** para Windows con una interfaz **WinUI 3** moderna, clara y disponible en **español, inglés, catalán, francés, italiano y portugués**. La misma aplicación puede ejecutar ambos protocolos a la vez, compartir una carpeta y usar una única cuenta, con opciones explicadas mediante botones de ayuda.

![Inicio de YFTPd](docs/images/dashboard.png)

## Características

- **FTP y SFTP simultáneos**, cada uno con su propio puerto y límite de conexiones.
- **Interfaz WinUI 3** con Mica/Acrylic, tarjetas, navegación lateral y estados en vivo.
- **Tema claro, oscuro o del sistema** y **8 colores de énfasis**. El tema se aplica al instante; al cambiar el énfasis, YFTPd ofrece reiniciarse para aplicarlo a todos los controles de forma segura.
- **Seis idiomas** con cambio inmediato desde Ajustes: español, inglés, catalán, francés, italiano y portugués. En la publicación solo se incluyen las carpetas de idioma necesarias.
- **Botón de ayuda (ⓘ)** en cada opción de configuración, con una explicación breve y directa.
- **Cuenta compartida** para FTP y SFTP, con contraseña protegida con **DPAPI**.
- **Carpeta raíz común** (los clientes no pueden salir de ella) y modo **solo lectura**.
- **SFTP con cifrado SSH**, claves de host persistentes y límite de inactividad.
- **Autenticación SFTP solo por contraseña**: se rechazan las claves públicas no registradas (la librería base las aceptaba sin comprobarlas; YFTPd lo bloquea).
- **FTP en modo pasivo** con rango de puertos configurable.
- **Registro en vivo** de FTP/SFTP, filtros, limpieza y exportación a texto.
- **Inicio automático** de los servidores al abrir la aplicación (opcional).
- **Ventana normal**: no se queda fija en primer plano; puedes poner otras ventanas encima.
- **Pruebas de integración** que arrancan ambos servidores y verifican subida, descarga, borrado, listado y solo lectura.

## Capturas

| Inicio | SFTP |
| --- | --- |
| ![Inicio](docs/images/dashboard.png) | ![SFTP](docs/images/sftp.png) |

| FTP con ayuda | Registro |
| --- | --- |
| ![FTP y ayuda](docs/images/ftp-help.png) | ![Registro](docs/images/logs.png) |

| Ajustes en claro | Ajustes en oscuro |
| --- | --- |
| ![Ajustes claros](docs/images/settings-light.png) | ![Ajustes oscuros](docs/images/settings-dark.png) |

| Inicio en inglés |
| --- |
| ![Inicio en inglés](docs/images/dashboard-en.png) |

También puedes ver la pantalla de [primer inicio](docs/images/first-run.png) y la de [cuenta y permisos](docs/images/account.png).

## Requisitos

- **Windows 10 1809** (build 17763) o posterior; Windows 11 recomendado para Mica.
- **.NET 10 SDK** (10.0.303 o superior). El repositorio incluye `global.json`.
- Para compilar desde Visual Studio: carga de trabajo **Desarrollo de escritorio con C++** / **WinUI** y Windows App SDK.
- Puertos libres, por defecto **2121** (FTP) y **2222** (SFTP).

El proyecto usa **Windows App SDK 1.8** y **.NET 10**. La compilación de la app incluye Windows App SDK de forma autocontenida; la publicación final también puede incluir el runtime de .NET.

## Compilar y ejecutar

```powershell
dotnet build YFTPd.sln
```

El ejecutable de depuración queda en:

```text
src\YFTPd.App\bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64\YFTPd.exe
```

Ejecuta `YFTPd.exe` **desde su propia carpeta** (o con Visual Studio, F5). La aplicación es un ejecutable de escritorio. El primer arranque puede tardar unos segundos mientras Windows carga el runtime de Windows App SDK.

### Compilar x64 y generar el instalador

```powershell
.\build.ps1
```

Este comando:

- Publica la aplicación **x64 autocontenida** en `build\app-x64`.
- Elimina las carpetas de idioma que no corresponden a los seis idiomas soportados.
- Genera el instalador `build\YFTPd-Setup-x64.exe` con Inno Setup 6.

El instalador es **por usuario** (no requiere administrador), instala en `%LOCALAPPDATA%\Programs\YFTPd`, crea el acceso directo del menú Inicio y permite crear uno en el escritorio. Al no estar firmado con un certificado de confianza, Windows SmartScreen puede pedir confirmación la primera vez: elige **Más información → Ejecutar de todas formas**.

### Publicar una versión autocontenida sin instalador

```powershell
dotnet publish src\YFTPd.App\YFTPd.App.csproj -c Release -r win-x64 --self-contained true
```

La carpeta publicada queda en:

```text
src\YFTPd.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\
```

Incluye .NET 10 y Windows App SDK; no hace falta instalar nada más en el equipo destino. El tamaño es grande (unos 214 MB) precisamente por eso.

### Idioma

El idioma se cambia en **Ajustes → Idioma** y se aplica al instante, sin reiniciar. La preferencia se guarda en la configuración. Las traducciones están integradas en la aplicación; el publish conserva únicamente las carpetas `en-us`, `es-es`, `ca-es`, `fr-fr`, `it-it` y `pt-pt` para los recursos del sistema.

El **tema** también se aplica al instante. El **color de énfasis** se guarda y YFTPd ofrece reiniciarse para aplicarlo a los controles estándar de WinUI; se evita así modificar esos recursos globales con la ventana abierta, que en algunos equipos provocaba el cierre de la aplicación. Si hay servidores en marcha, el aviso recuerda que se detendrán.

## Uso rápido

1. Abre **Cuenta y permisos** y revisa el usuario y la contraseña. En el primer inicio se genera una contraseña segura.
2. En **Servidor FTP** o **Servidor SFTP**, elige la **carpeta raíz** compartida.
3. Ajusta los puertos si lo necesitas. Los valores 2121 y 2222 evitan chocar con los puertos clásicos y no requieren administrador.
4. Pulsa **Iniciar servidores** en Inicio.
5. Conéctate con FileZilla, WinSCP, OpenSSH o el Explorador de Windows usando la dirección que muestra la aplicación.

Ejemplo de conexión:

```text
FTP:   ftp://yftpd@192.168.1.50:2121
SFTP:  sftp://yftpd@192.168.1.50:2222
```

Usa el usuario y la contraseña de **Cuenta y permisos**. Los botones de copiar de Inicio facilitan pegar la dirección y la contraseña.

### Abrir los puertos en el firewall

Si te conectas desde otro equipo, permite los puertos en el Firewall de Windows (PowerShell como administrador):

```powershell
New-NetFirewallRule -DisplayName "YFTPd FTP" -Direction Inbound -Protocol TCP -LocalPort 2121 -Action Allow
New-NetFirewallRule -DisplayName "YFTPd FTP pasivo" -Direction Inbound -Protocol TCP -LocalPort 50000-50100 -Action Allow
New-NetFirewallRule -DisplayName "YFTPd SFTP" -Direction Inbound -Protocol TCP -LocalPort 2222 -Action Allow
```

Si cambias los puertos en la aplicación, actualiza también estas reglas.

## Seguridad

- **FTP no cifra** la contraseña ni los archivos. Úsalo solo en una red local de confianza.
- **SFTP cifra** la conexión mediante SSH. Es la opción recomendada para internet.
- La contraseña se guarda **cifrada con DPAPI** en `%LOCALAPPDATA%\YFTPd\settings.json`; solo el usuario de Windows que la creó puede descifrarla. No se envía a ningún servidor ni se escribe en los registros.
- Las claves de host de SFTP se guardan en `%LOCALAPPDATA%\YFTPd\hostkeys` y se reutilizan en cada inicio.
- El modo **solo lectura** impide subir, borrar, renombrar o crear carpetas, tanto por FTP como por SFTP.
- La carpeta raíz está aislada: el servidor no permite rutas fuera de ella.

## Estructura del proyecto

```text
YFTPd.sln
src/
  YFTPd.Core/                 Lógica de servidores y configuración (.NET 10)
    Models/                   Ajustes, estado y registros
    Servers/                  FTP, SFTP, autenticación, solo lectura y logs
    Services/                 Persistencia, DPAPI y registro en memoria
    Validation/               Validación y utilidades de red
  YFTPd.App/                  Aplicación WinUI 3 (.NET 10)
    Pages/                    Inicio, FTP, SFTP, cuenta, registro y ajustes
    Controls/                 Botón de ayuda reutilizable
    Services/                 Tema, paleta de énfasis y colores
    Assets/                   Icono de la aplicación
tests/
  YFTPd.IntegrationTests/     Pruebas de integración de FTP y SFTP
docs/images/                  Capturas de la aplicación
tools/                        Scripts de icono y captura de pantalla
```

### Tecnologías

- **FTP**: [FubarDev FTP Server](https://github.com/FubarDevelopment/FtpServer) 3.1.2 (MIT).
- **SFTP**: [SFTPServerLib](https://github.com/ShiftyTR/SFTPServer) 1.0.2 sobre FxSsh (MIT).
- **Cliente usado en las pruebas**: [SSH.NET](https://github.com/sshnet/SSH.NET) 2026.0.1 (MIT).
- **Interfaz**: WinUI 3 / Windows App SDK 1.8, .NET 10.

## Pruebas

```powershell
dotnet run --project tests\YFTPd.IntegrationTests\YFTPd.IntegrationTests.csproj
```

Las pruebas usan puertos altos y carpetas temporales. Verifican:

- Cifrado y recarga de la contraseña.
- Arranque y parada de FTP y SFTP.
- Login, subida, descarga, listado y borrado por FTP.
- Login, subida, descarga, listado y borrado por SFTP.
- Rechazo de escritura en modo de solo lectura.
- Rechazo de autenticación SFTP con una clave pública no registrada.
- Rechazo de contraseña incorrecta en SFTP.
- Liberación de puertos al detener.
- Captura y filtrado de registros.

Resultado esperado: **33 comprobaciones correctas**.

## Limitaciones conocidas

- Es una aplicación de escritorio: **debe permanecer abierta** para servir archivos. Al cerrar la ventana se detienen los servidores.
- Una sola cuenta compartida para FTP y SFTP; no hay usuarios múltiples ni permisos por carpeta.
- SFTP usa autenticación por contraseña; las claves públicas de cliente no están soportadas y se rechazan explícitamente.
- No se ha implementado FTPS (FTP sobre TLS), SCP ni servidor SSH interactivo.
- No se instala como servicio de Windows ni se minimiza a la bandeja del sistema.

## Solución de problemas

| Problema | Solución |
| --- | --- |
| «No hay permisos de escritura en la carpeta raíz» | Elige una carpeta bajo tu perfil (por ejemplo, `C:\Users\TuUsuario\YFTPd`) o Documentos; evita `Program Files`. |
| «El puerto ya está ocupado» | Cambia el puerto en la página del protocolo o cierra el programa que lo usa. |
| El cliente no conecta desde otro equipo | Revisa el firewall y que ambos equipos estén en la misma red. Usa la dirección IP que muestra Inicio. |
| SFTP avisa de una clave de host distinta | La carpeta de datos se ha borrado o se ejecuta en otro equipo. Acepta la nueva clave solo si es tu servidor. |
| No aparecen registros | Pulsa Iniciar servidores; el registro se llena con la actividad de la sesión actual y se pierde al cerrar. |

## Licencia

Proyecto de ejemplo bajo licencia MIT. Las bibliotecas de terceros conservan sus propias licencias MIT.
