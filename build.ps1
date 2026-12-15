[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$buildDir = Join-Path $root "build"
$appDir = Join-Path $buildDir "app-x64"
$installerDir = Join-Path $root "installer"
$project = Join-Path $root "src\YFTPd.App\YFTPd.App.csproj"
$setupFile = Join-Path $buildDir "YFTPd-Setup-x64.exe"

if (-not (Test-Path $project)) {
    throw "No se encontró el proyecto: $project"
}

New-Item -ItemType Directory -Path $buildDir -Force | Out-Null

# Compilación/publicación x64 autocontenida.
if (Test-Path $appDir) {
    $resolvedApp = (Resolve-Path $appDir).Path
    if (-not $resolvedApp.StartsWith($buildDir, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Ruta de compilación inesperada: $resolvedApp"
    }

    Remove-Item $appDir -Recurse -Force
}

Write-Host "== Publicando YFTPd x64 en $appDir ==" -ForegroundColor Cyan
dotnet publish $project `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $appDir

if ($LASTEXITCODE -ne 0) {
    throw "La publicación de la aplicación falló (código $LASTEXITCODE)."
}

$appExe = Join-Path $appDir "YFTPd.exe"
if (-not (Test-Path $appExe)) {
    throw "No se generó el ejecutable esperado: $appExe"
}

# Lanzador que evita que SmartScreen bloquee el inicio directo del EXE.
$launcher = Join-Path $appDir "Iniciar YFTPd.cmd"
Set-Content -Path $launcher -Encoding ASCII -Value @(
    '@echo off',
    'setlocal',
    'if not exist "%~dp0YFTPd.exe" (',
    '    echo No se encuentra YFTPd.exe junto a este archivo.',
    '    pause',
    '    exit /b 1',
    ')',
    'start "" "%~dp0YFTPd.exe"'
)

# YFTPd habla español, inglés, catalán, francés, italiano y portugués.
# Se eliminan las carpetas satélite de los idiomas que no se usan.
$keepCultures = @("en-us", "es-es", "ca-es", "fr-fr", "it-it", "pt-pt")
$removedCultures = @()
Get-ChildItem $appDir -Directory |
    Where-Object {
        $_.Name -match '^[a-z]{2,3}(-[A-Za-z0-9]+)*$' -and
        $_.Name.ToLowerInvariant() -notin $keepCultures
    } |
    ForEach-Object {
        $removedCultures += $_.Name
        Remove-Item $_.FullName -Recurse -Force
    }

Write-Host ("Idiomas conservados: " + ($keepCultures -join ", ")) -ForegroundColor DarkCyan
Write-Host ("Carpetas de idioma eliminadas: " + $removedCultures.Count) -ForegroundColor DarkCyan

# El compilador de Inno Setup puede estar en PATH o en una instalación local.
$isccCandidates = @()
if ($env:ISCC_PATH) { $isccCandidates += $env:ISCC_PATH }
$isccCommand = Get-Command iscc.exe -ErrorAction SilentlyContinue
if ($isccCommand) { $isccCandidates += $isccCommand.Source }
$isccCandidates += @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "F:\Programacion\ProyectosPruebas\Microsoft\Plataforma .NET y .NET Core\Proyectos\WinUI\YBackup\artifacts\.installer-tools\InnoSetup\ISCC.exe"
)

$iscc = $isccCandidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) {
    throw "No se encontró ISCC.exe (Inno Setup). Instala Inno Setup 6 o define ISCC_PATH."
}

Write-Host "== Generando instalador con $iscc ==" -ForegroundColor Cyan
Push-Location $installerDir
try {
    & $iscc "YFTPd.iss"
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup falló (código $LASTEXITCODE)."
    }
}
finally {
    Pop-Location
}

if (-not (Test-Path $setupFile)) {
    throw "No se generó el instalador esperado: $setupFile"
}

# Inno Setup usa un cargador con manifiesto asInvoker y eleva después de
# extraer el temporal. Se cambia a requireAdministrator para que el UAC
# aparezca al ejecutar el EXE y el temporal se cree ya con permisos.
$patchScript = Join-Path $root "tools\patch-installer-admin.ps1"
if (Test-Path $patchScript) {
    & $patchScript -ExePath $setupFile
    if ($LASTEXITCODE -ne 0) {
        throw "No se pudo marcar el instalador como administrador."
    }
}

$setup = Get-Item $setupFile
Write-Host ""
Write-Host "Listo." -ForegroundColor Green
Write-Host "  Aplicación x64: $appExe"
Write-Host ("  Instalador:     {0} ({1:N1} MB)" -f $setup.FullName, ($setup.Length / 1MB))
