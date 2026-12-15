@echo off
setlocal
cd /d "%~dp0"

if not exist "YFTPd-Setup-x64.msi" (
    echo No se encuentra YFTPd-Setup-x64.msi junto a este archivo.
    pause
    exit /b 1
)

set /p "DESKTOP=Quieres crear un acceso directo en el escritorio? (S/N): "

echo Instalando YFTPd...
msiexec /i "%~dp0YFTPd-Setup-x64.msi" /qb
set "CODE=%ERRORLEVEL%"

if not "%CODE%"=="0" (
    echo.
    echo La instalacion termino con el codigo %CODE%.
    pause
) else if /i "%DESKTOP%"=="S" (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "$t='%LOCALAPPDATA%\Programs\YFTPd\Iniciar YFTPd.cmd'; $h='%LOCALAPPDATA%\Programs\YFTPd\YFTPd.exe'; $ws=New-Object -ComObject WScript.Shell; $sc=$ws.CreateShortcut([Environment]::GetFolderPath('Desktop')+'\YFTPd.lnk'); $sc.TargetPath=$t; $sc.WorkingDirectory=(Split-Path $t); $sc.IconLocation=$h+',0'; $sc.Save()"
)

exit /b %CODE%
