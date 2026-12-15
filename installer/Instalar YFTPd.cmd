@echo off
setlocal EnableExtensions
cd /d "%~dp0"

net session >nul 2>&1
if errorlevel 1 (
    echo Solicitando permisos de administrador...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

set /p "SCOPE=Instalar para todos los usuarios? (S/N): "
set "PF=%ProgramW6432%"
if not defined PF set "PF=%ProgramFiles%"

if /i "%SCOPE%"=="S" (
    set "MSI_NAME=YFTPd-Setup-x64-allusers.msi"
    set "APP_DIR=%PF%\YFTPd"
) else (
    set "MSI_NAME=YFTPd-Setup-x64.msi"
    set "APP_DIR=%LOCALAPPDATA%\Programs\YFTPd"
)

if not exist "%~dp0%MSI_NAME%" (
    echo No se encuentra %MSI_NAME% junto a este archivo.
    pause
    exit /b 1
)

set /p "DESKTOP=Quieres crear un acceso directo en el escritorio? (S/N): "

echo Instalando YFTPd...
msiexec /i "%~dp0%MSI_NAME%" /qb
set "CODE=%ERRORLEVEL%"

if not "%CODE%"=="0" (
    echo.
    echo La instalacion termino con el codigo %CODE%.
    pause
) else if /i "%DESKTOP%"=="S" (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "$t='%APP_DIR%\Iniciar YFTPd.cmd'; $h='%APP_DIR%\YFTPd.exe'; $ws=New-Object -ComObject WScript.Shell; $sc=$ws.CreateShortcut([Environment]::GetFolderPath('Desktop')+'\YFTPd.lnk'); $sc.TargetPath=$t; $sc.WorkingDirectory=(Split-Path $t); $sc.IconLocation=$h+',0'; $sc.Save()"
)

exit /b %CODE%
